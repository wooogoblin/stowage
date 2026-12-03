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
import {
    actionTexts,
    cleanupTexts,
    collisionTexts,
    commandTexts,
    fileStateTexts,
    journalLevelTexts,
    layoutTexts,
    modeTexts,
    nameMismatchTexts,
    skipReasonTexts,
    statusColors,
    statusTexts,
} from "@/texts";

function strings(value: unknown): string[] {
    if (typeof value === "string") {
        return [value];
    }
    if (value && typeof value === "object") {
        return Object.values(value).flatMap(strings);
    }
    return [];
}

describe("texts dictionaries", () => {
    const cases: [string, readonly string[], Record<string, unknown>][] = [
        ["statusTexts", placementStatuses, statusTexts],
        ["statusColors", placementStatuses, statusColors],
        ["modeTexts", processingModes, modeTexts],
        ["layoutTexts", categoryLayouts, layoutTexts],
        ["actionTexts", fileActions, actionTexts],
        ["collisionTexts", collisionPolicies, collisionTexts],
        ["cleanupTexts", cleanupKinds, cleanupTexts],
        ["skipReasonTexts", skipReasons, skipReasonTexts],
        ["fileStateTexts", placementFileStates, fileStateTexts],
        ["commandTexts", placementCommandKinds, commandTexts],
        ["journalLevelTexts", journalLevels, journalLevelTexts],
        ["nameMismatchTexts", nameMismatchPolicies, nameMismatchTexts],
    ];

    it.each(cases)("%s has a non-empty text for every enum value", (_name, values, dictionary) => {
        for (const value of values) {
            const texts = strings(dictionary[value]);
            expect(texts.length, `${_name}.${value}`).toBeGreaterThan(0);
            for (const text of texts) {
                expect(text.trim(), `${_name}.${value}`).not.toBe("");
            }
        }
    });

    it.each(cases)("%s has no keys outside the enum", (_name, values, dictionary) => {
        expect(Object.keys(dictionary).sort()).toEqual([...values].sort());
    });

    it("queues command notices in the agreed form", () => {
        for (const kind of placementCommandKinds) {
            expect(commandTexts[kind].notice.startsWith("Поставлено в очередь: ")).toBe(true);
        }
    });
});
