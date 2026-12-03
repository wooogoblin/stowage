import type { PlacementStatus, ProcessingMode } from "@/api/types";

export type PlacementFilterKey =
    "attention" | "review" | "approval" | "errors" | "working" | "done" | "other" | "all";

export const placementFilters: { key: PlacementFilterKey; label: string }[] = [
    { key: "attention", label: "Нужно внимание" },
    { key: "review", label: "Нужен разбор" },
    { key: "approval", label: "Ждут подтверждения" },
    { key: "errors", label: "Ошибки" },
    { key: "working", label: "В работе" },
    { key: "done", label: "Разложено" },
    { key: "other", label: "Пропущено и откаты" },
    { key: "all", label: "Все" },
];

const filterStatuses: Record<
    Exclude<PlacementFilterKey, "attention" | "all">,
    PlacementStatus[]
> = {
    review: ["Unclassified"],
    approval: ["Planned"],
    errors: ["Failed"],
    working: ["Applying", "RollingBack", "CleaningSource"],
    done: ["Done"],
    other: ["Ignored", "RolledBack"],
};

export function statusesForFilter(
    key: PlacementFilterKey,
    mode: ProcessingMode | null
): PlacementStatus[] | null {
    if (key === "all") {
        return null;
    }
    if (key === "attention") {
        const statuses: PlacementStatus[] = ["Unclassified", "Failed"];
        if (mode !== "DryRun") {
            statuses.push("Planned");
        }
        return statuses;
    }
    return filterStatuses[key];
}

export function countForFilter(
    key: PlacementFilterKey,
    counts: Record<PlacementStatus, number>,
    mode: ProcessingMode | null
): number {
    const statuses = statusesForFilter(key, mode);
    const all = Object.keys(counts) as PlacementStatus[];
    return (statuses ?? all).reduce((sum, status) => sum + (counts[status] ?? 0), 0);
}
