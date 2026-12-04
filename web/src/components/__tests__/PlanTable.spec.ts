import { describe, expect, it } from "vitest";
import { mount } from "@vue/test-utils";
import { Quasar } from "quasar";
import type { LocalizedTextDto } from "@/api/types";
import { withI18n } from "@/test/i18n";
import PlanTable from "../PlanTable.vue";

const warning: LocalizedTextDto = {
    code: "nameMismatch",
    args: { category: "Music", count: "3" },
    message:
        'Names did not match the pattern of category "Music": 3 file(s) placed as in the torrent.',
};

function mountTable(props: { warning?: LocalizedTextDto | null }) {
    return mount(PlanTable, {
        props: {
            files: [
                {
                    source: "Downloads/Metallica - Ride the Lightning (1984) [FLAC]/01.flac",
                    destination: "Music/Metallica/1984 - Ride the Lightning/01.flac",
                    action: "Hardlink",
                    length: 31457280,
                },
            ],
            skipped: [],
            ...props,
        },
        global: { plugins: [Quasar, withI18n()] },
    });
}

describe("PlanTable", () => {
    it("shows the plan warning above the table", () => {
        const wrapper = mountTable({ warning });

        const banner = wrapper.get(".plan-warning");
        expect(banner.text()).toBe(
            'Names did not match the pattern of category "Music": 3 files placed as in the torrent.'
        );
        expect(banner.classes()).toContain("bg-warning");
        expect(wrapper.find(".q-table").exists()).toBe(true);
    });

    it("shows no warning banner without a warning", () => {
        expect(mountTable({ warning: null }).find(".plan-warning").exists()).toBe(false);
        expect(mountTable({}).find(".plan-warning").exists()).toBe(false);
    });
});
