using Stowage.Core.Settings;

namespace Stowage.Core.Placements {
    public static class PlacementActions {
        public static IReadOnlySet<PlacementCommandKind> GetAvailable(Placement placement, ProcessingMode mode) {
            HashSet<PlacementCommandKind> available = [];
            PlacementStatus status = placement.Status;
            bool hasActiveFiles = placement.Files.Any(
                f => f.State is PlacementFileState.Staged or PlacementFileState.Installed);
            bool isDryRun = mode == ProcessingMode.DryRun;

            if(status == PlacementStatus.Planned && !isDryRun) {
                available.Add(PlacementCommandKind.Approve);
            }

            if(status is PlacementStatus.Unclassified or PlacementStatus.Planned or PlacementStatus.Failed
                or PlacementStatus.Ignored or PlacementStatus.RolledBack && !hasActiveFiles) {
                available.Add(PlacementCommandKind.AssignCategory);
            }

            if(status is PlacementStatus.Failed or PlacementStatus.RolledBack or PlacementStatus.Ignored
                && (!hasActiveFiles || !isDryRun)) {
                available.Add(PlacementCommandKind.Retry);
            }

            if(status is PlacementStatus.Unclassified or PlacementStatus.Planned or PlacementStatus.Failed
                or PlacementStatus.RolledBack && !hasActiveFiles) {
                available.Add(PlacementCommandKind.Ignore);
            }

            if(status is PlacementStatus.Done or PlacementStatus.Failed
                && hasActiveFiles && !placement.SourceRemoved && !isDryRun) {
                available.Add(PlacementCommandKind.Rollback);
            }

            return available;
        }
    }
}
