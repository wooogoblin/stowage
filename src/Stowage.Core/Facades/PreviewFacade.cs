using Stowage.Core.Classification;
using Stowage.Core.Facades.Models;
using Stowage.Core.Placements;
using Stowage.Core.Planning;
using Stowage.Core.Settings;
using Stowage.Core.Torrents;
using Stowage.Core.Validation;

namespace Stowage.Core.Facades {
    public class PreviewFacade(
        ISettingsRepository settingsRepository,
        IPlacementRepository placementRepository,
        ITransmissionClient transmissionClient,
        TorrentClassifier classifier,
        PlacementPlanner planner) {
        const long HypotheticalFileLength = 1024L * 1024L * 1024L;
        const string TorrentGoneText = "Раздачи больше нет в Transmission";
        const string PlacementNotFoundText = "Раскладка не найдена";
        const string CategoryNotFoundText = "Категория не найдена";
        const string NothingToPreviewText = "Выберите раздачу или введите имя файла";

        public async Task<PreviewResultDto> PreviewAsync(PreviewRequest request, CancellationToken cancellationToken) {
            StowageSettings saved = await settingsRepository.GetAsync(cancellationToken);
            StowageSettings settings = Validate(saved with {
                Categories = WithDraftCategory(saved.Categories, request.DraftCategory),
                Rules = request.DraftRules ?? saved.Rules
            });

            Guid? categoryId = request.CategoryId;
            if(categoryId != null && settings.Categories.All(c => c.Id != categoryId)) {
                throw new StowageValidationException([new ValidationError("categoryId", CategoryNotFoundText)]);
            }

            TorrentDto torrent;
            if(request.PlacementId != null) {
                Placement placement = await placementRepository.FindAsync(request.PlacementId.Value, cancellationToken)
                    ?? throw new StowageValidationException([new ValidationError("placementId", PlacementNotFoundText)]);
                IReadOnlyList<TorrentDto> torrents =
                    (await transmissionClient.GetTorrentsAsync(saved.Transmission, cancellationToken)).Torrents;
                torrent = torrents.FirstOrDefault(t => t.Hash == placement.TorrentHash && t.AddedAt == placement.TorrentAddedAt)
                    ?? throw new StowageValidationException([new ValidationError("placementId", TorrentGoneText)]);
                categoryId ??= placement.ManualCategoryId;
            } else if(!string.IsNullOrWhiteSpace(request.FileName)) {
                torrent = BuildHypotheticalTorrent(request.FileName, settings);
            } else {
                throw new StowageValidationException([new ValidationError("fileName", NothingToPreviewText)]);
            }

            return ToPreview(planner.Plan(torrent, categoryId, settings));
        }

        public async Task<IReadOnlyList<RulePreviewDto>> PreviewRulesAsync(
            IReadOnlyList<ClassificationRule> rules,
            CancellationToken cancellationToken) {
            StowageSettings saved = await settingsRepository.GetAsync(cancellationToken);
            Validate(saved with { Rules = rules });
            IReadOnlyList<TorrentDto> torrents =
                (await transmissionClient.GetTorrentsAsync(saved.Transmission, cancellationToken)).Torrents;
            List<RulePreviewDto> previews = [];
            foreach(TorrentDto torrent in torrents.Where(t => t.IsComplete)) {
                ClassificationResult savedResult = classifier.Classify(torrent, saved.Rules);
                ClassificationResult draftResult = classifier.Classify(torrent, rules);
                previews.Add(new RulePreviewDto(
                    torrent.Name,
                    savedResult.CategoryId,
                    savedResult.RuleName,
                    draftResult.CategoryId,
                    draftResult.RuleName));
            }

            return previews;
        }

        public async Task<IReadOnlyList<TorrentPlanDto>> PlanAllAsync(CancellationToken cancellationToken) {
            StowageSettings settings = await settingsRepository.GetAsync(cancellationToken);
            IReadOnlyList<TorrentDto> torrents =
                (await transmissionClient.GetTorrentsAsync(settings.Transmission, cancellationToken)).Torrents;
            List<TorrentPlanDto> plans = [];
            foreach(TorrentDto torrent in torrents.Where(t => t.IsComplete)) {
                PlanningResult result = planner.Plan(torrent, null, settings);
                plans.Add(new TorrentPlanDto(torrent.Name, result.Category?.Name, ToPreview(result)));
            }

            return plans;
        }

        static IReadOnlyList<Category> WithDraftCategory(IReadOnlyList<Category> categories, Category? draft) {
            if(draft == null) {
                return categories;
            }

            List<Category> result = [.. categories];
            int index = result.FindIndex(c => c.Id == draft.Id);
            if(index >= 0) {
                result[index] = draft;
            } else {
                result.Add(draft);
            }

            return result;
        }

        static PreviewResultDto ToPreview(PlanningResult result) {
            return new PreviewResultDto(result.Classification, result.Plan);
        }

        static StowageSettings Validate(StowageSettings settings) {
            IReadOnlyList<ValidationError> errors = StowageSettingsValidator.Validate(settings);
            if(errors.Count > 0) {
                throw new StowageValidationException(errors);
            }

            return settings;
        }

        static TorrentDto BuildHypotheticalTorrent(string fileName, StowageSettings settings) {
            return new TorrentDto(
                0,
                "",
                fileName,
                settings.PathMapping.TransmissionDownloadDir,
                TorrentStatus.Seeding,
                1,
                1,
                DateTimeOffset.UnixEpoch,
                null,
                0,
                [],
                [],
                [new TorrentFileDto(fileName, HypotheticalFileLength, HypotheticalFileLength, true)]);
        }
    }
}
