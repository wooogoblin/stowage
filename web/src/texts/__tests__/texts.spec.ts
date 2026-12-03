import { describe, expect, it } from "vitest";
import {
    categoryLayouts,
    cleanupKinds,
    collisionPolicies,
    fileActions,
    journalLevels,
    nameMismatchPolicies,
    placementCommandKinds,
    placementFileStates,
    placementStatuses,
    processingModes,
    skipReasons,
} from "@/api/types";
import en from "@/i18n/en";
import ru from "@/i18n/ru";
import { journalLevelColors, modeColors, statusColors } from "@/texts";

function strings(value: unknown): string[] {
    if (typeof value === "string") {
        return [value];
    }
    if (value && typeof value === "object") {
        return Object.values(value).flatMap(strings);
    }
    return [];
}

const enumSections: [string, readonly string[]][] = [
    ["status", placementStatuses],
    ["mode", processingModes],
    ["layoutKind", categoryLayouts],
    ["fileAction", fileActions],
    ["collision", collisionPolicies],
    ["skipReason", skipReasons],
    ["fileState", placementFileStates],
    ["journalLevel", journalLevels],
    ["nameMismatch", nameMismatchPolicies],
];

describe("enum texts", () => {
    const cases = [
        ...enumSections.map(([section, values]) => ["en", section, values] as const),
        ...enumSections.map(([section, values]) => ["ru", section, values] as const),
    ];

    it.each(cases)("%s.%s has a non-empty text for every enum value", (locale, section, values) => {
        const dictionary = (locale === "en" ? en : ru) as unknown as Record<
            string,
            Record<string, unknown>
        >;
        for (const value of values) {
            const texts = strings(dictionary[section][value]);
            expect(texts.length, `${locale}.${section}.${value}`).toBeGreaterThan(0);
            for (const text of texts) {
                expect(text.trim(), `${locale}.${section}.${value}`).not.toBe("");
            }
        }
    });

    it.each(enumSections)("%s has no keys outside the enum", (section, values) => {
        const keys = Object.keys((en as unknown as Record<string, object>)[section]);
        expect(keys.sort()).toEqual([...values].sort());
    });

    it("has every cleanup kind and command", () => {
        for (const kind of cleanupKinds) {
            expect(en.cleanup[kind].trim()).not.toBe("");
        }
        for (const kind of placementCommandKinds) {
            expect(en.command[kind].label.trim()).not.toBe("");
            expect(en.command[kind].notice.startsWith("Queued: ")).toBe(true);
            expect(ru.command[kind].notice.startsWith("Поставлено в очередь: ")).toBe(true);
        }
    });
});

describe("colors", () => {
    const cases: [string, readonly string[], Record<string, string>][] = [
        ["statusColors", placementStatuses, statusColors],
        ["journalLevelColors", journalLevels, journalLevelColors],
        ["modeColors", processingModes, modeColors],
    ];

    it.each(cases)("%s covers exactly the enum", (_name, values, colors) => {
        expect(Object.keys(colors).sort()).toEqual([...values].sort());
    });
});
