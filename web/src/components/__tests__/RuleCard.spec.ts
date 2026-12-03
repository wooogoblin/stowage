import { describe, expect, it } from "vitest";
import { mount } from "@vue/test-utils";
import { Quasar } from "quasar";
import type { ClassificationRule } from "@/api/types";
import RuleCard from "../RuleCard.vue";
import { withI18n } from "@/test/i18n";

function rule(enabled: boolean): ClassificationRule {
    return {
        id: "5f0c7a52-3b1e-4d38-9a51-6f2f1d7c0a11",
        name: "Метка series",
        enabled,
        categoryId: "",
        labels: ["series"],
        trackerDomain: "",
        namePattern: "",
        extensions: [],
        minExtensionSharePercent: 80,
        maxMatchingFiles: null,
    };
}

function mountCard(enabled: boolean, isFirst = true, isLast = true) {
    return mount(RuleCard, {
        props: { rule: rule(enabled), categories: [], isFirst, isLast },
        global: { plugins: [Quasar, withI18n()] },
    });
}

describe("RuleCard", () => {
    it("fades a disabled rule without Quasar's click-blocking dimmed overlay", () => {
        const wrapper = mountCard(false);
        expect(wrapper.classes()).toContain("rule-card--off");
        expect(wrapper.classes()).not.toContain("dimmed");
    });

    it.each([
        [true, "Включено"],
        [false, "Выключено"],
    ])("labels the toggle of an enabled=%s rule as «%s»", (enabled, label) => {
        expect(mountCard(enabled).get("[role=switch]").text()).toBe(label);
    });

    it.each([
        [false, true],
        [true, false],
    ])("emits %s when the toggle of an enabled=%s rule is clicked", async (enabled, expected) => {
        const wrapper = mountCard(enabled);
        await wrapper.get("[role=switch]").trigger("click");
        expect(wrapper.emitted("toggle")).toEqual([[expected]]);
    });

    it("moves a middle rule up and down", async () => {
        const wrapper = mountCard(true, false, false);
        await wrapper.get('[aria-label="Поднять правило"]').trigger("click");
        await wrapper.get('[aria-label="Опустить правило"]').trigger("click");
        expect(wrapper.emitted("move")).toEqual([[-1], [1]]);
    });

    it("disables moving the only rule", () => {
        const wrapper = mountCard(true);
        expect(wrapper.get('[aria-label="Поднять правило"]').attributes("disabled")).toBeDefined();
        expect(wrapper.get('[aria-label="Опустить правило"]').attributes("disabled")).toBeDefined();
    });
});
