using Stowage.Core.Journal;
using Stowage.Core.Planning;
using Stowage.Core.Settings;
using Stowage.Core.Texts;

namespace Stowage.Core.Facades.Models {
    public record PlacementDetailDto : PlacementSummaryDto {
        public PlacementDetailDto(PlacementSummaryDto summary) : base(summary) {
        }

        public required FileAction Action { get; init; }
        public required bool CoversAllFiles { get; init; }
        public required IReadOnlyList<PlacementFileDto> Files { get; init; }
        public required IReadOnlyList<SkippedFile> SkippedFiles { get; init; }
        public required IReadOnlyList<JournalEntry> Journal { get; init; }
        public bool TorrentPresent { get; init; }
        public CleanupPolicy? PlannedCleanup { get; init; }
        public LocalizedText? RollbackError { get; init; }
    }
}
