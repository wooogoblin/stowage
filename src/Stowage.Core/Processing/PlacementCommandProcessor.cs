using Microsoft.Extensions.Logging;
using Stowage.Core.Journal;
using Stowage.Core.Placements;
using Stowage.Core.Settings;
using Stowage.Core.Torrents;

namespace Stowage.Core.Processing {
    public class PlacementCommandProcessor(
        IPlacementRepository placementRepository,
        IJournalRepository journalRepository,
        PlacementProcessor placementProcessor,
        TimeProvider timeProvider,
        ILogger<PlacementCommandProcessor> logger) {
        const string UnavailableFormat = "Действие «{0}» больше недоступно";
        const string TorrentGoneFormat = "Раздачи больше нет в Transmission, действие «{0}» отменено";
        const string PlanChangedText = "План изменился, подтвердите заново";
        const string ManualCategoryFormat = "Категория выбрана вручную: {0}";
        const string IgnoredText = "Раздача пропущена вручную";

        public async Task ProcessAsync(
            PlacementCommand command,
            IReadOnlyList<TorrentDto> allTorrents,
            StowageSettings settings,
            CancellationToken cancellationToken) {
            Placement? placement = await placementRepository.FindAsync(command.PlacementId, cancellationToken);
            if(placement == null) {
                logger.LogWarning(
                    "Команда {Kind} отброшена: раскладка {PlacementId} не найдена",
                    command.Kind,
                    command.PlacementId);
                return;
            }

            string label = PlacementTexts.CommandLabels[command.Kind];
            Category? category = settings.Categories.FirstOrDefault(c => c.Id == command.CategoryId);
            if(!PlacementActions.GetAvailable(placement, settings.Mode).Contains(command.Kind)
                || command.Kind == PlacementCommandKind.AssignCategory && category == null) {
                await WriteAsync(placement, JournalLevel.Warning, string.Format(UnavailableFormat, label), cancellationToken);
                return;
            }

            TorrentDto? torrent = allTorrents.FirstOrDefault(
                t => t.Hash == placement.TorrentHash && t.AddedAt == placement.TorrentAddedAt);
            if(torrent == null) {
                await WriteAsync(placement, JournalLevel.Warning, string.Format(TorrentGoneFormat, label), cancellationToken);
                return;
            }

            logger.LogInformation("Команда {Kind} для раскладки {PlacementId}", command.Kind, placement.Id);
            switch(command.Kind) {
                case PlacementCommandKind.Approve:
                    if(await placementProcessor.ReplanAsync(placement, torrent, settings, cancellationToken)) {
                        await WriteAsync(placement, JournalLevel.Info, PlanChangedText, cancellationToken);
                    } else {
                        await placementProcessor.ApplyAsync(placement, torrent, allTorrents, settings, cancellationToken);
                    }

                    break;
                case PlacementCommandKind.AssignCategory:
                    placement.ManualCategoryId = category!.Id;
                    await placementProcessor.ReplanAsync(placement, torrent, settings, cancellationToken);
                    await WriteAsync(
                        placement,
                        JournalLevel.Info,
                        string.Format(ManualCategoryFormat, category.Name),
                        cancellationToken);
                    if(placement.Status == PlacementStatus.Planned && settings.Mode == ProcessingMode.Automatic) {
                        await placementProcessor.ApplyAsync(placement, torrent, allTorrents, settings, cancellationToken);
                    }

                    break;
                case PlacementCommandKind.Retry:
                    if(placement.Files.Any(f => f.State is PlacementFileState.Staged or PlacementFileState.Installed)) {
                        await placementProcessor.ApplyAsync(placement, torrent, allTorrents, settings, cancellationToken);
                    } else {
                        await placementProcessor.ReplanAsync(placement, torrent, settings, cancellationToken);
                    }

                    break;
                case PlacementCommandKind.Ignore:
                    placement.Status = PlacementStatus.Ignored;
                    placement.Error = null;
                    placement.UpdatedAt = timeProvider.GetUtcNow();
                    await placementRepository.SaveAsync(placement, cancellationToken);
                    await WriteAsync(placement, JournalLevel.Info, IgnoredText, cancellationToken);
                    break;
                case PlacementCommandKind.Rollback:
                    await placementProcessor.RollbackAsync(placement, cancellationToken);
                    break;
            }
        }

        Task WriteAsync(Placement placement, JournalLevel level, string message, CancellationToken cancellationToken) {
            return journalRepository.WriteAsync(timeProvider, placement, level, message, cancellationToken);
        }
    }
}
