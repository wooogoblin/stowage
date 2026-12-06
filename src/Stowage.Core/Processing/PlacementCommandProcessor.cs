using Microsoft.Extensions.Logging;
using Stowage.Core.Journal;
using Stowage.Core.Placements;
using Stowage.Core.Settings;
using Stowage.Core.Texts;
using Stowage.Core.Torrents;

namespace Stowage.Core.Processing {
    public class PlacementCommandProcessor(
        IPlacementRepository placementRepository,
        IJournalRepository journalRepository,
        PlacementProcessor placementProcessor,
        PlacementCommandQueue commandQueue,
        ISettingsRepository settingsRepository,
        SettingsWriteLock settingsWriteLock,
        ITransmissionClient transmissionClient,
        TimeProvider timeProvider,
        ILogger<PlacementCommandProcessor> logger) {
        public async Task ProcessAsync(
            PlacementCommand command,
            TorrentSnapshot snapshot,
            StowageSettings settings,
            CancellationToken cancellationToken) {
            Placement? placement = await placementRepository.FindAsync(command.PlacementId, cancellationToken);
            if(placement == null) {
                logger.LogWarning(
                    "Command {Kind} dropped: placement {PlacementId} not found",
                    command.Kind,
                    command.PlacementId);
                return;
            }

            LocalizedText action = PlacementTexts.Command(command.Kind);
            Category? category = settings.Categories.FirstOrDefault(c => c.Id == command.CategoryId);
            if(command.Kind != PlacementCommandKind.Approve
                && (!PlacementActions.GetAvailable(placement, settings.Mode).Contains(command.Kind)
                    || command.Kind == PlacementCommandKind.AssignCategory && category == null)) {
                await WriteUnavailableAsync(placement, action, cancellationToken);
                return;
            }

            if(command.Kind == PlacementCommandKind.Rollback) {
                await placementProcessor.RollbackAsync(placement, cancellationToken);
                return;
            }

            bool needsComplete = command.Kind is PlacementCommandKind.Approve or PlacementCommandKind.AssignCategory or PlacementCommandKind.Retry;
            TorrentDto? torrent = FindTorrent(placement, snapshot);
            if(needsComplete && torrent is { IsComplete: true }) {
                try {
                    snapshot = await transmissionClient.GetTorrentAsync(settings.Transmission, torrent.Hash, cancellationToken);
                } catch(TransmissionException ex) {
                    logger.LogWarning("Command {Kind} deferred: {Error}", command.Kind, ex.Message);
                    commandQueue.Defer(command);
                    return;
                }

                if(snapshot.UnreadableIds.Count > 0) {
                    commandQueue.Defer(command);
                    return;
                }

                torrent = FindTorrent(placement, snapshot);
            }

            if(needsComplete && torrent is { IsComplete: false } || torrent == null && snapshot.UnreadableIds.Contains(placement.TorrentId)) {
                commandQueue.Defer(command);
                return;
            }

            if(torrent == null) {
                await WriteAsync(
                    placement,
                    JournalLevel.Warning,
                    new LocalizedText(TextCodes.TorrentGoneActionCancelled).With("action", action),
                    cancellationToken);
                return;
            }

            logger.LogInformation("Command {Kind} for placement {PlacementId}", command.Kind, placement.Id);
            switch(command.Kind) {
                case PlacementCommandKind.Approve:
                    await ApproveAsync(placement, torrent, command, settings.Transmission, cancellationToken);
                    break;
                case PlacementCommandKind.AssignCategory:
                    placement.ManualCategoryId = category!.Id;
                    await placementProcessor.ReplanAsync(placement, torrent, settings, cancellationToken);
                    await WriteAsync(
                        placement,
                        JournalLevel.Info,
                        new LocalizedText(TextCodes.CategoryAssigned, ("category", category.Name)),
                        cancellationToken);
                    if(placement.Status == PlacementStatus.Planned && settings.Mode == ProcessingMode.Automatic) {
                        await placementProcessor.ApplyAsync(placement, settings, cancellationToken);
                    }

                    break;
                case PlacementCommandKind.Retry:
                    if(placement.Files.Any(f => f.State is PlacementFileState.Staged or PlacementFileState.Installed)) {
                        await placementProcessor.ApplyAsync(placement, settings, cancellationToken);
                    } else {
                        await placementProcessor.ReplanAsync(placement, torrent, settings, cancellationToken);
                    }

                    break;
                case PlacementCommandKind.Ignore:
                    placement.Status = PlacementStatus.Ignored;
                    placement.Error = null;
                    placement.UpdatedAt = timeProvider.GetUtcNow();
                    await placementRepository.SaveAsync(placement, cancellationToken);
                    await WriteAsync(placement, JournalLevel.Info, new LocalizedText(TextCodes.IgnoredManually), cancellationToken);
                    break;
            }
        }

        static TorrentDto? FindTorrent(Placement placement, TorrentSnapshot snapshot) {
            return snapshot.Torrents.FirstOrDefault(
                t => t.Hash == placement.TorrentHash && t.AddedAt == placement.TorrentAddedAt);
        }

        async Task ApproveAsync(
            Placement placement,
            TorrentDto torrent,
            PlacementCommand command,
            TransmissionConnection scannedConnection,
            CancellationToken cancellationToken) {
            StowageSettings? approved = await settingsWriteLock.RunAsync<StowageSettings?>(async () => {
                StowageSettings current = await settingsRepository.GetAsync(cancellationToken);
                if(current.Transmission != scannedConnection) {
                    commandQueue.Defer(command);
                    return null;
                }

                if(!PlacementActions.GetAvailable(placement, current.Mode).Contains(PlacementCommandKind.Approve)) {
                    await WriteUnavailableAsync(placement, PlacementTexts.Command(command.Kind), cancellationToken);
                    return null;
                }

                if(await placementProcessor.ReplanAsync(placement, torrent, current, cancellationToken)
                    || command.PlanVersion == null || command.PlanVersion != placement.GetPlanVersion()) {
                    await WriteAsync(placement, JournalLevel.Info, new LocalizedText(TextCodes.PlanChangedApproveAgain), cancellationToken);
                    return null;
                }

                await placementProcessor.BeginApplyAsync(placement, cancellationToken);
                return current;
            }, cancellationToken);
            if(approved != null) {
                await placementProcessor.ApplyAsync(placement, approved, cancellationToken);
            }
        }

        Task WriteUnavailableAsync(Placement placement, LocalizedText action, CancellationToken cancellationToken) {
            return WriteAsync(
                placement,
                JournalLevel.Warning,
                new LocalizedText(TextCodes.ActionNoLongerAvailable).With("action", action),
                cancellationToken);
        }

        Task WriteAsync(Placement placement, JournalLevel level, LocalizedText message, CancellationToken cancellationToken) {
            return journalRepository.WriteAsync(timeProvider, placement, level, message, cancellationToken);
        }
    }
}
