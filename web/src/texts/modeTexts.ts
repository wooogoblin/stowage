import type { ProcessingMode } from "@/api/types";

export interface ModeText {
    title: string;
    badge: string;
    description: string;
    color: string;
}

export const modeTexts: Record<ProcessingMode, ModeText> = {
    DryRun: {
        title: "Пробный режим",
        badge: "Пробный режим",
        description:
            "Stowage только строит планы и ничего не меняет на диске. Подходит, чтобы проверить правила и папки.",
        color: "warning",
    },
    Approval: {
        title: "С подтверждением",
        badge: "С подтверждением",
        description:
            "Файлы раскладываются только после вашего подтверждения: вы видите план и нажимаете «Разложить».",
        color: "info",
    },
    Automatic: {
        title: "Автоматически",
        badge: "Автоматически",
        description:
            "Завершённые раздачи раскладываются сразу, как только правила их распознали. Откатить можно из деталей раздачи.",
        color: "positive",
    },
};
