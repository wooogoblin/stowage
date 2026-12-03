import type { Category } from "../api/types";

export type TemplateFields = Pick<
    Category,
    "template" | "namePattern" | "matchEachFile" | "keepSubfolders" | "nameMismatchPolicy"
>;

export const templatePresets: { name: string; fields: TemplateFields }[] = [
    {
        name: "Сериал",
        fields: {
            template: "{title}/Season {season:00}",
            namePattern: "",
            matchEachFile: false,
            keepSubfolders: false,
            nameMismatchPolicy: "Skip",
        },
    },
    {
        name: "Фильм",
        fields: {
            template: "{title} ({year})",
            namePattern: "^(?<title>.+)[ ._(\\[]+(?<year>(?:19|20)[0-9]{2})(?![0-9])",
            matchEachFile: false,
            keepSubfolders: true,
            nameMismatchPolicy: "PreserveStructure",
        },
    },
    {
        name: "Музыка",
        fields: {
            template: "{artist}/{year} - {album}",
            namePattern: "^(?<artist>.+?) - (?<album>.+?) \\((?<year>[0-9]{4})\\)",
            matchEachFile: false,
            keepSubfolders: true,
            nameMismatchPolicy: "PreserveStructure",
        },
    },
    {
        name: "Книга",
        fields: {
            template: "{author}",
            namePattern: "^(?<author>.+?) - (?<title>.+?)(?:\\.(?:epub|fb2|mobi|azw3|djvu|pdf))?$",
            matchEachFile: false,
            keepSubfolders: true,
            nameMismatchPolicy: "PreserveStructure",
        },
    },
];
