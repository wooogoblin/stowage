import { beforeEach, describe, expect, it, vi } from "vitest";
import { flushPromises, mount } from "@vue/test-utils";
import { createPinia, setActivePinia } from "pinia";
import { Quasar } from "quasar";
import { ApiError } from "@/api/client";
import { settingsApi } from "@/api/settings";
import type { StowageSettings } from "@/api/types";
import { useSettingsStore } from "@/stores/settings";
import TransmissionSettingsCard from "../TransmissionSettingsCard.vue";
import { withI18n } from "@/test/i18n";

vi.mock("@/api/settings", () => ({
    settingsApi: {
        get: vi.fn(),
        put: vi.fn(),
        import: vi.fn(),
        testTransmission: vi.fn(),
        exportUrl: "/api/settings/export",
    },
}));

const api = vi.mocked(settingsApi);

function settings(password: string | null): StowageSettings {
    return {
        revision: 4,
        transmission: { url: "http://192.168.1.47:9091/transmission/rpc", user: "media", password },
        mode: "DryRun",
        pathMapping: { transmissionDownloadDir: "/downloads", librarySourceDir: "VIDEO/Downloads" },
        pollIntervalSeconds: 60,
        defaultCleanup: { kind: "Never", seedDays: null, ratio: null },
        retentionDays: 90,
        categories: [],
        rules: [],
    };
}

function mountCard(password: string | null) {
    const store = useSettingsStore();
    store.saved = settings(password);
    store.draft = settings(password);
    const wrapper = mount(TransmissionSettingsCard, { global: { plugins: [Quasar, withI18n()] } });
    return { store, wrapper };
}

function button(wrapper: ReturnType<typeof mount>, label: string) {
    const found = wrapper.findAll("button").find(item => item.text().includes(label));
    if (!found) {
        throw new Error(`Button "${label}" not found`);
    }
    return found;
}

describe("TransmissionSettingsCard", () => {
    beforeEach(() => {
        setActivePinia(createPinia());
        vi.resetAllMocks();
    });

    it("keeps the saved password as null while the field stays empty", async () => {
        const { store, wrapper } = mountCard(null);
        const input = wrapper.get('input[aria-label="Password"]');
        expect((input.element as HTMLInputElement).value).toBe("");
        expect(wrapper.text()).toContain("Password saved. Leave empty to keep it");
        await input.setValue("n3w-secret");
        await input.setValue("");
        expect(store.draft!.transmission.password).toBeNull();
    });

    it("puts a typed password into the draft", async () => {
        const { store, wrapper } = mountCard(null);
        await wrapper.get('input[aria-label="Password"]').setValue("n3w-secret");
        expect(store.draft!.transmission.password).toBe("n3w-secret");
    });

    it("keeps an empty string when no password was saved", async () => {
        const { store, wrapper } = mountCard("");
        const input = wrapper.get('input[aria-label="Password"]');
        await input.setValue("n3w-secret");
        await input.setValue("");
        expect(store.draft!.transmission.password).toBe("");
        expect(wrapper.text()).not.toContain("Delete password");
    });

    it("removes the saved password with an empty string", async () => {
        const { store, wrapper } = mountCard(null);
        await button(wrapper, "Delete password").trigger("click");
        expect(store.draft!.transmission.password).toBe("");
        expect(wrapper.text()).toContain("The password will be deleted when you save");
    });

    it("checks the draft connection and shows the version", async () => {
        api.testTransmission.mockResolvedValue({
            ok: true,
            text: {
                code: "transmissionVersion",
                args: { version: "4.1.4" },
                message: "Connected, Transmission 4.1.4",
            },
        });
        const { store, wrapper } = mountCard(null);
        store.draft!.transmission.url = "192.168.1.50:9091";
        await button(wrapper, "Test connection").trigger("click");
        await flushPromises();
        expect(api.testTransmission).toHaveBeenCalledWith({
            url: "192.168.1.50:9091",
            user: "media",
            password: null,
        });
        expect(wrapper.get("[role=status]").text()).toBe("Connected, Transmission 4.1.4");
        expect(store.isDirty).toBe(true);
    });

    it("shows the error text of a failed check", async () => {
        api.testTransmission.mockResolvedValue({
            ok: false,
            text: {
                code: "transmissionUnauthorized",
                args: {},
                message: "Transmission returned HTTP 401. Check the RPC user name and password.",
            },
        });
        const { wrapper } = mountCard(null);
        await button(wrapper, "Test connection").trigger("click");
        await flushPromises();
        expect(wrapper.get("[role=status]").text()).toBe(
            "Transmission returned HTTP 401. Check the RPC user name and password."
        );
    });

    it("shows a validation error at the address field", async () => {
        const message =
            "Transmission URL must look like http://192.168.1.10:9091/transmission/rpc: http or https, a host name or IP, no ? or #.";
        const error = {
            field: "transmission.url",
            code: "transmissionUrlInvalid",
            args: {},
            message: "Transmission URL must look like http://192.168.1.10:9091/transmission/rpc.",
        };
        api.testTransmission.mockRejectedValue(new ApiError(400, "badRequest", error, [error]));
        const { wrapper } = mountCard(null);
        await button(wrapper, "Test connection").trigger("click");
        await flushPromises();
        expect(wrapper.find("[role=status]").exists()).toBe(false);
        expect(wrapper.text()).toContain(message);
    });
});
