import { describe, expect, it } from "vitest";
import { fileForms, plural, torrentForms } from "../plural";

describe("plural", () => {
    it.each([
        [0, "0 файлов"],
        [1, "1 файл"],
        [2, "2 файла"],
        [4, "4 файла"],
        [5, "5 файлов"],
        [11, "11 файлов"],
        [12, "12 файлов"],
        [14, "14 файлов"],
        [21, "21 файл"],
        [22, "22 файла"],
        [111, "111 файлов"],
        [101, "101 файл"],
    ])("declines %i files", (count, expected) => {
        expect(plural(count, fileForms)).toBe(expected);
    });

    it.each([
        [1, "1 раздачу"],
        [3, "3 раздачи"],
        [7, "7 раздач"],
    ])("declines %i torrents in the accusative", (count, expected) => {
        expect(plural(count, torrentForms)).toBe(expected);
    });
});
