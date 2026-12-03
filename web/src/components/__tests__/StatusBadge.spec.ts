import { describe, expect, it } from "vitest";
import { mount } from "@vue/test-utils";
import { Quasar } from "quasar";
import { placementStatuses } from "@/api/types";
import { statusColors, statusTexts } from "@/texts/statusTexts";
import StatusBadge from "../StatusBadge.vue";

describe("StatusBadge", () => {
    it.each(placementStatuses)("renders the text and color for %s", status => {
        const wrapper = mount(StatusBadge, {
            props: { status },
            global: { plugins: [Quasar] },
        });
        expect(wrapper.text()).toBe(statusTexts[status]);
        expect(wrapper.classes()).toContain(`bg-${statusColors[status]}`);
    });

    it("renders a failed placement in the negative color", () => {
        const wrapper = mount(StatusBadge, {
            props: { status: "Failed" },
            global: { plugins: [Quasar] },
        });
        expect(wrapper.text()).toBe("Ошибка");
        expect(wrapper.classes()).toContain("bg-negative");
        expect(wrapper.classes()).toContain("text-white");
    });

    it.each(["Done", "Planned", "Unclassified"] as const)(
        "renders %s with black text on its light background",
        status => {
            const wrapper = mount(StatusBadge, {
                props: { status },
                global: { plugins: [Quasar] },
            });
            expect(wrapper.classes()).toContain("text-black");
        }
    );
});
