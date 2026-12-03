import type { JournalLevel } from "@/api/types";

export const journalLevelTexts: Record<JournalLevel, { label: string; color: string }> = {
    Info: { label: "Информация", color: "info" },
    Warning: { label: "Внимание", color: "warning" },
    Error: { label: "Ошибка", color: "negative" },
};
