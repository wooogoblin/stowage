import { describe, expect, it } from "vitest";
import { extractGroupNames } from "../namePatternGroups";

describe("extractGroupNames", () => {
    it("returns named groups in order of appearance", () => {
        expect(
            extractGroupNames(String.raw`^(?<artist>.+?) - (?<album>.+?) \((?<year>[0-9]{4})\)`)
        ).toEqual(["artist", "album", "year"]);
    });

    it("returns nothing for a pattern without named groups", () => {
        expect(extractGroupNames(String.raw`^(.+?) - (?:\d+)$`)).toEqual([]);
    });

    it("returns nothing for an empty pattern", () => {
        expect(extractGroupNames("")).toEqual([]);
    });

    it("lists a repeated group once", () => {
        expect(extractGroupNames("(?<disc>1)|(?<disc>2)")).toEqual(["disc"]);
    });

    it("ignores lookbehind and groups with invalid names", () => {
        expect(extractGroupNames("(?<!x)(?<=y)(?<_bad>a)(?<1bad>b)(?<ok2>c)")).toEqual(["ok2"]);
    });

    it("still finds complete groups in a broken pattern", () => {
        expect(extractGroupNames("(?<artist>.+? (?<album")).toEqual(["artist"]);
    });
});
