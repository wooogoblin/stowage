import type { SkipReason } from "@/api/types";

export const skipReasonTexts: Record<SkipReason, string> = {
    NotWanted: "Файл не скачивается",
    ExtensionFiltered: "Расширение не входит в фильтр категории",
    Extra: "Служебный файл (сэмпл, nfo и т. п.)",
    TooSmall: "Меньше минимального размера",
    InvalidName: "Недопустимое имя файла",
    TemplateFailed: "Шаблон не подошёл",
};
