import { beforeEach, describe, expect, it } from "vitest";
import type { Category, ClassificationRule } from "@/api/types";
import { bluRayPattern, episodePattern } from "@/texts/knownPatterns";
import { describeRule } from "../describeRule";
import { withI18n } from "@/test/i18n";

beforeEach(() => {
    withI18n();
});

const categories = [
    { id: "c-series", name: "Сериалы" },
    { id: "c-movies", name: "Фильмы" },
] as Category[];

function rule(part: Partial<ClassificationRule>): ClassificationRule {
    return {
        id: "r1",
        name: "Правило",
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
            "Если метка series → Сериалы"
        );
    });

    it("joins several labels with or", () => {
        expect(describeRule(rule({ labels: ["series", "tv"] }), categories)).toBe(
            "Если метка series или tv → Сериалы"
        );
    });

    it("describes the tracker domain", () => {
        expect(describeRule(rule({ trackerDomain: "rutracker.org" }), categories)).toBe(
            "Если трекер rutracker.org → Сериалы"
        );
    });

    it("describes the name pattern", () => {
        expect(describeRule(rule({ namePattern: "S01" }), categories)).toBe(
            "Если имя похоже на «S01» → Сериалы"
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
            "Если видео ≥ 80% и в имени есть номер сезона → Сериалы"
        );
    });

    it("names the Blu-ray pattern in words", () => {
        expect(
            describeRule(rule({ namePattern: bluRayPattern, categoryId: "c-movies" }), categories)
        ).toBe("Если структура Blu-ray → Фильмы");
    });

    it("truncates a long name pattern", () => {
        const pattern = "a".repeat(50);
        expect(describeRule(rule({ namePattern: pattern }), categories)).toBe(
            `Если имя похоже на «${"a".repeat(40)}…» → Сериалы`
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
            "Если видео ≥ 80% → Фильмы"
        );
    });

    it("names the group regardless of order, case and leading dots", () => {
        expect(describeRule(rule({ extensions: [".XCZ", "xci", "NSP", "nsz"] }), categories)).toBe(
            "Если образы Switch ≥ 80% → Сериалы"
        );
    });

    it.each([
        [["epub", "fb2", "mobi", "azw3", "djvu", "pdf"], "книги"],
        [["exe", "msi", "msix", "dmg", "pkg", "deb", "rpm", "appimage"], "установщики"],
        [["flac", "mp3", "m4a", "aac", "wav", "ogg", "opus", "ape", "alac", "wma"], "музыка"],
    ])("names the group %j", (extensions, name) => {
        expect(describeRule(rule({ extensions }), categories)).toBe(`Если ${name} ≥ 80% → Сериалы`);
    });

    it("lists up to four custom extensions", () => {
        expect(describeRule(rule({ extensions: ["mkv", "mp4", "avi", "mov"] }), categories)).toBe(
            "Если файлы mkv, mp4, avi, mov ≥ 80% → Сериалы"
        );
    });

    it("collapses extensions beyond four into a remainder", () => {
        expect(
            describeRule(rule({ extensions: ["a1", "a2", "a3", "a4", "a5", "a6"] }), categories)
        ).toBe("Если файлы a1, a2, a3, a4 и ещё 2 ≥ 80% → Сериалы");
    });

    it("does not name a group for a subset of its extensions", () => {
        expect(
            describeRule(
                rule({ extensions: ["nsp", "nsz"], minExtensionSharePercent: 50 }),
                categories
            )
        ).toBe("Если файлы nsp, nsz ≥ 50% → Сериалы");
    });

    it("describes the max matching files limit", () => {
        expect(describeRule(rule({ extensions: ["mkv"], maxMatchingFiles: 1 }), categories)).toBe(
            "Если файлы mkv ≥ 80% и не больше 1 такого файла → Сериалы"
        );
        expect(describeRule(rule({ extensions: ["mkv"], maxMatchingFiles: 3 }), categories)).toBe(
            "Если файлы mkv ≥ 80% и не больше 3 таких файлов → Сериалы"
        );
        expect(describeRule(rule({ extensions: ["mkv"], maxMatchingFiles: 21 }), categories)).toBe(
            "Если файлы mkv ≥ 80% и не больше 21 такого файла → Сериалы"
        );
    });

    it("ignores the max matching files limit without extensions", () => {
        expect(describeRule(rule({ labels: ["x"], maxMatchingFiles: 2 }), categories)).toBe(
            "Если метка x → Сериалы"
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
            "Если метка series и трекер example.org и образы Switch ≥ 80% и имя похоже на «S\\d+» → Фильмы"
        );
    });

    it("says so when the rule has no conditions", () => {
        expect(describeRule(rule({}), categories)).toBe(
            "Условий нет, правило не сработает → Сериалы"
        );
    });

    it("says so when the category is missing", () => {
        expect(describeRule(rule({ labels: ["x"], categoryId: "gone" }), categories)).toBe(
            "Если метка x → категория не найдена"
        );
    });
});
