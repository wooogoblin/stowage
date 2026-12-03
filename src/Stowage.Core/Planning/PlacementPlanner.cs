using Stowage.Core.Classification;
using Stowage.Core.Settings;
using Stowage.Core.Torrents;

namespace Stowage.Core.Planning {
    public class PlacementPlanner(TorrentClassifier classifier) {
        const string ManualReason = "Категория выбрана вручную";

        public PlanningResult Plan(TorrentDto torrent, Guid? manualCategoryId, StowageSettings settings) {
            Category? category = settings.Categories.FirstOrDefault(c => c.Id == manualCategoryId);
            ClassificationResult classification;
            if(category != null) {
                classification = new ClassificationResult(category.Id, null, ManualReason);
            } else {
                classification = classifier.Classify(torrent, settings.Rules);
                category = settings.Categories.FirstOrDefault(c => c.Id == classification.CategoryId);
            }

            PlacementPlan? plan = category == null ? null : PlacementPlanBuilder.Build(torrent, category, settings);
            return new PlanningResult(classification, category, plan);
        }
    }
}
