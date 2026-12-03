import type { FileAction } from "@/api/types";

export const actionTexts: Record<FileAction, { title: string; description: string }> = {
    Hardlink: {
        title: "Жёсткая ссылка",
        description: "Рекомендуется: место не тратится, раздача продолжает сидироваться.",
    },
    Copy: {
        title: "Копия",
        description: "Для другой файловой системы или если файлы будут меняться.",
    },
    Move: {
        title: "Переместить",
        description:
            "После раскладки раздача удаляется из Transmission вместе с файлами в загрузках.",
    },
};
