import type { CategoryLayout } from "@/api/types";

export const layoutTexts: Record<CategoryLayout, { title: string; example: string }> = {
    PreserveStructure: {
        title: "Как в раздаче",
        example: "Раздача/Диск 1/01.flac → папка категории/Раздача/Диск 1/01.flac",
    },
    Flatten: {
        title: "Все файлы в одну папку",
        example: "Раздача/Диск 1/01.flac → папка категории/01.flac",
    },
    Template: {
        title: "По шаблону",
        example: "Название.S01E02.mkv → папка категории/Название/Season 01/Название.S01E02.mkv",
    },
};
