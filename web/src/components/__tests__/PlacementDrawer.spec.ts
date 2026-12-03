import { beforeEach, describe, expect, it, vi } from "vitest";
import { flushPromises, mount } from "@vue/test-utils";
import { createPinia, setActivePinia } from "pinia";
import { Dialog, Quasar } from "quasar";
import { placementsApi } from "@/api/placements";
import type { PlacementDetailDto } from "@/api/types";
import { usePlacementsStore } from "@/stores/placements";
import PlacementDrawer from "../PlacementDrawer.vue";
import { withI18n } from "@/test/i18n";

vi.mock("quasar", async original => {
    const actual = await original<typeof import("quasar")>();
    return { ...actual, Dialog: { create: vi.fn() } };
});

vi.mock("@/api/placements", () => ({
    placementsApi: {
        list: vi.fn(),
        get: vi.fn(),
        command: vi.fn(),
        approveAll: vi.fn(),
    },
}));

vi.mock("@/api/preview", () => ({ previewApi: { preview: vi.fn(), rules: vi.fn() } }));

vi.mock("@/utils/notify", () => ({ notifyError: vi.fn(), notifySuccess: vi.fn() }));

const andor: PlacementDetailDto = {
    id: "3c9a1f2e-5b7d-4e8f-a1b2-c3d4e5f60718",
    torrentName: "Andor.S02.1080p.DSNP.WEB-DL",
    status: "Done",
    categoryId: "0b1e0b8f-6a52-4d4f-9d7e-2c1b1d7a5c01",
    categoryName: "Сериалы",
    reason: {
        code: "ruleMatched",
        args: { rule: "Метка series" },
        message: 'Rule "Метка series"',
    },
    error: null,
    destinationRoot: "VIDEO/Series/Andor/Season 02",
    fileCount: 2,
    totalBytes: 5_798_205_849,
    skippedCount: 0,
    sourceRemoved: false,
    queuedCommand: null,
    availableActions: ["Rollback", "AssignCategory"],
    updatedAt: "2026-12-02T17:24:34Z",
    action: "Hardlink",
    coversAllFiles: true,
    files: [
        {
            source: "VIDEO/Downloads/Andor.S02.1080p.DSNP.WEB-DL/Andor.S02E01.1080p.WEB-DL.mkv",
            destination: "VIDEO/Series/Andor/Season 02/Andor.S02E01.1080p.WEB-DL.mkv",
            action: "Hardlink",
            length: 2_899_102_924,
            state: "Installed",
        },
        {
            source: "VIDEO/Downloads/Andor.S02.1080p.DSNP.WEB-DL/Andor.S02E02.1080p.WEB-DL.mkv",
            destination: "VIDEO/Series/Andor/Season 02/Andor.S02E02.1080p.WEB-DL.mkv",
            action: "Hardlink",
            length: 2_899_102_925,
            state: "Installed",
        },
    ],
    skippedFiles: [],
    journal: [],
};

vi.stubGlobal(
    "ResizeObserver",
    class {
        observe(): void {}
        unobserve(): void {}
        disconnect(): void {}
    }
);

const create = vi.mocked(Dialog.create);
const api = vi.mocked(placementsApi);

function mountDrawer(detail: PlacementDetailDto) {
    const store = usePlacementsStore();
    store.detail = detail;
    return mount(PlacementDrawer, { global: { plugins: [Quasar, withI18n()] } });
}

function button(wrapper: ReturnType<typeof mountDrawer>, label: string) {
    const found = wrapper.findAll("button").find(item => item.text() === label);
    if (!found) {
        throw new Error(`Кнопка «${label}» не найдена`);
    }
    return found;
}

describe("PlacementDrawer", () => {
    let confirm: (() => void) | null;

    beforeEach(() => {
        setActivePinia(createPinia());
        vi.resetAllMocks();
        confirm = null;
        create.mockImplementation(
            () =>
                ({
                    onOk: (handler: () => void) => {
                        confirm = handler;
                    },
                }) as unknown as ReturnType<typeof Dialog.create>
        );
        api.list.mockResolvedValue([]);
        api.command.mockResolvedValue(undefined);
    });

    it("asks before rolling back and names the file count", async () => {
        const wrapper = mountDrawer(andor);
        await button(wrapper, "Откатить").trigger("click");
        expect(create).toHaveBeenCalledWith(
            expect.objectContaining({
                title: "Откатить раскладку",
                message: "Убрать 2 файла из библиотеки? Исходные файлы в загрузках не трогаются.",
            })
        );
        expect(api.command).not.toHaveBeenCalled();
    });

    it("rolls back only after confirmation", async () => {
        const wrapper = mountDrawer(andor);
        await button(wrapper, "Откатить").trigger("click");
        confirm?.();
        await flushPromises();
        expect(api.command).toHaveBeenCalledWith(andor.id, {
            kind: "Rollback",
            categoryId: undefined,
        });
    });

    it("offers the category choice once, next to the category select", () => {
        const wrapper = mountDrawer(andor);
        const labels = wrapper.findAll("button").map(item => item.text());
        expect(labels.filter(label => label === "Выбрать категорию")).toHaveLength(1);
        expect(wrapper.find(".q-select").text()).toContain("Категория");
    });

    it("retries a failed placement without asking", async () => {
        const wrapper = mountDrawer({
            ...andor,
            status: "Failed",
            error: {
                code: "destinationBusy",
                args: {
                    path: "VIDEO/Movies/Dune Part Two/Dune.Part.Two.2024.2160p.UHD.BluRay.mkv",
                },
                message:
                    "Path is already taken: VIDEO/Movies/Dune Part Two/Dune.Part.Two.2024.2160p.UHD.BluRay.mkv",
            },
            availableActions: ["Retry"],
        });
        await button(wrapper, "Повторить").trigger("click");
        await flushPromises();
        expect(create).not.toHaveBeenCalled();
        expect(api.command).toHaveBeenCalledWith(andor.id, {
            kind: "Retry",
            categoryId: undefined,
        });
    });
});
