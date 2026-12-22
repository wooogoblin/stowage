import { beforeEach, describe, expect, it } from "vitest";
import { defineComponent } from "vue";
import { mount } from "@vue/test-utils";
import { createPinia, setActivePinia } from "pinia";
import type { CategoryDiagnosticsDto, ProcessingMode, StowageSettings } from "@/api/types";
import { useDiagnosticsStore } from "@/stores/diagnostics";
import { useSettingsStore } from "@/stores/settings";
import { useStatusStore } from "@/stores/status";
import { useSetupChecklist } from "../useSetupChecklist";
import { withI18n } from "@/test/i18n";

const categoryId = "2cb9e854-07db-4a67-9a51-590cc4cbef8b";

function fill(
    mode: ProcessingMode,
    url = "http://192.168.1.10:9091/transmission/rpc",
    destination = "VIDEO/Series"
): void {
    useSettingsStore().saved = {
        mode,
        transmission: { url },
        categories: [{ id: categoryId, destination, action: "Hardlink" }],
    } as StowageSettings;
    useStatusStore().status = {
        mode,
        transmission: {
            connected: false,
            version: null,
            error: {
                code: "transmissionUnavailable",
                args: { error: "Connection refused" },
                message: "Transmission is unavailable: Connection refused",
            },
        },
        lastScanAt: null,
        nextScanAt: null,
        counts: {} as never,
    };
}

function diagnose(overrides: Partial<CategoryDiagnosticsDto>): void {
    useDiagnosticsStore().diagnostics = {
        transmission: { ok: false, text: { code: "text", args: {}, message: "" } },
        source: { path: "VIDEO/Downloads", exists: true },
        categories: [
            {
                categoryId,
                destination: "VIDEO/Series",
                exists: true,
                writable: true,
                hardlinkSupported: true,
                message: null,
                ...overrides,
            },
        ],
    };
}

function checklist(): ReturnType<typeof useSetupChecklist> {
    let result!: ReturnType<typeof useSetupChecklist>;
    mount(
        defineComponent({
            setup() {
                result = useSetupChecklist();
                return () => null;
            },
        }),
        { global: { plugins: [withI18n()] } }
    );
    return result;
}

function categoriesDone(): boolean {
    return checklist().items.value.find(item => item.key === "categories")!.done;
}

describe("useSetupChecklist", () => {
    beforeEach(() => {
        setActivePinia(createPinia());
    });

    it("hides the card in Automatic mode while Transmission is unavailable", () => {
        fill("Automatic");

        expect(checklist().visible.value).toBe(false);
    });

    it("shows the card in dry run", () => {
        fill("DryRun");

        expect(checklist().visible.value).toBe(true);
    });

    it("shows the card without a Transmission URL", () => {
        fill("Automatic", "");

        expect(checklist().visible.value).toBe(true);
    });

    it("shows the card when no category has a folder", () => {
        fill("Automatic", undefined, "");

        expect(checklist().visible.value).toBe(true);
    });

    it("hides the card until the settings are loaded", () => {
        fill("DryRun");
        useSettingsStore().saved = null;

        expect(checklist().visible.value).toBe(false);
    });

    it("completes the categories step when hardlinks cannot be checked", () => {
        fill("DryRun");
        diagnose({
            hardlinkSupported: false,
            message: { code: "noFilesForHardlinkCheck", args: {}, message: "" },
        });

        expect(categoriesDone()).toBe(true);
    });

    it("leaves the categories step open when a folder has a problem", () => {
        fill("DryRun");
        diagnose({ exists: false, writable: false, hardlinkSupported: false });

        expect(categoriesDone()).toBe(false);
    });
});
