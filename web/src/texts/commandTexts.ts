import type { PlacementCommandKind } from "@/api/types";

export const commandTexts: Record<PlacementCommandKind, { label: string; notice: string }> = {
    Approve: { label: "Разложить", notice: "Поставлено в очередь: раскладка" },
    AssignCategory: {
        label: "Выбрать категорию",
        notice: "Поставлено в очередь: назначение категории",
    },
    Retry: { label: "Повторить", notice: "Поставлено в очередь: повторная попытка" },
    Ignore: { label: "Пропустить", notice: "Поставлено в очередь: пропуск раздачи" },
    Rollback: { label: "Откатить", notice: "Поставлено в очередь: откат" },
};
