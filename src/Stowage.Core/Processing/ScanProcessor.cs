using Microsoft.Extensions.Logging;
using Stowage.Core.Journal;
using Stowage.Core.Placements;
using Stowage.Core.Settings;
using Stowage.Core.Texts;
using Stowage.Core.Torrents;

namespace Stowage.Core.Processing {
    public class ScanProcessor(
        ITransmissionClient transmissionClient,
        ISettingsRepository settingsRepository,
        IPlacementRepository placementRepository,
        IJournalRepository journalRepository,
        PlacementProcessor placementProcessor,
        PlacementCommandProcessor commandProcessor,
        PlacementCommandQueue commandQueue,
        ScanState scanState,
        TimeProvider timeProvider,
        ILogger<ScanProcessor> logger) {
        public async Task RunAsync(CancellationToken cancellationToken) {
            StowageSettings settings = await settingsRepository.GetAsync(cancellationToken);
            TorrentSnapshot snapshot;
            try {
                snapshot = await transmissionClient.GetTorrentsAsync(settings.Transmission, cancellationToken);
            } catch(TransmissionException ex) {
                scanState.TransmissionConnected = false;
                scanState.TransmissionError = ex.Text;
                scanState.TransmissionVersion = null;
                logger.LogWarning("Transmission is unavailable: {Error}", ex.Message);
                StowageSettings rollbackSettings = await settingsRepository.GetAsync(cancellationToken);
                await ProcessCommandsAsync(
                    commandQueue.DequeueAll(PlacementCommandKind.Rollback), new TorrentSnapshot([], []), rollbackSettings, cancellationToken);
                if(rollbackSettings.Mode != ProcessingMode.DryRun) {
                    await ResumeRollbacksAsync(cancellationToken);
                }

                return;
            }

            IReadOnlyList<TorrentDto> torrents = snapshot.Torrents;
            scanState.TransmissionConnected = true;
            scanState.TransmissionError = null;
            if(scanState.TransmissionVersion == null) {
                scanState.TransmissionVersion = await GetVersionAsync(settings.Transmission, cancellationToken);
            }

            StowageSettings currentSettings = await settingsRepository.GetAsync(cancellationToken);
            if(!CanUseSnapshot(settings.Transmission, currentSettings)) {
                return;
            }

            settings = currentSettings;
            IReadOnlyList<PlacementCommand> commands = commandQueue.DequeueAll();
            await ProcessCommandsAsync(commands, snapshot, settings, cancellationToken);

            if(commands.Count > 0) {
                currentSettings = await settingsRepository.GetAsync(cancellationToken);
                if(!CanUseSnapshot(settings.Transmission, currentSettings)) {
                    return;
                }

                settings = currentSettings;
            }

            IReadOnlyList<Placement> placements = await placementRepository.GetAllAsync(cancellationToken);
            Dictionary<(string, DateTimeOffset), Placement> byTorrent =
                placements.ToDictionary(p => (p.TorrentHash, p.TorrentAddedAt));

            foreach(TorrentDto torrent in torrents) {
                byTorrent.TryGetValue((torrent.Hash, torrent.AddedAt), out Placement? placement);
                await GuardAsync(
                    $"torrent {torrent.Name}",
                    () => placementRepository.FindByTorrentAsync(torrent.Hash, torrent.AddedAt, cancellationToken),
                    () => placementProcessor.ProcessAsync(torrent, placement, snapshot, settings, cancellationToken),
                    cancellationToken);
            }

            HashSet<(string, DateTimeOffset)> present = torrents.Select(t => (t.Hash, t.AddedAt)).ToHashSet();
            foreach(Placement placement in placements.Where(
                p => !present.Contains((p.TorrentHash, p.TorrentAddedAt)) && !snapshot.UnreadableIds.Contains(p.TorrentId))) {
                await GuardAsync(
                    $"removed torrent {placement.TorrentName}",
                    () => Task.FromResult<Placement?>(placement),
                    () => placementProcessor.HandleRemovedAsync(placement, settings.Mode, cancellationToken),
                    cancellationToken);
            }

            DateTimeOffset retentionLimit = timeProvider.GetUtcNow() - TimeSpan.FromDays(settings.RetentionDays);
            int journalDeleted = await journalRepository.DeleteBeforeAsync(retentionLimit, cancellationToken);
            int placementsDeleted = await placementRepository.DeleteFinishedBeforeAsync(
                retentionLimit,
                torrents
                    .Select(t => t.Hash)
                    .Concat(placements.Where(p => snapshot.UnreadableIds.Contains(p.TorrentId)).Select(p => p.TorrentHash))
                    .ToHashSet(),
                cancellationToken);
            logger.LogDebug(
                "History cleanup: {JournalDeleted} journal entries, {PlacementsDeleted} placements",
                journalDeleted,
                placementsDeleted);

            scanState.LastScanAt = timeProvider.GetUtcNow();
        }

        bool CanUseSnapshot(TransmissionConnection connection, StowageSettings current) {
            if(connection == current.Transmission) {
                return true;
            }

            scanState.TransmissionVersion = null;
            commandQueue.RequestScan();
            return false;
        }

        async Task ProcessCommandsAsync(
            IReadOnlyList<PlacementCommand> commands,
            TorrentSnapshot snapshot,
            StowageSettings settings,
            CancellationToken cancellationToken) {
            foreach(PlacementCommand command in commands) {
                await GuardAsync(
                    $"command {command.Kind}",
                    () => placementRepository.FindAsync(command.PlacementId, cancellationToken),
                    () => commandProcessor.ProcessAsync(command, snapshot, settings, cancellationToken),
                    cancellationToken);
            }
        }

        async Task ResumeRollbacksAsync(CancellationToken cancellationToken) {
            IReadOnlyList<Placement> placements = await placementRepository.GetByStatusAsync(PlacementStatus.RollingBack, cancellationToken);
            foreach(Placement placement in placements) {
                await GuardAsync(
                    $"rollback {placement.TorrentName}",
                    () => Task.FromResult<Placement?>(placement),
                    () => placementProcessor.RollbackAsync(placement, cancellationToken),
                    cancellationToken);
            }
        }

        async Task<string?> GetVersionAsync(TransmissionConnection connection, CancellationToken cancellationToken) {
            try {
                return await transmissionClient.GetVersionAsync(connection, cancellationToken);
            } catch(TransmissionException ex) {
                logger.LogWarning("Could not get the Transmission version: {Error}", ex.Message);
                return null;
            }
        }

        async Task GuardAsync(
            string subject,
            Func<Task<Placement?>> findPlacement,
            Func<Task> action,
            CancellationToken cancellationToken) {
            try {
                await action();
            } catch(Exception ex) when(ex is not OperationCanceledException) {
                logger.LogError(ex, "Internal error while processing {Subject}", subject);
                Placement? placement = await findPlacement();
                if(placement == null) {
                    return;
                }

                LocalizedText message = new(TextCodes.InternalError, ("type", ex.GetType().Name), ("error", ex.Message));
                placement.Status = PlacementStatus.Failed;
                placement.Error = message;
                placement.UpdatedAt = timeProvider.GetUtcNow();
                await placementRepository.SaveAsync(placement, cancellationToken);
                await journalRepository.WriteAsync(timeProvider, placement, JournalLevel.Error, message, cancellationToken);
            }
        }
    }
}
