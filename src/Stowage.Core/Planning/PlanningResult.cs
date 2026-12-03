using Stowage.Core.Classification;
using Stowage.Core.Settings;

namespace Stowage.Core.Planning {
    public record PlanningResult(ClassificationResult Classification, Category? Category, PlacementPlan? Plan);
}
