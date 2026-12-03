import { beforeEach, describe, expect, it, vi } from "vitest";
import { createPinia, setActivePinia } from "pinia";
import { ApiError } from "@/api/client";
import type { StowageSettings } from "@/api/types";
import { settingsApi } from "@/api/settings";
import { useSettingsStore } from "../settings";
import { withI18n } from "@/test/i18n";

beforeEach(() => {
    withI18n();
});

vi.mock("@/api/settings", () => ({
    settingsApi: {
        get: vi.fn(),
        put: vi.fn(),
        import: vi.fn(),
        testTransmission: vi.fn(),
        exportUrl: "/api/settings/export",
    },
}));

function settings(revision: number): StowageSettings {
    return {
        revision,
        transmission: { url: "http://192.168.1.10:9091/transmission/rpc", user: "", password: "" },
        mode: "DryRun",
        pathMapping: { transmissionDownloadDir: "/downloads", librarySourceDir: "VIDEO/Downloads" },
        pollIntervalSeconds: 60,
        defaultCleanup: { kind: "Never", seedDays: null, ratio: null },
        retentionDays: 90,
        categories: [],
        rules: [],
    };
}

const api = vi.mocked(settingsApi);

describe("settings store", () => {
    beforeEach(() => {
        setActivePinia(createPinia());
        vi.resetAllMocks();
    });

    it("loads settings into saved and an independent draft", async () => {
        api.get.mockResolvedValue(settings(3));
        const store = useSettingsStore();
        await store.load();
        expect(store.saved).toEqual(settings(3));
        expect(store.draft).toEqual(settings(3));
        expect(store.draft).not.toBe(store.saved);
        expect(store.isDirty).toBe(false);
    });

    it("becomes dirty when the draft changes", async () => {
        api.get.mockResolvedValue(settings(1));
        const store = useSettingsStore();
        await store.load();
        store.draft!.pollIntervalSeconds = 120;
        expect(store.isDirty).toBe(true);
        expect(store.saved!.pollIntervalSeconds).toBe(60);
    });

    it("resets the draft to the saved settings", async () => {
        api.get.mockResolvedValue(settings(1));
        const store = useSettingsStore();
        await store.load();
        store.draft!.mode = "Automatic";
        store.reset();
        expect(store.draft).toEqual(settings(1));
        expect(store.isDirty).toBe(false);
    });

    it("sends the draft on save and takes the new revision from the response", async () => {
        api.get.mockResolvedValue(settings(1));
        const store = useSettingsStore();
        await store.load();
        store.draft!.mode = "Approval";
        api.put.mockResolvedValue({ ...settings(2), mode: "Approval" });
        expect(await store.save()).toBe(true);
        expect(api.put).toHaveBeenCalledWith({ ...settings(1), mode: "Approval" });
        expect(store.saved!.revision).toBe(2);
        expect(store.draft!.revision).toBe(2);
        expect(store.isDirty).toBe(false);
    });

    it("keeps the draft and exposes field errors on 400", async () => {
        api.get.mockResolvedValue(settings(1));
        const store = useSettingsStore();
        await store.load();
        store.draft!.retentionDays = 0;
        const errors = [
            {
                field: "retentionDays",
                code: "retentionRange",
                args: {},
                message: "Retention must be between 1 and 3650 days.",
            },
        ];
        api.put.mockRejectedValue(new ApiError(400, "badRequest", errors[0], errors));
        expect(await store.save()).toBe(false);
        expect(store.errors).toEqual(errors);
        expect(store.draft!.retentionDays).toBe(0);
        expect(store.isDirty).toBe(true);
    });

    it("raises the conflict flag on 409 and clears it on reload", async () => {
        api.get.mockResolvedValue(settings(1));
        const store = useSettingsStore();
        await store.load();
        store.draft!.mode = "Automatic";
        api.put.mockRejectedValue(new ApiError(409, "conflict", null, [], true));
        expect(await store.save()).toBe(false);
        expect(store.conflict).toBe(true);
        expect(store.draft!.mode).toBe("Automatic");

        api.get.mockResolvedValue(settings(5));
        await store.load();
        expect(store.conflict).toBe(false);
        expect(store.saved!.revision).toBe(5);
        expect(store.draft!.mode).toBe("DryRun");
    });

    it("rethrows unexpected errors", async () => {
        api.get.mockResolvedValue(settings(1));
        const store = useSettingsStore();
        await store.load();
        api.put.mockRejectedValue(new ApiError(500, "server"));
        await expect(store.save()).rejects.toMatchObject({ status: 500 });
        expect(store.saving).toBe(false);
    });
});
