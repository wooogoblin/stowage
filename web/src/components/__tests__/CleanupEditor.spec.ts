import { describe, expect, it } from "vitest";
import { mount } from "@vue/test-utils";
import { Quasar } from "quasar";
import type { CleanupKind, CleanupPolicy } from "@/api/types";
import CleanupEditor from "../CleanupEditor.vue";
import { withI18n } from "@/test/i18n";

function mountEditor(modelValue: CleanupPolicy | null, inheritable = true) {
    return mount(CleanupEditor, {
        props: { modelValue, inheritable, "onUpdate:modelValue": () => {} },
        global: { plugins: [Quasar, withI18n()] },
    });
}

function radio(wrapper: ReturnType<typeof mountEditor>, label: string) {
    const found = wrapper.findAll("[role=radio]").find(item => item.text() === label);
    if (!found) {
        throw new Error(`Option "${label}" not found`);
    }
    return found;
}

describe("CleanupEditor", () => {
    it("starts a threshold policy with 14 days and ratio 1", async () => {
        const wrapper = mountEditor(null);
        await radio(wrapper, "After a threshold").trigger("click");
        expect(wrapper.emitted("update:modelValue")).toEqual([
            [{ kind: "AfterThreshold", seedDays: 14, ratio: 1 }],
        ]);
    });

    it("inherits the default policy as null", async () => {
        const wrapper = mountEditor({ kind: "Never", seedDays: null, ratio: null });
        await radio(wrapper, "As in general settings").trigger("click");
        expect(wrapper.emitted("update:modelValue")).toEqual([[null]]);
    });

    it("offers no inherit option for the default policy", () => {
        const wrapper = mountEditor({ kind: "Never", seedDays: null, ratio: null }, false);
        expect(wrapper.findAll("[role=radio]").map(item => item.text())).not.toContain(
            "As in general settings"
        );
    });

    const hint =
        "Works only when every file of the torrent was placed. A skipped sample or .nfo keeps the torrent in Transmission.";

    it.each<CleanupKind>(["AfterThreshold", "Immediately"])(
        "tells that %s needs every file placed",
        kind => {
            const wrapper = mountEditor({ kind, seedDays: 14, ratio: 1 });

            expect(wrapper.text()).toContain(hint);
        }
    );

    it.each<CleanupPolicy | null>([{ kind: "Never", seedDays: null, ratio: null }, null])(
        "has no hint for %o",
        policy => {
            const wrapper = mountEditor(policy);

            expect(wrapper.text()).not.toContain(hint);
        }
    );

    it("clears the ratio threshold to null", async () => {
        const wrapper = mountEditor({ kind: "AfterThreshold", seedDays: 14, ratio: 1.5 });
        await wrapper.get('input[aria-label="Ratio"]').setValue("");
        expect(wrapper.emitted("update:modelValue")).toEqual([
            [{ kind: "AfterThreshold", seedDays: 14, ratio: null }],
        ]);
    });
});
