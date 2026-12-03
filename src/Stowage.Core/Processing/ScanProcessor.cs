using Microsoft.Extensions.Logging;
using Stowage.Core.Journal;
using Stowage.Core.Placements;
using Stowage.Core.Settings;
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
        const string InternalErrorFormat = "Внутренняя ошибка: {0}: {1}";

        public async Task RunAsync(CancellationToken cancellationToken) {
            StowageSettings settings = await settingsRepository.GetAsync(cancellationToken);
            TorrentSnapshot snapshot;
            try {
                snapshot = await transmissionClient.GetTorrentsAsync(settings.Transmission, cancellationToken);
            } catch(TransmissionException ex) {
                scanState.TransmissionConnected = false;
                scanState.TransmissionError = ex.Message;
                scanState.TransmissionVersion = null;
                logger.LogWarning("Transmission недоступен: {Error}", ex.Message);
                return;
            }

            IReadOnlyList<TorrentDto> torrents = snapshot.Torrents;
            scanState.TransmissionConnected = true;
            scanState.TransmissionError = null;
            if(scanState.TransmissionVersion == null) {
                scanState.TransmissionVersion = await GetVersionAsync(settings.Transmission, cancellationToken);
            }

            foreach(PlacementCommand command in commandQueue.DequeueAll()) {
                await GuardAsync(
                    $"команда {command.Kind}",
                    () => placementRepository.FindAsync(command.PlacementId, cancellationToken),
                    () => commandProcessor.ProcessAsync(command, torrents, settings, cancellationToken),
                    cancellationToken);
            }

            IReadOnlyList<Placement> placements = await placementRepository.GetAllAsync(cancellationToken);
            Dictionary<(string, DateTimeOffset), Placement> byTorrent =
                placements.ToDictionary(p => (p.TorrentHash, p.TorrentAddedAt));

            foreach(TorrentDto torrent in torrents) {
                byTorrent.TryGetValue((torrent.Hash, torrent.AddedAt), out Placement? placement);
                await GuardAsync(
                    $"раздача {torrent.Name}",
                    () => placementRepository.FindByTorrentAsync(torrent.Hash, torrent.AddedAt, cancellationToken),
                    () => placementProcessor.ProcessAsync(torrent, placement, torrents, settings, cancellationToken),
                    cancellationToken);
            }

            HashSet<(string, DateTimeOffset)> present = torrents.Select(t => (t.Hash, t.AddedAt)).ToHashSet();
            foreach(Placement placement in placements.Where(
                p => !present.Contains((p.TorrentHash, p.TorrentAddedAt)) && !snapshot.UnreadableIds.Contains(p.TorrentId))) {
                await GuardAsync(
                    $"исчезнувшая раздача {placement.TorrentName}",
                    () => Task.FromResult<Placement?>(placement),
                    () => placementProcessor.HandleRemovedAsync(placement, cancellationToken),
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
                "Очистка истории: записей журнала {JournalDeleted}, раскладок {PlacementsDeleted}",
                journalDeleted,
                placementsDeleted);

            scanState.LastScanAt = timeProvider.GetUtcNow();
        }

        async Task<string?> GetVersionAsync(TransmissionConnection connection, CancellationToken cancellationToken) {
            try {
                return await transmissionClient.GetVersionAsync(connection, cancellationToken);
            } catch(TransmissionException ex) {
                logger.LogWarning("Не удалось получить версию Transmission: {Error}", ex.Message);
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
                logger.LogError(ex, "Внутренняя ошибка при обработке: {Subject}", subject);
                Placement? placement = await findPlacement();
                if(placement == null) {
                    return;
                }

                string message = string.Format(InternalErrorFormat, ex.GetType().Name, ex.Message);
                placement.Status = PlacementStatus.Failed;
                placement.Error = message;
                placement.UpdatedAt = timeProvider.GetUtcNow();
                await placementRepository.SaveAsync(placement, cancellationToken);
                await journalRepository.WriteAsync(timeProvider, placement, JournalLevel.Error, message, cancellationToken);
            }
        }
    }
}
