import { describe, expect, it } from "vitest";
import { mount } from "@vue/test-utils";
import { Quasar } from "quasar";
import type { Category, ClassificationRule } from "@/api/types";
import RuleEditorDialog from "../RuleEditorDialog.vue";
import { withI18n } from "@/test/i18n";

const series: Category = {
    id: "0b1e0b8f-6a52-4d4f-9d7e-2c1b1d7a5c01",
    name: "TV Shows",
    destination: "VIDEO/Series",
    layout: "Template",
    template: "{title}/Season {season:00}",
    namePattern: "",
    matchEachFile: false,
    keepSubfolders: false,
    nameMismatchPolicy: "Skip",
    action: "Hardlink",
    collisionPolicy: "Fail",
    includeExtensions: [],
    skipExtras: true,
    minFileSizeMiB: 0,
    cleanup: null,
};

function rule(overrides: Partial<ClassificationRule> = {}): ClassificationRule {
    return {
        id: "7d3f5a1c-2b4e-4f6a-8c9d-0e1f2a3b4c5d",
        name: "",
        enabled: true,
        categoryId: series.id,
        labels: [],
        trackerDomain: "",
        namePattern: "",
        extensions: [],
        minExtensionSharePercent: 80,
        maxMatchingFiles: null,
        ...overrides,
    };
}

function mountDialog(initial: ClassificationRule) {
    return mount(RuleEditorDialog, {
        props: {
            modelValue: true,
            rule: initial,
            isNew: true,
            categories: [series],
            errors: [],
        },
        global: {
            plugins: [Quasar, withI18n()],
            stubs: { QDialog: { template: "<div><slot /></div>" } },
        },
    });
}

function button(wrapper: ReturnType<typeof mountDialog>, label: string) {
    const found = wrapper.findAll("button").find(item => item.text() === label);
    if (!found) {
        throw new Error(`Button "${label}" not found`);
    }
    return found;
}

describe("RuleEditorDialog", () => {
    it("shows the extension share and max files fields", () => {
        const wrapper = mountDialog(rule());
        expect(wrapper.find('input[aria-label="Size share, %"]').exists()).toBe(true);
        expect(wrapper.find('input[aria-label="At most files"]').exists()).toBe(true);
    });

    it("refuses to apply a rule without a name", async () => {
        const wrapper = mountDialog(rule());
        await button(wrapper, "Apply").trigger("click");
        expect(wrapper.text()).toContain("Enter a rule name");
        expect(wrapper.emitted("apply")).toBeUndefined();
    });

    it("refuses to apply a rule without a category", async () => {
        const wrapper = mountDialog(rule({ name: "Anime", categoryId: "" }));
        await button(wrapper, "Apply").trigger("click");
        expect(wrapper.text()).toContain("Choose the category this rule places torrents into");
        expect(wrapper.emitted("apply")).toBeUndefined();
    });

    it("applies the entered conditions and closes", async () => {
        const wrapper = mountDialog(rule());
        await wrapper.find('input[aria-label="Name"]').setValue("Anime");
        const labels = wrapper.find('input[aria-label="Transmission labels"]');
        await labels.setValue(" anime ");
        await labels.trigger("keydown", { key: "Enter" });
        const extensions = wrapper.find('input[aria-label="File extensions"]');
        await extensions.setValue("mkv");
        await extensions.trigger("keydown", { key: "Enter" });
        await wrapper.find('input[aria-label="At most files"]').setValue("3");
        await button(wrapper, "Apply").trigger("click");
        expect(wrapper.emitted("apply")).toEqual([
            [
                rule({
                    name: "Anime",
                    labels: ["anime"],
                    extensions: ["mkv"],
                    maxMatchingFiles: 3,
                }),
            ],
        ]);
        expect(wrapper.emitted("update:modelValue")).toEqual([[false]]);
    });

    it("treats a cleared max files field as no limit", async () => {
        const wrapper = mountDialog(
            rule({ name: "Movie", extensions: ["mkv"], maxMatchingFiles: 1 })
        );
        await wrapper.find('input[aria-label="At most files"]').setValue("");
        await button(wrapper, "Apply").trigger("click");
        expect(wrapper.emitted("apply")).toEqual([
            [rule({ name: "Movie", extensions: ["mkv"], maxMatchingFiles: null })],
        ]);
    });

    it("closes on cancel without applying", async () => {
        const wrapper = mountDialog(rule({ name: "Anime" }));
        await button(wrapper, "Cancel").trigger("click");
        expect(wrapper.emitted("apply")).toBeUndefined();
        expect(wrapper.emitted("update:modelValue")).toEqual([[false]]);
    });
});
