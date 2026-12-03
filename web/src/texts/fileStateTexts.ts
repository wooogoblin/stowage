import type { PlacementFileState } from "@/api/types";

export const fileStateTexts: Record<PlacementFileState, string> = {
    Pending: "Ожидает",
    Staged: "Подготовлен",
    Installed: "На месте",
    Skipped: "Пропущен",
    RolledBack: "Убран",
};
