using Microsoft.Extensions.Logging;
using Stowage.Core.Cleanup;
using Stowage.Core.Execution;
using Stowage.Core.Journal;
using Stowage.Core.Placements;
using Stowage.Core.Planning;
using Stowage.Core.Settings;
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
        const string FoundText = "Найдена раздача";
        const string PlanUpdatedText = "План обновлён";
        const string ApplyStartedText = "Начата раскладка";
        const string ApplyDoneFormat = "Разложено файлов: {0}, пропущено: {1}";
        const string ApplyStoppedFormat = "Раскладка остановлена: {0}";
        const string SourceRemovedText = "Источник удалён из Transmission";
        const string RemovalRequestedText = "Запрошено удаление раздачи из Transmission";
        const string RemovalDeferredFormat = "Удаление отложено: {0}";
        const string SourceFilesRemainFormat = "Раздача удалена из Transmission, исходные файлы остались: {0}";
        const string RemovedWhileProcessingText = "Раздача удалена из Transmission во время обработки";
        const string RemovedBeforeApplyText = "Раздача исчезла из Transmission до раскладки";
        const string RollbackDoneText = "Откат выполнен";
        const string RollbackFailedFormat = "Откат не выполнен: {0}";
        const string CategoryRemovedText = "Категория удалена из настроек";
        const string LibraryChangedFormat = "файл {0} в библиотеке изменён или удалён";
        const string SourceChangedFormat = "исходный файл {0} изменился";
        const string SharedFileFormat = "файл {0} используется раздачей «{1}»";

        public async Task ProcessAsync(
            TorrentDto torrent,
            Placement? placement,
            IReadOnlyList<TorrentDto> allTorrents,
            StowageSettings settings,
            CancellationToken cancellationToken) {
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
                        PlanUpdatedText,
                        cancellationToken);
                }
            }

            bool canChangeFiles = settings.Mode != ProcessingMode.DryRun;
            switch(placement.Status) {
                case PlacementStatus.Planned when settings.Mode == ProcessingMode.Automatic:
                case PlacementStatus.Applying when canChangeFiles:
                    await ApplyAsync(placement, torrent, allTorrents, settings, cancellationToken);
                    break;
                case PlacementStatus.RollingBack when canChangeFiles:
                    await RollbackAsync(placement, cancellationToken);
                    break;
                case PlacementStatus.Done:
                    await CleanupAsync(placement, torrent, allTorrents, settings, cancellationToken);
                    break;
                case PlacementStatus.CleaningSource when canChangeFiles:
                    await RemoveTorrentAsync(placement, torrent, settings.Transmission, cancellationToken);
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
            IReadOnlyList<TorrentDto> allTorrents,
            StowageSettings settings,
            CancellationToken cancellationToken) {
            Category? category = settings.Categories.FirstOrDefault(c => c.Id == placement.CategoryId);
            if(category == null) {
                await FailAsync(placement, CategoryRemovedText, cancellationToken);
                return;
            }

            placement.Status = PlacementStatus.Applying;
            placement.Error = null;
            await SaveAsync(placement, cancellationToken);
            await journalRepository.WriteAsync(
                timeProvider,
                placement,
                JournalLevel.Info,
                ApplyStartedText,
                cancellationToken);
            logger.LogInformation(
                "Раскладка {PlacementId} начата: {TorrentName}, файлов {FileCount}",
                placement.Id,
                placement.TorrentName,
                placement.Files.Count);

            try {
                await executor.ApplyAsync(placement, category.CollisionPolicy, cancellationToken);
            } catch(PlacementException ex) {
                await FailAsync(placement, ex.Message, cancellationToken);
                return;
            }

            placement.Status = PlacementStatus.Done;
            placement.Error = null;
            await SaveAsync(placement, cancellationToken);
            await journalRepository.WriteAsync(
                timeProvider,
                placement,
                JournalLevel.Info,
                string.Format(
                    ApplyDoneFormat,
                    placement.Files.Count(f => f.State == PlacementFileState.Installed),
                    placement.Files.Count(f => f.State == PlacementFileState.Skipped)),
                cancellationToken);

            await CleanupAsync(placement, torrent, allTorrents, settings, cancellationToken);
        }

        public async Task RollbackAsync(Placement placement, CancellationToken cancellationToken) {
            placement.Status = PlacementStatus.RollingBack;
            await SaveAsync(placement, cancellationToken);
            try {
                await executor.RollbackAsync(placement, cancellationToken);
            } catch(PlacementException ex) {
                placement.Status = PlacementStatus.Failed;
                placement.Error = ex.Message;
                await SaveAsync(placement, cancellationToken);
                await journalRepository.WriteAsync(
                    timeProvider,
                    placement,
                    JournalLevel.Error,
                    string.Format(RollbackFailedFormat, ex.Message),
                    cancellationToken);
                logger.LogWarning("Откат раскладки {PlacementId} не выполнен: {Error}", placement.Id, ex.Message);
                return;
            }

            placement.Status = PlacementStatus.RolledBack;
            placement.Error = null;
            await SaveAsync(placement, cancellationToken);
            await journalRepository.WriteAsync(
                timeProvider,
                placement,
                JournalLevel.Info,
                RollbackDoneText,
                cancellationToken);
            logger.LogInformation("Откат раскладки {PlacementId} выполнен", placement.Id);
        }

        public async Task HandleRemovedAsync(Placement placement, CancellationToken cancellationToken) {
            switch(placement.Status) {
                case PlacementStatus.CleaningSource:
                    await CompleteSourceRemovalAsync(placement, cancellationToken);
                    break;
                case PlacementStatus.Applying:
                case PlacementStatus.RollingBack:
                    await FailAsync(placement, RemovedWhileProcessingText, cancellationToken);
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
                            RemovedBeforeApplyText),
                        cancellationToken);
                    logger.LogInformation(
                        "Раздача {TorrentName} исчезла из Transmission до раскладки",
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
            await journalRepository.WriteAsync(timeProvider, placement, JournalLevel.Info, FoundText, cancellationToken);
            await WriteWarningAsync(placement, result, cancellationToken);
            logger.LogInformation(
                "Найдена раздача {TorrentName}: статус {Status}, файлов {FileCount}",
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
            IReadOnlyList<TorrentDto> allTorrents,
            StowageSettings settings,
            CancellationToken cancellationToken) {
            if(placement.Status != PlacementStatus.Done
                || !placement.CoversAllFiles
                || placement.SourceRemoved
                || settings.Mode == ProcessingMode.DryRun
                || placement.Files.Any(f => f.State == PlacementFileState.Skipped)) {
                return;
            }

            Category? category = settings.Categories.FirstOrDefault(c => c.Id == placement.CategoryId);
            CleanupPolicy policy = category?.Cleanup ?? settings.DefaultCleanup;
            if(!CleanupDecider.IsDue(placement, torrent, policy, timeProvider.GetUtcNow())) {
                if(placement.Error != null) {
                    placement.Error = null;
                    await SaveAsync(placement, cancellationToken);
                }

                return;
            }

            string? refusal = FindRefusal(placement, torrent, allTorrents, settings);
            if(refusal != null) {
                await DeferRemovalAsync(placement, refusal, cancellationToken);
                return;
            }

            placement.Status = PlacementStatus.CleaningSource;
            placement.Error = null;
            await SaveAsync(placement, cancellationToken);
            await RemoveTorrentAsync(placement, torrent, settings.Transmission, cancellationToken);
        }

        async Task RemoveTorrentAsync(
            Placement placement,
            TorrentDto torrent,
            TransmissionConnection connection,
            CancellationToken cancellationToken) {
            try {
                await transmissionClient.RemoveWithDataAsync(connection, torrent.Id, cancellationToken);
            } catch(TransmissionException ex) {
                logger.LogWarning(
                    ex,
                    "Не удалось удалить раздачу {TorrentName} из Transmission: {Error}",
                    placement.TorrentName,
                    ex.Message);
                await DeferRemovalAsync(placement, ex.Message, cancellationToken);
                return;
            }

            await journalRepository.WriteAsync(
                timeProvider,
                placement,
                JournalLevel.Info,
                RemovalRequestedText,
                cancellationToken);
            logger.LogInformation("Запрошено удаление раздачи {TorrentName} из Transmission", placement.TorrentName);
        }

        async Task DeferRemovalAsync(Placement placement, string reason, CancellationToken cancellationToken) {
            if(placement.Error == reason) {
                return;
            }

            placement.Error = reason;
            await SaveAsync(placement, cancellationToken);
            await journalRepository.WriteAsync(
                timeProvider,
                placement,
                JournalLevel.Warning,
                string.Format(RemovalDeferredFormat, reason),
                cancellationToken);
            logger.LogWarning("Удаление раздачи {TorrentName} отложено: {Reason}", placement.TorrentName, reason);
        }

        async Task CompleteSourceRemovalAsync(Placement placement, CancellationToken cancellationToken) {
            List<string> remaining = placement.Files
                .Where(f => f.State == PlacementFileState.Installed && fileSystem.FileExists(f.Source))
                .Select(f => f.Source)
                .ToList();
            placement.SourceRemoved = true;
            placement.Status = PlacementStatus.Done;
            placement.Error = null;
            await SaveAsync(placement, cancellationToken);
            if(remaining.Count == 0) {
                await journalRepository.WriteAsync(
                    timeProvider,
                    placement,
                    JournalLevel.Info,
                    SourceRemovedText,
                    cancellationToken);
                logger.LogInformation("Раздача {TorrentName} удалена из Transmission", placement.TorrentName);
                return;
            }

            string files = string.Join(", ", remaining);
            await journalRepository.WriteAsync(
                timeProvider,
                placement,
                JournalLevel.Warning,
                string.Format(SourceFilesRemainFormat, files),
                cancellationToken);
            logger.LogWarning(
                "Раздача {TorrentName} удалена из Transmission, исходные файлы остались: {Files}",
                placement.TorrentName,
                files);
        }

        async Task FailAsync(Placement placement, string error, CancellationToken cancellationToken) {
            placement.Status = PlacementStatus.Failed;
            placement.Error = error;
            await SaveAsync(placement, cancellationToken);
            await journalRepository.WriteAsync(
                timeProvider,
                placement,
                JournalLevel.Error,
                string.Format(ApplyStoppedFormat, error),
                cancellationToken);
            logger.LogWarning("Раскладка {PlacementId} остановлена: {Error}", placement.Id, error);
        }

        Task SaveAsync(Placement placement, CancellationToken cancellationToken) {
            placement.UpdatedAt = timeProvider.GetUtcNow();
            return placementRepository.SaveAsync(placement, cancellationToken);
        }

        string? FindRefusal(
            Placement placement,
            TorrentDto torrent,
            IReadOnlyList<TorrentDto> allTorrents,
            StowageSettings settings) {
            foreach(PlacementFile file in placement.Files) {
                if(file.State != PlacementFileState.Installed
                    || fileSystem.GetFingerprint(file.Destination) != file.ResultFingerprint) {
                    return string.Format(LibraryChangedFormat, file.Destination);
                }

                if(fileSystem.GetFingerprint(file.Source) != file.SourceFingerprint) {
                    return string.Format(SourceChangedFormat, file.Source);
                }
            }

            HashSet<string> sources = placement.Files.Select(f => f.Source).ToHashSet();
            foreach(TorrentDto other in allTorrents) {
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
                        return string.Format(SharedFileFormat, source, other.Name);
                    }
                }
            }

            return null;
        }

        static (PlacementStatus Status, string? Error) Derive(PlanningResult result) {
            return result.Plan is { Files.Count: > 0 }
                ? (PlacementStatus.Planned, null)
                : (PlacementStatus.Unclassified, result.Plan?.Error ?? result.Classification.Reason);
        }

        static bool IsChanged(Placement placement, PlanningResult result) {
            (PlacementStatus status, string? error) = Derive(result);
            IEnumerable<(string, string, FileAction)> planned =
                (result.Plan?.Files ?? []).Select(f => (f.Source, f.Destination, f.Action));
            return placement.Status != status
                || placement.Error != error
                || placement.CategoryId != result.Classification.CategoryId
                || placement.Reason != result.Classification.Reason
                || !placement.Files.Select(f => (f.Source, f.Destination, f.Action)).SequenceEqual(planned);
        }

        static void ApplyPlan(Placement placement, PlanningResult result) {
            (PlacementStatus status, string? error) = Derive(result);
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
