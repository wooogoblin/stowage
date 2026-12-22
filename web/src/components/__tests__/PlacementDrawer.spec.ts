import { beforeEach, describe, expect, it, vi } from "vitest";
import { flushPromises, mount } from "@vue/test-utils";
import { createPinia, setActivePinia } from "pinia";
import { Dialog, Quasar } from "quasar";
import { ApiError } from "@/api/client";
import { placementsApi } from "@/api/placements";
import type { PlacementDetailDto, PlacementStatus } from "@/api/types";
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
    categoryName: "TV Shows",
    reason: {
        code: "ruleMatched",
        args: { rule: "Label series" },
        message: 'Rule "Label series"',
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
    cleanupBlocked: false,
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
        throw new Error(`Button "${label}" not found`);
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
        await button(wrapper, "Roll back").trigger("click");
        expect(create).toHaveBeenCalledWith(
            expect.objectContaining({
                title: "Roll back placement",
                message:
                    "Remove 2 files from the library? Source files in the download folder stay untouched.",
            })
        );
        expect(api.command).not.toHaveBeenCalled();
    });

    it("rolls back only after confirmation", async () => {
        const wrapper = mountDrawer(andor);
        await button(wrapper, "Roll back").trigger("click");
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
        expect(labels.filter(label => label === "Choose category")).toHaveLength(1);
        expect(wrapper.find(".q-select").text()).toContain("Category");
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
        await button(wrapper, "Retry").trigger("click");
        await flushPromises();
        expect(create).not.toHaveBeenCalled();
        expect(api.command).toHaveBeenCalledWith(andor.id, {
            kind: "Retry",
            categoryId: undefined,
        });
    });

    it("warns that the torrent will not be removed", () => {
        const wrapper = mountDrawer({ ...andor, cleanupBlocked: true });

        expect(wrapper.get(".text-warning").text()).toBe(
            "Stowage will not remove this torrent from Transmission: some of its files were not placed."
        );
    });

    it("has no removal warning when nothing blocks it", () => {
        const wrapper = mountDrawer(andor);

        expect(wrapper.text()).not.toContain("Stowage will not remove this torrent");
    });

    it.each<PlacementStatus>(["Done", "CleaningSource"])(
        "shows the error of a %s placement as a postponed removal",
        status => {
            const wrapper = mountDrawer({
                ...andor,
                status,
                error: {
                    code: "cleanupSnapshotIncomplete",
                    args: {},
                    message: "some torrents could not be read",
                },
            });

            const banner = wrapper.get(".q-banner");
            expect(banner.text()).toBe(
                "Removal from Transmission postponed: some torrents in Transmission could not be read, so shared files cannot be ruled out"
            );
            expect(banner.classes()).toContain("bg-warning");
        }
    );

    it("tells that the download is gone and lets the user close the panel", async () => {
        api.get.mockRejectedValue(
            new ApiError(404, "server", {
                code: "placementNotFound",
                args: {},
                message: "Placement not found",
            })
        );
        const store = usePlacementsStore();
        await store.loadDetail(andor.id);
        const wrapper = mount(PlacementDrawer, {
            global: { plugins: [Quasar, withI18n()] },
        });

        expect(wrapper.find("[role=status]").text()).toBe(
            "This download is no longer in the list."
        );
        await wrapper.find("button[aria-label='Close details']").trigger("click");
        expect(wrapper.emitted("close")).toHaveLength(1);
    });
});
