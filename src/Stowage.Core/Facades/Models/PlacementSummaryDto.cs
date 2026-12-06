using Stowage.Core.Placements;
using Stowage.Core.Texts;

namespace Stowage.Core.Facades.Models {
    public record PlacementSummaryDto(
        Guid Id,
        string TorrentName,
        PlacementStatus Status,
        Guid? CategoryId,
        string? CategoryName,
        LocalizedText Reason,
        LocalizedText? Error,
        string DestinationRoot,
        int FileCount,
        long TotalBytes,
        int SkippedCount,
        bool SourceRemoved,
        PlacementCommandKind? QueuedCommand,
        IReadOnlyList<PlacementCommandKind> AvailableActions,
        DateTimeOffset UpdatedAt) {
        public Guid? PlanVersion { get; init; }
    }
}
