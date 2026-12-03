using Stowage.Core.Classification;
using Stowage.Core.Settings;
using Stowage.Core.Texts;
using Stowage.Core.Torrents;

namespace Stowage.Core.Planning {
    public class PlacementPlanner(TorrentClassifier classifier) {
        public PlanningResult Plan(TorrentDto torrent, Guid? manualCategoryId, StowageSettings settings) {
            Category? category = settings.Categories.FirstOrDefault(c => c.Id == manualCategoryId);
            ClassificationResult classification;
            if(category != null) {
                classification = new ClassificationResult(category.Id, null, new LocalizedText(TextCodes.CategoryChosenManually));
            } else {
                classification = classifier.Classify(torrent, settings.Rules);
                category = settings.Categories.FirstOrDefault(c => c.Id == classification.CategoryId);
            }

            PlacementPlan? plan = category == null ? null : PlacementPlanBuilder.Build(torrent, category, settings);
            return new PlanningResult(classification, category, plan);
        }
    }
}
