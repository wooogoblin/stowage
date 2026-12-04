import { beforeEach, describe, expect, it } from "vitest";
import type { Category, ClassificationRule } from "@/api/types";
import { bluRayPattern, episodePattern } from "@/texts/knownPatterns";
import { describeRule } from "../describeRule";
import { withI18n } from "@/test/i18n";

beforeEach(() => {
    withI18n();
});

const categories = [
    { id: "c-series", name: "TV Shows" },
    { id: "c-movies", name: "Movies" },
] as Category[];

function rule(part: Partial<ClassificationRule>): ClassificationRule {
    return {
        id: "r1",
        name: "Rule",
        enabled: true,
        categoryId: "c-series",
        labels: [],
        trackerDomain: "",
        namePattern: "",
        extensions: [],
        minExtensionSharePercent: 80,
        maxMatchingFiles: null,
        ...part,
    };
}

describe("describeRule", () => {
    it("describes a single label", () => {
        expect(describeRule(rule({ labels: ["series"] }), categories)).toBe(
            "If label series → TV Shows"
        );
    });

    it("joins several labels with or", () => {
        expect(describeRule(rule({ labels: ["series", "tv"] }), categories)).toBe(
            "If label series or tv → TV Shows"
        );
    });

    it("describes the tracker domain", () => {
        expect(describeRule(rule({ trackerDomain: "rutracker.org" }), categories)).toBe(
            "If tracker rutracker.org → TV Shows"
        );
    });

    it("describes the name pattern", () => {
        expect(describeRule(rule({ namePattern: "S01" }), categories)).toBe(
            'If name looks like "S01" → TV Shows'
        );
    });

    it("names the default episode pattern in words", () => {
        const extensions = [
            "mkv",
            "mp4",
            "avi",
            "mov",
            "m4v",
            "webm",
            "m2ts",
            "ts",
            "mpg",
            "mpeg",
            "wmv",
        ];
        expect(describeRule(rule({ extensions, namePattern: episodePattern }), categories)).toBe(
            "If video ≥ 80% and the name has a season number → TV Shows"
        );
    });

    it("names the Blu-ray pattern in words", () => {
        expect(
            describeRule(rule({ namePattern: bluRayPattern, categoryId: "c-movies" }), categories)
        ).toBe("If Blu-ray structure → Movies");
    });

    it("truncates a long name pattern", () => {
        const pattern = "a".repeat(50);
        expect(describeRule(rule({ namePattern: pattern }), categories)).toBe(
            `If name looks like "${"a".repeat(40)}…" → TV Shows`
        );
    });

    it("names the video extension group", () => {
        const extensions = [
            "mkv",
            "mp4",
            "avi",
            "mov",
            "m4v",
            "webm",
            "m2ts",
            "ts",
            "mpg",
            "mpeg",
            "wmv",
        ];
        expect(describeRule(rule({ extensions, categoryId: "c-movies" }), categories)).toBe(
            "If video ≥ 80% → Movies"
        );
    });

    it("names the group regardless of order, case and leading dots", () => {
        expect(describeRule(rule({ extensions: [".XCZ", "xci", "NSP", "nsz"] }), categories)).toBe(
            "If Switch images ≥ 80% → TV Shows"
        );
    });

    it.each([
        [["epub", "fb2", "mobi", "azw3", "djvu", "pdf"], "books"],
        [["exe", "msi", "msix", "dmg", "pkg", "deb", "rpm", "appimage"], "installers"],
        [["flac", "mp3", "m4a", "aac", "wav", "ogg", "opus", "ape", "alac", "wma"], "music"],
    ])("names the group %j", (extensions, name) => {
        expect(describeRule(rule({ extensions }), categories)).toBe(`If ${name} ≥ 80% → TV Shows`);
    });

    it("lists up to four custom extensions", () => {
        expect(describeRule(rule({ extensions: ["mkv", "mp4", "avi", "mov"] }), categories)).toBe(
            "If files mkv, mp4, avi, mov ≥ 80% → TV Shows"
        );
    });

    it("collapses extensions beyond four into a remainder", () => {
        expect(
            describeRule(rule({ extensions: ["a1", "a2", "a3", "a4", "a5", "a6"] }), categories)
        ).toBe("If files a1, a2, a3, a4 and 2 more ≥ 80% → TV Shows");
    });

    it("does not name a group for a subset of its extensions", () => {
        expect(
            describeRule(
                rule({ extensions: ["nsp", "nsz"], minExtensionSharePercent: 50 }),
                categories
            )
        ).toBe("If files nsp, nsz ≥ 50% → TV Shows");
    });

    it("describes the max matching files limit", () => {
        expect(describeRule(rule({ extensions: ["mkv"], maxMatchingFiles: 1 }), categories)).toBe(
            "If files mkv ≥ 80% and at most 1 such file → TV Shows"
        );
        expect(describeRule(rule({ extensions: ["mkv"], maxMatchingFiles: 3 }), categories)).toBe(
            "If files mkv ≥ 80% and at most 3 such files → TV Shows"
        );
        expect(describeRule(rule({ extensions: ["mkv"], maxMatchingFiles: 21 }), categories)).toBe(
            "If files mkv ≥ 80% and at most 21 such files → TV Shows"
        );
    });

    it("ignores the max matching files limit without extensions", () => {
        expect(describeRule(rule({ labels: ["x"], maxMatchingFiles: 2 }), categories)).toBe(
            "If label x → TV Shows"
        );
    });

    it("combines all conditions in a fixed order", () => {
        const result = describeRule(
            rule({
                labels: ["series"],
                trackerDomain: "example.org",
                extensions: ["nsp", "nsz", "xci", "xcz"],
                namePattern: "S\\d+",
                categoryId: "c-movies",
            }),
            categories
        );
        expect(result).toBe(
            'If label series and tracker example.org and Switch images ≥ 80% and name looks like "S\\d+" → Movies'
        );
    });

    it("says so when the rule has no conditions", () => {
        expect(describeRule(rule({}), categories)).toBe(
            "No conditions, the rule never matches → TV Shows"
        );
    });

    it("says so when the category is missing", () => {
        expect(describeRule(rule({ labels: ["x"], categoryId: "gone" }), categories)).toBe(
            "If label x → category not found"
        );
    });
});
