using System.Globalization;
using Microsoft.Extensions.Logging;
using Stowage.Core.Cleanup;
using Stowage.Core.Execution;
using Stowage.Core.Journal;
using Stowage.Core.Placements;
using Stowage.Core.Planning;
using Stowage.Core.Settings;
using Stowage.Core.Texts;
using Stowage.Core.Torrents;

namespace Stowage.Core.Processing {
    public class PlacementProcessor(
        IPlacementRepository placementRepository,
        IJournalRepository journalRepository,
        PlacementExecutor executor,
        PlacementPlanner planner,
        ITransmissionClient transmissionClient,
        ISettingsRepository settingsRepository,
        SettingsWriteLock settingsWriteLock,
        ILibraryFileSystem fileSystem,
        TimeProvider timeProvider,
        ILogger<PlacementProcessor> logger) {
        public async Task ProcessAsync(
            TorrentDto torrent,
            Placement? placement,
            TorrentSnapshot snapshot,
            StowageSettings settings,
            CancellationToken cancellationToken) {
            if(placement != null && (!placement.TorrentPresent || placement.TorrentName != torrent.Name
                || placement.TorrentId != torrent.Id)) {
                placement.TorrentPresent = true;
                placement.TorrentName = torrent.Name;
                placement.TorrentId = torrent.Id;
                await placementRepository.SaveAsync(placement, cancellationToken);
            }

            if(placement?.Status == PlacementStatus.RollingBack && settings.Mode != ProcessingMode.DryRun) {
                await RollbackAsync(placement, cancellationToken);
                return;
            }

            if(!torrent.IsComplete) {
                return;
            }

            if(placement == null) {
                placement = await CreateAsync(torrent, settings, cancellationToken);
            } else if(placement.Status is PlacementStatus.Unclassified or PlacementStatus.Planned) {
                if(await ReplanAsync(placement, torrent, settings, cancellationToken)) {
                    await journalRepository.WriteAsync(
                        timeProvider,
                        placement,
                        JournalLevel.Info,
                        new LocalizedText(TextCodes.PlanUpdated),
                        cancellationToken);
                }
            }

            bool canChangeFiles = settings.Mode != ProcessingMode.DryRun;
            switch(placement.Status) {
                case PlacementStatus.Planned when settings.Mode == ProcessingMode.Automatic:
                case PlacementStatus.Applying when canChangeFiles:
                    await ApplyAsync(placement, settings, cancellationToken);
                    break;
            }

            if(placement.Status is PlacementStatus.Done or PlacementStatus.CleaningSource) {
                await CleanupAsync(placement, torrent, snapshot, settings, cancellationToken);
            }
        }

        public async Task<bool> ReplanAsync(
            Placement placement,
            TorrentDto torrent,
            StowageSettings settings,
            CancellationToken cancellationToken) {
            PlanningResult result = planner.Plan(torrent, placement.ManualCategoryId, settings);
            CleanupPolicy? cleanup = PlannedCleanup(result.Category, settings);
            if(!IsChanged(placement, result, cleanup)) {
                return false;
            }

            ApplyPlan(placement, result, cleanup);
            await SaveAsync(placement, cancellationToken);
            await WriteWarningAsync(placement, result, cancellationToken);
            return true;
        }

        public async Task ApplyAsync(
            Placement placement,
            StowageSettings settings,
            CancellationToken cancellationToken) {
            Category? category = settings.Categories.FirstOrDefault(c => c.Id == placement.CategoryId);
            if(category == null) {
                await FailAsync(placement, new LocalizedText(TextCodes.CategoryRemoved), cancellationToken);
                return;
            }

            if(placement.Status != PlacementStatus.Applying) {
                await BeginApplyAsync(placement, cancellationToken);
            }

            await journalRepository.WriteAsync(
                timeProvider,
                placement,
                JournalLevel.Info,
                new LocalizedText(TextCodes.ApplyStarted),
                cancellationToken);
            logger.LogInformation(
                "Placement {PlacementId} started: {TorrentName}, {FileCount} files",
                placement.Id,
                placement.TorrentName,
                placement.Files.Count);

            try {
                await executor.ApplyAsync(placement, category.CollisionPolicy, cancellationToken);
            } catch(PlacementException ex) {
                await FailAsync(placement, ex.Text, cancellationToken);
                return;
            }

            placement.Status = PlacementStatus.Done;
            placement.Error = null;
            await SaveAsync(placement, cancellationToken);
            await journalRepository.WriteAsync(
                timeProvider,
                placement,
                JournalLevel.Info,
                new LocalizedText(
                    TextCodes.ApplyDone,
                    ("installed", CountFiles(placement, PlacementFileState.Installed)),
                    ("skipped", CountFiles(placement, PlacementFileState.Skipped))),
                cancellationToken);
        }

        public Task BeginApplyAsync(Placement placement, CancellationToken cancellationToken) {
            placement.Status = PlacementStatus.Applying;
            placement.Error = null;
            return SaveAsync(placement, cancellationToken);
        }

        public async Task RollbackAsync(Placement placement, CancellationToken cancellationToken) {
            placement.Status = PlacementStatus.RollingBack;
            await SaveAsync(placement, cancellationToken);
            try {
                await executor.RollbackAsync(placement, cancellationToken);
            } catch(PlacementException ex) {
                placement.Status = PlacementStatus.Failed;
                placement.Error = ex.Text;
                await SaveAsync(placement, cancellationToken);
                await journalRepository.WriteAsync(
                    timeProvider,
                    placement,
                    JournalLevel.Error,
                    new LocalizedText(TextCodes.RollbackFailed).With("error", ex.Text),
                    cancellationToken);
                logger.LogWarning("Rollback of placement {PlacementId} failed: {Error}", placement.Id, ex.Message);
                return;
            }

            placement.Status = PlacementStatus.RolledBack;
            placement.Error = null;
            await SaveAsync(placement, cancellationToken);
            await journalRepository.WriteAsync(
                timeProvider,
                placement,
                JournalLevel.Info,
                new LocalizedText(TextCodes.RollbackDone),
                cancellationToken);
            logger.LogInformation("Placement {PlacementId} rolled back", placement.Id);
        }

        public async Task HandleRemovedAsync(
            Placement placement,
            ProcessingMode mode,
            CancellationToken cancellationToken) {
            bool wasPresent = placement.TorrentPresent;
            placement.TorrentPresent = false;
            switch(placement.Status) {
                case PlacementStatus.CleaningSource:
                    await CompleteSourceRemovalAsync(placement, cancellationToken);
                    break;
                case PlacementStatus.Applying:
                    await FailAsync(placement, new LocalizedText(TextCodes.RemovedWhileProcessing), cancellationToken);
                    break;
                case PlacementStatus.RollingBack when mode != ProcessingMode.DryRun:
                    await RollbackAsync(placement, cancellationToken);
                    break;
                case PlacementStatus.Unclassified:
                case PlacementStatus.Planned:
                    await placementRepository.DeleteAsync(placement, cancellationToken);
                    await journalRepository.AddAsync(
                        new JournalEntry(
                            Guid.NewGuid(),
                            timeProvider.GetUtcNow(),
                            JournalLevel.Info,
                            null,
                            placement.TorrentName,
                            new LocalizedText(TextCodes.RemovedBeforeApply)),
                        cancellationToken);
                    logger.LogInformation(
                        "Torrent {TorrentName} disappeared from Transmission before placing",
                        placement.TorrentName);
                    break;
                default:
                    if(wasPresent) {
                        if(placement.Status == PlacementStatus.Done && placement.Files.Count > 0) {
                            placement.SourceRemoved = placement.Files.All(f => !SourceExists(f));
                        }

                        await placementRepository.SaveAsync(placement, cancellationToken);
                    }

                    break;
            }
        }

        async Task<Placement> CreateAsync(TorrentDto torrent, StowageSettings settings, CancellationToken cancellationToken) {
            DateTimeOffset now = timeProvider.GetUtcNow();
            Placement placement = new() {
                Id = Guid.NewGuid(),
                TorrentHash = torrent.Hash,
                TorrentAddedAt = torrent.AddedAt,
                TorrentId = torrent.Id,
                TorrentName = torrent.Name,
                CreatedAt = now,
                UpdatedAt = now
            };
            PlanningResult result = planner.Plan(torrent, null, settings);
            ApplyPlan(placement, result, PlannedCleanup(result.Category, settings));
            await placementRepository.AddAsync(placement, cancellationToken);
            await journalRepository.WriteAsync(
                timeProvider,
                placement,
                JournalLevel.Info,
                new LocalizedText(TextCodes.TorrentFound),
                cancellationToken);
            await WriteWarningAsync(placement, result, cancellationToken);
            logger.LogInformation(
                "Found torrent {TorrentName}: status {Status}, {FileCount} files",
                placement.TorrentName,
                placement.Status,
                placement.Files.Count);
            return placement;
        }

        async Task WriteWarningAsync(Placement placement, PlanningResult result, CancellationToken cancellationToken) {
            if(result.Plan?.Warning is { } warning) {
                await journalRepository.WriteAsync(timeProvider, placement, JournalLevel.Warning, warning, cancellationToken);
            }
        }

        async Task CleanupAsync(
            Placement placement,
            TorrentDto torrent,
            TorrentSnapshot scanSnapshot,
            StowageSettings settings,
            CancellationToken cancellationToken) {
            if(!placement.CoversAllFiles
                || placement.SourceRemoved
                || settings.Mode == ProcessingMode.DryRun
                || placement.Files.Count == 0
                || placement.Files.Any(f => f.State == PlacementFileState.Skipped)) {
                return;
            }

            Category? category = settings.Categories.FirstOrDefault(c => c.Id == placement.CategoryId);
            CleanupPolicy policy = category?.Cleanup ?? settings.DefaultCleanup;
            FileAction action = placement.Action == FileAction.Move && category?.Action != FileAction.Move
                ? FileAction.Hardlink
                : placement.Action;
            if(!CleanupDecider.IsDue(action, torrent, policy, timeProvider.GetUtcNow())) {
                await CancelCleanupAsync(placement, cancellationToken);
                return;
            }

            try {
                LocalizedText? refusal = FindTorrentRefusal(placement, torrent, scanSnapshot, settings.PathMapping)
                    ?? FindFileRefusal(placement);
                if(refusal != null) {
                    await DeferRemovalAsync(placement, refusal, cancellationToken);
                    return;
                }

                TorrentSnapshot snapshot = await transmissionClient.GetTorrentsAsync(settings.Transmission, cancellationToken);
                if(snapshot.UnreadableIds.Count > 0) {
                    await DeferRemovalAsync(placement, new LocalizedText(TextCodes.CleanupSnapshotIncomplete), cancellationToken);
                    return;
                }

                TorrentDto? current = snapshot.Torrents.FirstOrDefault(t => t.Hash == torrent.Hash && t.AddedAt == torrent.AddedAt);
                if(current == null) {
                    await HandleRemovedAsync(placement, settings.Mode, cancellationToken);
                    return;
                }

                if(!current.IsComplete) {
                    await DeferRemovalAsync(placement, new LocalizedText(TextCodes.CleanupTorrentIncomplete), cancellationToken);
                    return;
                }

                if(!CleanupDecider.IsDue(action, current, policy, timeProvider.GetUtcNow())) {
                    await CancelCleanupAsync(placement, cancellationToken);
                    return;
                }

                refusal = FindTorrentRefusal(placement, current, snapshot, settings.PathMapping)
                    ?? FindSharedFileRefusal(placement, current, snapshot, settings.PathMapping);
                if(refusal != null) {
                    await DeferRemovalAsync(placement, refusal, cancellationToken);
                    return;
                }

                if(placement.Status != PlacementStatus.CleaningSource) {
                    placement.Status = PlacementStatus.CleaningSource;
                    await SaveAsync(placement, cancellationToken);
                }

                refusal = await settingsWriteLock.RunAsync(async () => {
                    StowageSettings latest = await settingsRepository.GetAsync(cancellationToken);
                    if(latest.Revision != settings.Revision) {
                        return new LocalizedText(TextCodes.CleanupSettingsChanged);
                    }

                    LocalizedText? fileRefusal = FindFileRefusal(placement);
                    if(fileRefusal == null) {
                        await transmissionClient.RemoveWithDataAsync(settings.Transmission, current.Id, snapshot, cancellationToken);
                    }

                    return fileRefusal;
                }, cancellationToken);
                if(refusal != null) {
                    await DeferRemovalAsync(placement, refusal, cancellationToken);
                    return;
                }
            } catch(TransmissionException ex) {
                logger.LogWarning(
                    ex,
                    "Could not remove torrent {TorrentName} from Transmission: {Error}",
                    placement.TorrentName,
                    ex.Message);
                await DeferRemovalAsync(placement, ex.Text, cancellationToken);
                return;
            } catch(PlacementException ex) {
                await DeferRemovalAsync(placement, ex.Text, cancellationToken);
                return;
            }

            if(placement.Error != null) {
                placement.Error = null;
                await SaveAsync(placement, cancellationToken);
            }

            await journalRepository.WriteAsync(
                timeProvider,
                placement,
                JournalLevel.Info,
                new LocalizedText(TextCodes.RemovalRequested),
                cancellationToken);
            logger.LogInformation("Requested removal of torrent {TorrentName} from Transmission", placement.TorrentName);
        }

        async Task CancelCleanupAsync(Placement placement, CancellationToken cancellationToken) {
            if(placement.Status != PlacementStatus.Done || placement.Error != null) {
                placement.Status = PlacementStatus.Done;
                placement.Error = null;
                await SaveAsync(placement, cancellationToken);
            }
        }

        async Task DeferRemovalAsync(Placement placement, LocalizedText reason, CancellationToken cancellationToken) {
            if(placement.Error == reason) {
                return;
            }

            placement.Error = reason;
            await SaveAsync(placement, cancellationToken);
            await journalRepository.WriteAsync(
                timeProvider,
                placement,
                JournalLevel.Warning,
                new LocalizedText(TextCodes.RemovalDeferred).With("reason", reason),
                cancellationToken);
            logger.LogWarning(
                "Removal of torrent {TorrentName} postponed: {Reason}",
                placement.TorrentName,
                EnglishTexts.Format(reason));
        }

        async Task CompleteSourceRemovalAsync(Placement placement, CancellationToken cancellationToken) {
            List<string> remaining = placement.Files
                .Where(f => f.State == PlacementFileState.Installed && SourceExists(f))
                .Select(f => f.Source)
                .ToList();
            placement.SourceRemoved = remaining.Count == 0;
            placement.Status = PlacementStatus.Done;
            placement.Error = null;
            await SaveAsync(placement, cancellationToken);
            if(remaining.Count == 0) {
                await journalRepository.WriteAsync(
                    timeProvider,
                    placement,
                    JournalLevel.Info,
                    new LocalizedText(TextCodes.SourceRemoved),
                    cancellationToken);
                logger.LogInformation("Torrent {TorrentName} removed from Transmission", placement.TorrentName);
                return;
            }

            string files = string.Join(", ", remaining);
            await journalRepository.WriteAsync(
                timeProvider,
                placement,
                JournalLevel.Warning,
                new LocalizedText(TextCodes.SourceFilesRemain, ("files", files)),
                cancellationToken);
            logger.LogWarning(
                "Torrent {TorrentName} removed from Transmission, source files remain: {Files}",
                placement.TorrentName,
                files);
        }

        bool SourceExists(PlacementFile file) {
            try {
                return fileSystem.FileExists(file.Source);
            } catch(Exception ex) when(ex is PlacementException or IOException or UnauthorizedAccessException) {
                return true;
            }
        }

        async Task FailAsync(Placement placement, LocalizedText error, CancellationToken cancellationToken) {
            placement.Status = PlacementStatus.Failed;
            placement.Error = error;
            await SaveAsync(placement, cancellationToken);
            await journalRepository.WriteAsync(
                timeProvider,
                placement,
                JournalLevel.Error,
                new LocalizedText(TextCodes.ApplyStopped).With("error", error),
                cancellationToken);
            logger.LogWarning("Placement {PlacementId} stopped: {Error}", placement.Id, EnglishTexts.Format(error));
        }

        static string CountFiles(Placement placement, PlacementFileState state) {
            return placement.Files.Count(f => f.State == state).ToString(CultureInfo.InvariantCulture);
        }

        Task SaveAsync(Placement placement, CancellationToken cancellationToken) {
            placement.UpdatedAt = timeProvider.GetUtcNow();
            return placementRepository.SaveAsync(placement, cancellationToken);
        }

        static LocalizedText? FindTorrentRefusal(
            Placement placement,
            TorrentDto torrent,
            TorrentSnapshot snapshot,
            PathMapping mapping) {
            if(snapshot.UnreadableIds.Count > 0) {
                return new LocalizedText(TextCodes.CleanupSnapshotIncomplete);
            }

            string? sourceDir = PathMapper.ToLibrarySource(mapping, torrent.DownloadDir);
            HashSet<(string Path, long Length)> recorded = placement.Files.Select(f => (f.Source, f.Length)).ToHashSet();
            if(sourceDir == null || torrent.Files.Count != placement.Files.Count || recorded.Count != placement.Files.Count
                || !recorded.SetEquals(torrent.Files.Select(f => (sourceDir + "/" + f.Path, f.Length)))) {
                return new LocalizedText(TextCodes.CleanupPathsChanged);
            }

            return null;
        }

        LocalizedText? FindSharedFileRefusal(
            Placement placement,
            TorrentDto torrent,
            TorrentSnapshot snapshot,
            PathMapping mapping) {
            HashSet<string> sources = placement.Files.Select(f => f.Source).ToHashSet();
            HashSet<string> checkedDirectories = [];
            foreach(TorrentDto other in snapshot.Torrents) {
                if(other.Hash == torrent.Hash && other.AddedAt == torrent.AddedAt) {
                    continue;
                }

                if(PathMapper.NormalizeDownloadDirectory(other.DownloadDir) == null) {
                    return new LocalizedText(TextCodes.CleanupSnapshotIncomplete);
                }

                string? otherDir = PathMapper.ToLibrarySource(mapping, other.DownloadDir);
                if(otherDir == null) {
                    continue;
                }

                foreach(TorrentFileDto otherFile in other.Files) {
                    string source = otherDir + "/" + otherFile.Path;
                    if(sources.Contains(source)) {
                        return new LocalizedText(TextCodes.SharedFile, ("path", source), ("torrent", other.Name));
                    }

                    string directory = source[..source.LastIndexOf('/')];
                    if(checkedDirectories.Add(directory)) {
                        try {
                            _ = fileSystem.DirectoryExists(directory);
                        } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) {
                            return new LocalizedText(TextCodes.FileSystemError, ("path", directory), ("error", ex.Message));
                        }
                    }
                }
            }

            return null;
        }

        LocalizedText? FindFileRefusal(Placement placement) {
            HashSet<string> sources = placement.Files.Select(f => f.Source).ToHashSet();
            foreach(PlacementFile file in placement.Files) {
                if(file.State != PlacementFileState.Installed
                    || sources.Contains(file.Destination)
                    || !MatchesFingerprint(file.Destination, file.ResultFingerprint)) {
                    return new LocalizedText(TextCodes.LibraryFileChanged, ("path", file.Destination));
                }

                if(!MatchesFingerprint(file.Source, file.SourceFingerprint)) {
                    return new LocalizedText(TextCodes.SourceFileChanged, ("path", file.Source));
                }
            }

            return null;
        }

        bool MatchesFingerprint(string path, FileFingerprint? expected) {
            try {
                return expected != null && fileSystem.GetFingerprint(path) == expected;
            } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) {
                throw new PlacementException(
                    new LocalizedText(TextCodes.FileSystemError, ("path", path), ("error", ex.Message)));
            }
        }

        static (PlacementStatus Status, LocalizedText? Error) Derive(PlanningResult result) {
            return result.Plan is { Files.Count: > 0 }
                ? (PlacementStatus.Planned, null)
                : (PlacementStatus.Unclassified, result.Plan?.Error ?? result.Classification.Reason);
        }

        static CleanupPolicy? PlannedCleanup(Category? category, StowageSettings settings) {
            return category?.Action switch {
                null or FileAction.Move => null,
                _ => category.Cleanup ?? settings.DefaultCleanup
            };
        }

        static bool IsChanged(Placement placement, PlanningResult result, CleanupPolicy? cleanup) {
            (PlacementStatus status, LocalizedText? error) = Derive(result);
            PlacementPlan? plan = result.Plan;
            IEnumerable<(string, string, FileAction, long)> planned =
                (plan?.Files ?? []).Select(f => (f.Source, f.Destination, f.Action, f.Length));
            return placement.Status != status
                || placement.Error != error
                || placement.CategoryId != result.Classification.CategoryId
                || placement.Reason != result.Classification.Reason
                || placement.Action != (result.Category?.Action ?? FileAction.Hardlink)
                || placement.PlannedCleanup != cleanup
                || placement.PlannedCollisionPolicy != result.Category?.CollisionPolicy
                || placement.DestinationRoot != (plan?.DestinationRoot ?? "")
                || placement.CoversAllFiles != (plan?.CoversAllFiles ?? false)
                || !placement.SkippedFiles.SequenceEqual(plan?.SkippedFiles ?? [])
                || !placement.Files.OrderBy(f => f.Order).Select(f => (f.Source, f.Destination, f.Action, f.Length))
                    .SequenceEqual(planned);
        }

        static void ApplyPlan(Placement placement, PlanningResult result, CleanupPolicy? cleanup) {
            (PlacementStatus status, LocalizedText? error) = Derive(result);
            PlacementPlan? plan = result.Plan;
            placement.Status = status;
            placement.Error = error;
            placement.CategoryId = result.Classification.CategoryId;
            placement.Reason = result.Classification.Reason;
            placement.Action = result.Category?.Action ?? FileAction.Hardlink;
            placement.PlannedCleanup = cleanup;
            placement.PlannedCollisionPolicy = result.Category?.CollisionPolicy;
            placement.DestinationRoot = plan?.DestinationRoot ?? "";
            placement.CoversAllFiles = plan?.CoversAllFiles ?? false;
            placement.Files = (plan?.Files ?? [])
                .Select((f, index) => new PlacementFile {
                    Id = Guid.NewGuid(),
                    PlacementId = placement.Id,
                    Order = index,
                    Source = f.Source,
                    Destination = f.Destination,
                    Action = f.Action,
                    Length = f.Length,
                    State = PlacementFileState.Pending
                })
                .ToList();
            placement.SkippedFiles = [.. plan?.SkippedFiles ?? []];
        }
    }
}
