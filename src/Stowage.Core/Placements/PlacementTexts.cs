using Stowage.Core.Texts;

namespace Stowage.Core.Placements {
    public static class PlacementTexts {
        public static readonly IReadOnlyDictionary<PlacementCommandKind, string> CommandLabels =
            new Dictionary<PlacementCommandKind, string> {
                [PlacementCommandKind.Approve] = TextCodes.CommandApprove,
                [PlacementCommandKind.AssignCategory] = TextCodes.CommandAssignCategory,
                [PlacementCommandKind.Retry] = TextCodes.CommandRetry,
                [PlacementCommandKind.Ignore] = TextCodes.CommandIgnore,
                [PlacementCommandKind.Rollback] = TextCodes.CommandRollback
            };

        public static readonly IReadOnlyDictionary<PlacementStatus, string> StatusLabels =
            new Dictionary<PlacementStatus, string> {
                [PlacementStatus.Unclassified] = TextCodes.StatusUnclassified,
                [PlacementStatus.Planned] = TextCodes.StatusPlanned,
                [PlacementStatus.Applying] = TextCodes.StatusApplying,
                [PlacementStatus.Done] = TextCodes.StatusDone,
                [PlacementStatus.Failed] = TextCodes.StatusFailed,
                [PlacementStatus.Ignored] = TextCodes.StatusIgnored,
                [PlacementStatus.RollingBack] = TextCodes.StatusRollingBack,
                [PlacementStatus.RolledBack] = TextCodes.StatusRolledBack,
                [PlacementStatus.CleaningSource] = TextCodes.StatusCleaningSource
            };

        public static LocalizedText Command(PlacementCommandKind kind) {
            return new LocalizedText(CommandLabels[kind]);
        }

        public static LocalizedText Status(PlacementStatus status) {
            return new LocalizedText(StatusLabels[status]);
        }
    }
}
