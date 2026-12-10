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
            if(!PlacementActions.GetAvailable(placement, settings.Mode).Contains(command.Kind)
                || command.Kind == PlacementCommandKind.AssignCategory && category == null) {
                await WriteAsync(
                    placement,
                    JournalLevel.Warning,
                    new LocalizedText(TextCodes.ActionNoLongerAvailable).With("action", action),
                    cancellationToken);
                return;
            }

            if(command.Kind == PlacementCommandKind.Rollback) {
                logger.LogInformation("Command {Kind} for placement {PlacementId}", command.Kind, placement.Id);
                await placementProcessor.RollbackAsync(placement, cancellationToken);
                return;
            }

            TorrentDto? torrent = snapshot.Torrents.FirstOrDefault(
                t => t.Hash == placement.TorrentHash && t.AddedAt == placement.TorrentAddedAt);
            if(torrent == null) {
                await WriteAsync(
                    placement,
                    JournalLevel.Warning,
                    new LocalizedText(TextCodes.TorrentGoneActionCancelled).With("action", action),
                    cancellationToken);
                return;
            }

            if(!torrent.IsComplete && command.Kind is PlacementCommandKind.Approve or PlacementCommandKind.Retry) {
                await WriteAsync(
                    placement,
                    JournalLevel.Warning,
                    new LocalizedText(TextCodes.TorrentIncompleteActionCancelled).With("action", action),
                    cancellationToken);
                return;
            }

            logger.LogInformation("Command {Kind} for placement {PlacementId}", command.Kind, placement.Id);
            switch(command.Kind) {
                case PlacementCommandKind.Approve:
                    if(await placementProcessor.ReplanAsync(placement, torrent, settings, cancellationToken)) {
                        await WriteAsync(
                            placement,
                            JournalLevel.Info,
                            new LocalizedText(TextCodes.PlanChangedApproveAgain),
                            cancellationToken);
                    } else {
                        await placementProcessor.ApplyAsync(placement, torrent, snapshot, settings, cancellationToken);
                    }

                    break;
                case PlacementCommandKind.AssignCategory:
                    placement.ManualCategoryId = category!.Id;
                    await placementProcessor.ReplanAsync(placement, torrent, settings, cancellationToken);
                    await WriteAsync(
                        placement,
                        JournalLevel.Info,
                        new LocalizedText(TextCodes.CategoryAssigned, ("category", category.Name)),
                        cancellationToken);
                    if(placement.Status == PlacementStatus.Planned && settings.Mode == ProcessingMode.Automatic && torrent.IsComplete) {
                        await placementProcessor.ApplyAsync(placement, torrent, snapshot, settings, cancellationToken);
                    }

                    break;
                case PlacementCommandKind.Retry:
                    if(placement.Files.Any(f => f.State is PlacementFileState.Staged or PlacementFileState.Installed)) {
                        await placementProcessor.ApplyAsync(placement, torrent, snapshot, settings, cancellationToken);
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

        Task WriteAsync(Placement placement, JournalLevel level, LocalizedText message, CancellationToken cancellationToken) {
            return journalRepository.WriteAsync(timeProvider, placement, level, message, cancellationToken);
        }
    }
}
