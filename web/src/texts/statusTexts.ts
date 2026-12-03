import type { PlacementStatus } from "@/api/types";

export const statusTexts: Record<PlacementStatus, string> = {
    Unclassified: "Нужен разбор",
    Planned: "План готов",
    Applying: "Раскладывается",
    Done: "Разложено",
    Failed: "Ошибка",
    Ignored: "Пропущено",
    RollingBack: "Откатывается",
    RolledBack: "Откат выполнен",
    CleaningSource: "Очистка загрузок",
};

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
