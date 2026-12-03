using Stowage.Core.Classification;
using Stowage.Core.Planning;

namespace Stowage.Core.Facades.Models {
    public record PreviewResultDto(ClassificationResult Classification, PlacementPlan? Plan);
}
