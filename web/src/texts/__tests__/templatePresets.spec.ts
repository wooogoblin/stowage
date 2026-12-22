import { describe, expect, it } from "vitest";
import { templatePresets } from "../templatePresets";

describe("templatePresets", () => {
    it("lists the four presets in the documented order", () => {
        expect(templatePresets.map(preset => preset.key)).toEqual([
            "series",
            "movie",
            "music",
            "book",
        ]);
    });

    it("matches the documented preset values", () => {
        expect(templatePresets.map(preset => preset.fields)).toEqual([
            {
                template: "{title}/Season {season:00}",
                namePattern: "",
                matchEachFile: false,
                keepSubfolders: false,
                nameMismatchPolicy: "PreserveStructure",
            },
            {
                template: "{title} ({year})",
                namePattern: String.raw`^(?<title>.+)[ ._(\[]+(?<year>(?:19|20)[0-9]{2})(?![0-9])`,
                matchEachFile: false,
                keepSubfolders: true,
                nameMismatchPolicy: "PreserveStructure",
            },
            {
                template: "{artist}/{year} - {album}",
                namePattern: String.raw`^(?<artist>.+?) - (?<album>.+?) \((?<year>[0-9]{4})\)`,
                matchEachFile: false,
                keepSubfolders: true,
                nameMismatchPolicy: "PreserveStructure",
            },
            {
                template: "{author}",
                namePattern: String.raw`^(?<author>.+?) - (?<title>.+?)(?:\.(?:epub|fb2|mobi|azw3|djvu|pdf))?$`,
                matchEachFile: false,
                keepSubfolders: true,
                nameMismatchPolicy: "PreserveStructure",
            },
        ]);
    });

    it("has patterns that compile in JavaScript", () => {
        for (const preset of templatePresets) {
            expect(() => new RegExp(preset.fields.namePattern, "i")).not.toThrow();
        }
    });
});
