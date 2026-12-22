import { describe, expect, it } from "vitest";
import { nextTick, reactive } from "vue";
import { mount } from "@vue/test-utils";
import { Quasar } from "quasar";
import type { Category, CategoryDiagnosticsDto, ValidationError } from "@/api/types";
import CategoryEditor from "../CategoryEditor.vue";
import { withI18n } from "@/test/i18n";

function createCategory(overrides: Partial<Category> = {}): Category {
    return reactive<Category>({
        id: "61a81e40-c541-46ae-b3e2-7e299860aca7",
        name: "Music",
        destination: "Music",
        layout: "Template",
        template: "{name}",
        namePattern: "",
        matchEachFile: false,
        keepSubfolders: false,
        nameMismatchPolicy: "Skip",
        action: "Hardlink",
        collisionPolicy: "Fail",
        includeExtensions: [],
        skipExtras: false,
        minFileSizeMiB: 0,
        cleanup: null,
        ...overrides,
    });
}

function mountEditor(
    category: Category,
    errors: ValidationError[] = [],
    diagnostics?: CategoryDiagnosticsDto
) {
    return mount(CategoryEditor, {
        props: { modelValue: category, errors, diagnostics, "onUpdate:modelValue": () => {} },
        global: { plugins: [Quasar, withI18n()] },
    });
}

function button(wrapper: ReturnType<typeof mountEditor>, label: string) {
    const found = wrapper.findAll("button").find(item => item.text() === label);
    if (!found) {
        throw new Error(`Button "${label}" not found`);
    }
    return found;
}

function chipTexts(wrapper: ReturnType<typeof mountEditor>): string[] {
    return wrapper.findAll(".q-chip").map(item => item.text());
}

describe("CategoryEditor template block", () => {
    it("fills all five template fields from the music preset", async () => {
        const category = createCategory();
        const wrapper = mountEditor(category);

        await button(wrapper, "Music").trigger("click");

        expect({
            template: category.template,
            namePattern: category.namePattern,
            matchEachFile: category.matchEachFile,
            keepSubfolders: category.keepSubfolders,
            nameMismatchPolicy: category.nameMismatchPolicy,
        }).toEqual({
            template: "{artist}/{year} - {album}",
            namePattern: String.raw`^(?<artist>.+?) - (?<album>.+?) \((?<year>[0-9]{4})\)`,
            matchEachFile: false,
            keepSubfolders: true,
            nameMismatchPolicy: "PreserveStructure",
        });
    });

    it("resets fields that the series preset leaves empty", async () => {
        const category = createCategory({
            namePattern: "(?<artist>.+)",
            keepSubfolders: true,
            matchEachFile: true,
            nameMismatchPolicy: "Skip",
        });
        const wrapper = mountEditor(category);

        await button(wrapper, "TV show").trigger("click");

        expect(category.template).toBe("{title}/Season {season:00}");
        expect(category.namePattern).toBe("");
        expect(category.matchEachFile).toBe(false);
        expect(category.keepSubfolders).toBe(false);
        expect(category.nameMismatchPolicy).toBe("PreserveStructure");
    });

    it("offers the four presets", () => {
        const wrapper = mountEditor(createCategory());

        const labels = wrapper
            .findAll("button")
            .map(item => item.text())
            .filter(text => ["TV show", "Movie", "Music", "Book"].includes(text));

        expect(labels).toEqual(["TV show", "Movie", "Music", "Book"]);
    });

    it("shows built-in token chips only when the name pattern has no groups", () => {
        const wrapper = mountEditor(createCategory());

        expect(chipTexts(wrapper)).toEqual(["{name}", "{title}", "{season}"]);
    });

    it("adds a chip for every group of the name pattern", async () => {
        const category = createCategory();
        const wrapper = mountEditor(category);

        await button(wrapper, "Music").trigger("click");

        expect(chipTexts(wrapper)).toEqual([
            "{name}",
            "{title}",
            "{season}",
            "{artist}",
            "{album}",
            "{year}",
        ]);
    });

    it("shows a group that overrides a built-in token only once, as a group chip", async () => {
        const category = createCategory();
        const wrapper = mountEditor(category);

        await button(wrapper, "Movie").trigger("click");

        expect(chipTexts(wrapper)).toEqual(["{name}", "{season}", "{title}", "{year}"]);
    });

    it("keeps built-in chips when the name pattern is broken", () => {
        const wrapper = mountEditor(createCategory({ namePattern: "(?<artist>" }));

        expect(chipTexts(wrapper)).toEqual(["{name}", "{title}", "{season}", "{artist}"]);
    });

    it("inserts a group token into the template on click", async () => {
        const category = createCategory({ namePattern: "(?<artist>.+)", template: "" });
        const wrapper = mountEditor(category);

        await wrapper.get('[aria-label="Insert {artist}"]').trigger("click");

        expect(category.template).toBe("{artist}");
    });

    it("shows name pattern errors next to the name pattern field", () => {
        const wrapper = mountEditor(createCategory(), [
            {
                field: "namePattern",
                code: "patternNotCompiled",
                args: { error: "Not enough )'s." },
                message: "Regular expression does not compile: Not enough )'s.",
            },
        ]);

        expect(wrapper.text()).toContain("Regular expression does not compile: Not enough )'s.");
    });

    it("hides the template block for other layouts", () => {
        const wrapper = mountEditor(createCategory({ layout: "Flatten" }));

        expect(wrapper.find(".template-block").exists()).toBe(false);
    });
});

function diagnosticsOf(overrides: Partial<CategoryDiagnosticsDto> = {}): CategoryDiagnosticsDto {
    return {
        categoryId: "61a81e40-c541-46ae-b3e2-7e299860aca7",
        destination: "VIDEO/Series",
        exists: true,
        writable: true,
        hardlinkSupported: true,
        message: null,
        ...overrides,
    };
}

describe("CategoryEditor folder status", () => {
    it("drops the green status when the path changes", async () => {
        const category = createCategory({ destination: "VIDEO/Series" });
        const wrapper = mountEditor(category, [], diagnosticsOf());
        expect(wrapper.get(".text-positive").text()).toBe(
            "The folder exists, is writable and hardlinks work"
        );

        category.destination = "VIDEO/Seires";
        await nextTick();

        expect(wrapper.find(".text-positive").exists()).toBe(false);
        expect(wrapper.get(".text-grey-7").text()).toBe("The folder has not been checked yet");
    });

    it("shows a missing folder as a problem", () => {
        const wrapper = mountEditor(
            createCategory({ destination: "VIDEO/Seires" }),
            [],
            diagnosticsOf({
                destination: "VIDEO/Seires",
                exists: false,
                writable: false,
                hardlinkSupported: false,
                message: {
                    code: "destinationDirNotFound",
                    args: { path: "VIDEO/Seires" },
                    message: "Destination folder not found: VIDEO/Seires",
                },
            })
        );

        expect(wrapper.get(".text-negative").text()).toBe(
            "Destination folder not found: VIDEO/Seires"
        );
    });

    it("shows an empty download folder in grey", () => {
        const wrapper = mountEditor(
            createCategory({ destination: "VIDEO/Series" }),
            [],
            diagnosticsOf({
                hardlinkSupported: false,
                message: {
                    code: "noFilesForHardlinkCheck",
                    args: {},
                    message: "The download folder has no files, so hardlinks cannot be checked.",
                },
            })
        );

        expect(wrapper.get(".text-grey-7").text()).toBe(
            "The download folder has no files, so hardlinks cannot be checked."
        );
        expect(wrapper.find(".text-negative").exists()).toBe(false);
    });

    it("does not mention hardlinks for a working Copy folder", () => {
        const wrapper = mountEditor(
            createCategory({ destination: "VIDEO/Series", action: "Copy" }),
            [],
            diagnosticsOf({ hardlinkSupported: false })
        );

        expect(wrapper.get(".text-positive").text()).toBe("The folder exists and is writable");
    });
});
