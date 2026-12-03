import { describe, expect, it } from "vitest";
import { mount } from "@vue/test-utils";
import { Quasar } from "quasar";
import { placementStatuses } from "@/api/types";
import ru from "@/i18n/ru";
import { withI18n } from "@/test/i18n";
import { statusColors } from "@/texts/colors";
import StatusBadge from "../StatusBadge.vue";

describe("StatusBadge", () => {
    it.each(placementStatuses)("renders the text and color for %s", status => {
        const wrapper = mount(StatusBadge, {
            props: { status },
            global: { plugins: [Quasar, withI18n()] },
        });
        expect(wrapper.text()).toBe(ru.status[status]);
        expect(wrapper.classes()).toContain(`bg-${statusColors[status]}`);
    });

    it("renders a failed placement in the negative color", () => {
        const wrapper = mount(StatusBadge, {
            props: { status: "Failed" },
            global: { plugins: [Quasar, withI18n()] },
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
                global: { plugins: [Quasar, withI18n()] },
            });
            expect(wrapper.classes()).toContain("text-black");
        }
    );
});
