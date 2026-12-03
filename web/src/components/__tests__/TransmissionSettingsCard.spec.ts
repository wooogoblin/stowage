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
        throw new Error(`Кнопка «${label}» не найдена`);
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
        const input = wrapper.get('input[aria-label="Пароль"]');
        expect((input.element as HTMLInputElement).value).toBe("");
        expect(wrapper.text()).toContain("Пароль сохранён. Оставьте пустым, чтобы не менять");
        await input.setValue("n3w-secret");
        await input.setValue("");
        expect(store.draft!.transmission.password).toBeNull();
    });

    it("puts a typed password into the draft", async () => {
        const { store, wrapper } = mountCard(null);
        await wrapper.get('input[aria-label="Пароль"]').setValue("n3w-secret");
        expect(store.draft!.transmission.password).toBe("n3w-secret");
    });

    it("keeps an empty string when no password was saved", async () => {
        const { store, wrapper } = mountCard("");
        const input = wrapper.get('input[aria-label="Пароль"]');
        await input.setValue("n3w-secret");
        await input.setValue("");
        expect(store.draft!.transmission.password).toBe("");
        expect(wrapper.text()).not.toContain("Удалить пароль");
    });

    it("removes the saved password with an empty string", async () => {
        const { store, wrapper } = mountCard(null);
        await button(wrapper, "Удалить пароль").trigger("click");
        expect(store.draft!.transmission.password).toBe("");
        expect(wrapper.text()).toContain("Пароль будет удалён при сохранении");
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
        await button(wrapper, "Проверить подключение").trigger("click");
        await flushPromises();
        expect(api.testTransmission).toHaveBeenCalledWith({
            url: "192.168.1.50:9091",
            user: "media",
            password: null,
        });
        expect(wrapper.get("[role=status]").text()).toBe("Подключено, Transmission 4.1.4");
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
        await button(wrapper, "Проверить подключение").trigger("click");
        await flushPromises();
        expect(wrapper.get("[role=status]").text()).toBe(
            "Transmission вернул HTTP 401. Проверьте логин и пароль RPC."
        );
    });

    it("shows a validation error at the address field", async () => {
        const message =
            "Адрес Transmission должен быть вида http://192.168.1.10:9091/transmission/rpc: схема http или https, имя или IP сервера, без ? и #.";
        const error = {
            field: "transmission.url",
            code: "transmissionUrlInvalid",
            args: {},
            message: "Transmission URL must look like http://192.168.1.10:9091/transmission/rpc.",
        };
        api.testTransmission.mockRejectedValue(new ApiError(400, "badRequest", error, [error]));
        const { wrapper } = mountCard(null);
        await button(wrapper, "Проверить подключение").trigger("click");
        await flushPromises();
        expect(wrapper.find("[role=status]").exists()).toBe(false);
        expect(wrapper.text()).toContain(message);
    });
});
