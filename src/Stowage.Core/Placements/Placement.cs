using Stowage.Core.Planning;
using Stowage.Core.Settings;
using Stowage.Core.Texts;

namespace Stowage.Core.Placements {
    public class Placement {
        public Guid Id { get; set; }
        public string TorrentHash { get; set; } = "";
        public DateTimeOffset TorrentAddedAt { get; set; }
        public int TorrentId { get; set; }
        public string TorrentName { get; set; } = "";
        public PlacementStatus Status { get; set; }
        public Guid? CategoryId { get; set; }
        public Guid? ManualCategoryId { get; set; }
        public LocalizedText Reason { get; set; } = new(TextCodes.Text, ("text", ""));
        public LocalizedText? Error { get; set; }
        public FileAction Action { get; set; }
        public string DestinationRoot { get; set; } = "";
        public bool CoversAllFiles { get; set; }
        public CleanupPolicy? PlannedCleanup { get; set; }
        public CollisionPolicy? PlannedCollisionPolicy { get; set; }
        public bool TorrentPresent { get; set; } = true;
        public bool SourceRemoved { get; set; }
        public List<PlacementFile> Files { get; set; } = [];
        public List<SkippedFile> SkippedFiles { get; set; } = [];
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset UpdatedAt { get; set; }

        public Guid? GetPlanVersion() => Files.MinBy(f => f.Order)?.Id;
    }
}
