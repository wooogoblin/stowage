import type { Category, CategoryDiagnosticsDto } from "@/api/types";

export type FolderState = "notSet" | "notChecked" | "problem" | "hardlinkUnknown" | "ok";

export function folderState(
    category: Category,
    info: CategoryDiagnosticsDto | undefined
): FolderState {
    if (!category.destination) {
        return "notSet";
    }
    if (!info || info.destination !== category.destination) {
        return "notChecked";
    }
    if (!info.exists || !info.writable) {
        return "problem";
    }
    if (category.action !== "Copy" && !info.hardlinkSupported) {
        return info.message?.code === "noFilesForHardlinkCheck" ? "hardlinkUnknown" : "problem";
    }
    return "ok";
}
