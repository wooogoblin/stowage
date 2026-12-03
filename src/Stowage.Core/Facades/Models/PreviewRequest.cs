using Stowage.Core.Settings;

namespace Stowage.Core.Facades.Models {
    public record PreviewRequest(
        Guid? PlacementId,
        string? FileName,
        Guid? CategoryId,
        Category? DraftCategory,
        IReadOnlyList<ClassificationRule>? DraftRules);
}
