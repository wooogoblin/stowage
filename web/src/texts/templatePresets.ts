import type { Category } from "../api/types";
import type { MessageSchema } from "../i18n/en";

export type TemplateFields = Pick<
    Category,
    "template" | "namePattern" | "matchEachFile" | "keepSubfolders" | "nameMismatchPolicy"
>;

export const templatePresets: {
    key: keyof MessageSchema["templatePreset"];
    fields: TemplateFields;
}[] = [
    {
        key: "series",
        fields: {
            template: "{title}/Season {season:00}",
            namePattern: "",
            matchEachFile: false,
            keepSubfolders: false,
            nameMismatchPolicy: "PreserveStructure",
        },
    },
    {
        key: "movie",
        fields: {
            template: "{title} ({year})",
            namePattern: "^(?<title>.+)[ ._(\\[]+(?<year>(?:19|20)[0-9]{2})(?![0-9])",
            matchEachFile: false,
            keepSubfolders: true,
            nameMismatchPolicy: "PreserveStructure",
        },
    },
    {
        key: "music",
        fields: {
            template: "{artist}/{year} - {album}",
            namePattern: "^(?<artist>.+?) - (?<album>.+?) \\((?<year>[0-9]{4})\\)",
            matchEachFile: false,
            keepSubfolders: true,
            nameMismatchPolicy: "PreserveStructure",
        },
    },
    {
        key: "book",
        fields: {
            template: "{author}",
            namePattern: "^(?<author>.+?) - (?<title>.+?)(?:\\.(?:epub|fb2|mobi|azw3|djvu|pdf))?$",
            matchEachFile: false,
            keepSubfolders: true,
            nameMismatchPolicy: "PreserveStructure",
        },
    },
];
