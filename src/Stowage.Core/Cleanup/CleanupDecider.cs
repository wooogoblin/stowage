using Stowage.Core.Placements;
using Stowage.Core.Settings;
using Stowage.Core.Torrents;

namespace Stowage.Core.Cleanup {
    public static class CleanupDecider {
        public static CleanupPolicy PolicyFor(Placement placement, StowageSettings settings) {
            Category? category = settings.Categories.FirstOrDefault(c => c.Id == placement.CategoryId);
            return category?.Cleanup ?? settings.DefaultCleanup;
        }

        public static bool HasUnplacedFiles(Placement placement) {
            return !placement.CoversAllFiles || placement.Files.Any(f => f.State == PlacementFileState.Skipped);
        }

        public static bool IsDue(Placement placement, TorrentDto torrent, CleanupPolicy policy, DateTimeOffset now) {
            if(placement.Action == FileAction.Move) {
                return true;
            }

            switch(policy.Kind) {
                case CleanupKind.Immediately:
                    return true;
                case CleanupKind.AfterThreshold:
                    bool ratioReached = policy.Ratio is > 0 && torrent.UploadRatio >= policy.Ratio;
                    bool seededLongEnough = policy.SeedDays is > 0
                        && torrent.DoneAt != null
                        && now - torrent.DoneAt.Value >= TimeSpan.FromDays(policy.SeedDays.Value);
                    return ratioReached || seededLongEnough;
                default:
                    return false;
            }
        }
    }
}
