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
        ILibraryFileSystem fileSystem,
        TimeProvider timeProvider,
        ILogger<PlacementProcessor> logger) {
        public async Task ProcessAsync(
            TorrentDto torrent,
            Placement? placement,
            TorrentSnapshot snapshot,
            StowageSettings settings,
            CancellationToken cancellationToken) {
            if(placement != null && (placement.TorrentName != torrent.Name || placement.TorrentId != torrent.Id)) {
                placement.TorrentName = torrent.Name;
                placement.TorrentId = torrent.Id;
                await placementRepository.SaveAsync(placement, cancellationToken);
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
                    await ApplyAsync(placement, torrent, snapshot, settings, cancellationToken);
                    break;
                case PlacementStatus.RollingBack when canChangeFiles:
                    await RollbackAsync(placement, cancellationToken);
                    break;
                case PlacementStatus.Done:
                case PlacementStatus.CleaningSource when canChangeFiles:
                    await CleanupAsync(placement, torrent, snapshot, settings, cancellationToken);
                    break;
            }
        }

        public async Task<bool> ReplanAsync(
            Placement placement,
            TorrentDto torrent,
            StowageSettings settings,
            CancellationToken cancellationToken) {
            PlanningResult result = planner.Plan(torrent, placement.ManualCategoryId, settings);
            if(!IsChanged(placement, result)) {
                return false;
            }

            ApplyPlan(placement, result);
            await SaveAsync(placement, cancellationToken);
            await WriteWarningAsync(placement, result, cancellationToken);
            return true;
        }

        public async Task ApplyAsync(
            Placement placement,
            TorrentDto torrent,
            TorrentSnapshot snapshot,
            StowageSettings settings,
            CancellationToken cancellationToken) {
            Category? category = settings.Categories.FirstOrDefault(c => c.Id == placement.CategoryId);
            if(category == null) {
                await FailAsync(placement, new LocalizedText(TextCodes.CategoryRemoved), cancellationToken);
                return;
            }

            placement.Status = PlacementStatus.Applying;
            placement.Error = null;
            await SaveAsync(placement, cancellationToken);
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

            await CleanupAsync(placement, torrent, snapshot, settings, cancellationToken);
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

        public async Task HandleRemovedAsync(Placement placement, CancellationToken cancellationToken) {
            switch(placement.Status) {
                case PlacementStatus.CleaningSource:
                case PlacementStatus.Done when placement.Error != null:
                    await CompleteSourceRemovalAsync(placement, cancellationToken);
                    break;
                case PlacementStatus.Applying:
                case PlacementStatus.RollingBack:
                    await FailAsync(placement, new LocalizedText(TextCodes.RemovedWhileProcessing), cancellationToken);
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
            ApplyPlan(placement, result);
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
            TorrentSnapshot snapshot,
            StowageSettings settings,
            CancellationToken cancellationToken) {
            if(placement.Status is not (PlacementStatus.Done or PlacementStatus.CleaningSource)
                || !placement.CoversAllFiles
                || placement.SourceRemoved
                || settings.Mode == ProcessingMode.DryRun
                || placement.Files.Any(f => f.State == PlacementFileState.Skipped)) {
                return;
            }

            Category? category = settings.Categories.FirstOrDefault(c => c.Id == placement.CategoryId);
            CleanupPolicy policy = category?.Cleanup ?? settings.DefaultCleanup;
            if(!CleanupDecider.IsDue(placement, torrent, policy, timeProvider.GetUtcNow())) {
                if(placement.Status == PlacementStatus.CleaningSource || placement.Error != null) {
                    placement.Status = PlacementStatus.Done;
                    placement.Error = null;
                    await SaveAsync(placement, cancellationToken);
                }

                return;
            }

            LocalizedText? refusal = FindRefusal(placement, torrent, snapshot, settings);
            if(refusal != null) {
                if(placement.Status == PlacementStatus.CleaningSource) {
                    placement.Status = PlacementStatus.Done;
                    if(placement.Error == refusal) {
                        await SaveAsync(placement, cancellationToken);
                        return;
                    }
                }

                await DeferRemovalAsync(placement, refusal, cancellationToken);
                return;
            }

            if(placement.Status != PlacementStatus.CleaningSource) {
                placement.Status = PlacementStatus.CleaningSource;
                placement.Error = null;
                await SaveAsync(placement, cancellationToken);
            }

            await RemoveTorrentAsync(placement, torrent, settings.Transmission, cancellationToken);
        }

        async Task RemoveTorrentAsync(
            Placement placement,
            TorrentDto torrent,
            TransmissionConnection connection,
            CancellationToken cancellationToken) {
            try {
                await transmissionClient.RemoveWithDataAsync(connection, torrent.Hash, cancellationToken);
            } catch(TransmissionException ex) {
                logger.LogWarning(
                    ex,
                    "Could not remove torrent {TorrentName} from Transmission: {Error}",
                    placement.TorrentName,
                    ex.Message);
                await DeferRemovalAsync(placement, ex.Text, cancellationToken);
                return;
            }

            await journalRepository.WriteAsync(
                timeProvider,
                placement,
                JournalLevel.Info,
                new LocalizedText(TextCodes.RemovalRequested),
                cancellationToken);
            logger.LogInformation("Requested removal of torrent {TorrentName} from Transmission", placement.TorrentName);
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
                .Where(f => f.State == PlacementFileState.Installed && fileSystem.FileExists(f.Source))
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

        LocalizedText? FindRefusal(
            Placement placement,
            TorrentDto torrent,
            TorrentSnapshot snapshot,
            StowageSettings settings) {
            string? currentSourceDir = PathMapper.ToLibrarySource(settings.PathMapping, torrent.DownloadDir);
            if(currentSourceDir == null
                || !torrent.Files.Select(f => currentSourceDir + "/" + f.Path)
                    .ToHashSet()
                    .SetEquals(placement.Files.Select(f => f.Source))) {
                return new LocalizedText(TextCodes.CleanupPathsChanged);
            }

            foreach(PlacementFile file in placement.Files) {
                if(file.State != PlacementFileState.Installed
                    || fileSystem.GetFingerprint(file.Destination) != file.ResultFingerprint) {
                    return new LocalizedText(TextCodes.LibraryFileChanged, ("path", file.Destination));
                }

                if(fileSystem.GetFingerprint(file.Source) != file.SourceFingerprint) {
                    return new LocalizedText(TextCodes.SourceFileChanged, ("path", file.Source));
                }
            }

            if(snapshot.UnreadableIds.Count > 0) {
                return new LocalizedText(TextCodes.CleanupSnapshotIncomplete);
            }

            HashSet<string> sources = placement.Files.Select(f => f.Source).ToHashSet();
            foreach(TorrentDto other in snapshot.Torrents) {
                if(other.Hash == torrent.Hash) {
                    continue;
                }

                string? sourceDir = PathMapper.ToLibrarySource(settings.PathMapping, other.DownloadDir);
                if(sourceDir == null) {
                    continue;
                }

                foreach(TorrentFileDto otherFile in other.Files) {
                    string source = sourceDir + "/" + otherFile.Path;
                    if(sources.Contains(source)) {
                        return new LocalizedText(TextCodes.SharedFile, ("path", source), ("torrent", other.Name));
                    }
                }
            }

            return null;
        }

        static (PlacementStatus Status, LocalizedText? Error) Derive(PlanningResult result) {
            return result.Plan is { Files.Count: > 0 }
                ? (PlacementStatus.Planned, null)
                : (PlacementStatus.Unclassified, result.Plan?.Error ?? result.Classification.Reason);
        }

        static bool IsChanged(Placement placement, PlanningResult result) {
            (PlacementStatus status, LocalizedText? error) = Derive(result);
            IEnumerable<(string, string, FileAction)> planned =
                (result.Plan?.Files ?? []).Select(f => (f.Source, f.Destination, f.Action));
            return placement.Status != status
                || placement.Error != error
                || placement.Action != (result.Category?.Action ?? FileAction.Hardlink)
                || placement.CategoryId != result.Classification.CategoryId
                || placement.Reason != result.Classification.Reason
                || !placement.Files.Select(f => (f.Source, f.Destination, f.Action)).SequenceEqual(planned);
        }

        static void ApplyPlan(Placement placement, PlanningResult result) {
            (PlacementStatus status, LocalizedText? error) = Derive(result);
            PlacementPlan? plan = result.Plan;
            placement.Status = status;
            placement.Error = error;
            placement.CategoryId = result.Classification.CategoryId;
            placement.Reason = result.Classification.Reason;
            placement.Action = result.Category?.Action ?? FileAction.Hardlink;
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
