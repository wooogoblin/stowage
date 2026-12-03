import type { JournalLevel, PlacementStatus, ProcessingMode } from "@/api/types";

export const statusColors: Record<PlacementStatus, string> = {
    Unclassified: "warning",
    Planned: "info",
    Applying: "primary",
    Done: "positive",
    Failed: "negative",
    Ignored: "grey-7",
    RollingBack: "primary",
    RolledBack: "grey-7",
    CleaningSource: "primary",
};

export const journalLevelColors: Record<JournalLevel, string> = {
    Info: "info",
    Warning: "warning",
    Error: "negative",
};

export const modeColors: Record<ProcessingMode, string> = {
    DryRun: "warning",
    Approval: "info",
    Automatic: "positive",
};
