using Stowage.Core.Texts;

namespace Stowage.Core.Planning {
    public record PlacementPlan(
        Guid CategoryId,
        string DestinationRoot,
        IReadOnlyList<PlannedFile> Files,
        IReadOnlyList<SkippedFile> SkippedFiles,
        bool CoversAllFiles,
        LocalizedText? Error,
        LocalizedText? Warning);
}
