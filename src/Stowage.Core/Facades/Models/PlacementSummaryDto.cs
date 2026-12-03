using Stowage.Core.Placements;

namespace Stowage.Core.Facades.Models {
    public record PlacementSummaryDto(
        Guid Id,
        string TorrentName,
        PlacementStatus Status,
        Guid? CategoryId,
        string? CategoryName,
        string Reason,
        string? Error,
        string DestinationRoot,
        int FileCount,
        long TotalBytes,
        int SkippedCount,
        bool SourceRemoved,
        PlacementCommandKind? QueuedCommand,
        IReadOnlyList<PlacementCommandKind> AvailableActions,
        DateTimeOffset UpdatedAt);
}
