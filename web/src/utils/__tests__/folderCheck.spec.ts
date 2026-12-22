import { describe, expect, it } from "vitest";
import type { Category, CategoryDiagnosticsDto, FileAction } from "@/api/types";
import { folderState } from "../folderCheck";

function category(action: FileAction = "Hardlink", destination = "VIDEO/Series"): Category {
    return { id: "2cb9e854-07db-4a67-9a51-590cc4cbef8b", destination, action } as Category;
}

function info(overrides: Partial<CategoryDiagnosticsDto> = {}): CategoryDiagnosticsDto {
    return {
        categoryId: "2cb9e854-07db-4a67-9a51-590cc4cbef8b",
        destination: "VIDEO/Series",
        exists: true,
        writable: true,
        hardlinkSupported: true,
        message: null,
        ...overrides,
    };
}

const noFiles = {
    code: "noFilesForHardlinkCheck",
    args: {},
    message: "The download folder has no files, so hardlinks cannot be checked.",
};

describe("folderState", () => {
    it("is notSet without a destination", () => {
        expect(folderState(category("Hardlink", ""), info())).toBe("notSet");
    });

    it("is notChecked without diagnostics", () => {
        expect(folderState(category(), undefined)).toBe("notChecked");
    });

    it("is notChecked when the diagnostics belong to another path", () => {
        expect(folderState(category("Hardlink", "VIDEO/Seires"), info())).toBe("notChecked");
    });

    it("is a problem when the folder does not exist", () => {
        expect(folderState(category(), info({ exists: false }))).toBe("problem");
    });

    it("is a problem when the folder is not writable", () => {
        expect(folderState(category(), info({ writable: false }))).toBe("problem");
    });

    it("is hardlinkUnknown when there is no file to check with", () => {
        const empty = info({ hardlinkSupported: false, message: noFiles });

        expect(folderState(category(), empty)).toBe("hardlinkUnknown");
    });

    it.each<FileAction>(["Hardlink", "Move"])("is a problem for %s without hardlinks", action => {
        expect(folderState(category(action), info({ hardlinkSupported: false }))).toBe("problem");
    });

    it("is ok when everything works", () => {
        expect(folderState(category(), info())).toBe("ok");
    });

    it("is ok for Copy without hardlinks", () => {
        expect(folderState(category("Copy"), info({ hardlinkSupported: false }))).toBe("ok");
    });

    it("is a problem for Copy without a folder", () => {
        const missing = info({ exists: false, writable: false, hardlinkSupported: false });

        expect(folderState(category("Copy"), missing)).toBe("problem");
    });

    it("is ok for Copy when there is no file to check hardlinks with", () => {
        const empty = info({ hardlinkSupported: false, message: noFiles });

        expect(folderState(category("Copy"), empty)).toBe("ok");
    });
});
