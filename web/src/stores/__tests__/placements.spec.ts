import { beforeEach, describe, expect, it, vi } from "vitest";
import { createPinia, setActivePinia } from "pinia";
import { ApiError } from "@/api/client";
import { placementsApi } from "@/api/placements";
import type { PlacementDetailDto } from "@/api/types";
import { notifyError } from "@/utils/notify";
import { usePlacementsStore } from "../placements";
import { withI18n } from "@/test/i18n";

vi.mock("@/api/placements", () => ({
    placementsApi: {
        list: vi.fn(),
        get: vi.fn(),
        command: vi.fn(),
        approveAll: vi.fn(),
    },
}));

vi.mock("@/utils/notify", () => ({ notifyError: vi.fn(), notifySuccess: vi.fn() }));

const api = vi.mocked(placementsApi);

const removedId = "3c9a1f2e-5b7d-4e8f-a1b2-c3d4e5f60718";
const otherId = "7d2e9b40-1c6a-4f35-8e9d-0a4b5c6d7e8f";

const notFound = new ApiError(404, "server", {
    code: "placementNotFound",
    args: {},
    message: "Placement not found",
});

function detailOf(id: string): PlacementDetailDto {
    return {
        id,
        torrentName: "Andor.S02.1080p.DSNP.WEB-DL",
    } as PlacementDetailDto;
}

describe("placements store", () => {
    beforeEach(() => {
        withI18n();
        setActivePinia(createPinia());
        vi.resetAllMocks();
        api.list.mockResolvedValue([]);
    });

    it("marks the detail as missing on 404 without showing an error", async () => {
        api.get.mockRejectedValue(notFound);
        const store = usePlacementsStore();

        await store.loadDetail(removedId);

        expect(store.detail).toBeNull();
        expect(store.detailMissing).toBe(true);
        expect(notifyError).not.toHaveBeenCalled();
    });

    it("does not request the missing detail again on refresh", async () => {
        api.get.mockRejectedValue(notFound);
        const store = usePlacementsStore();
        await store.loadDetail(removedId);
        api.get.mockClear();

        await store.refresh();

        expect(api.get).not.toHaveBeenCalled();
        expect(store.detailMissing).toBe(true);
    });

    it("loads the details of another placement and clears the missing flag", async () => {
        api.get.mockRejectedValueOnce(notFound);
        const store = usePlacementsStore();
        await store.loadDetail(removedId);
        api.get.mockResolvedValue(detailOf(otherId));

        await store.loadDetail(otherId);

        expect(api.get).toHaveBeenLastCalledWith(otherId);
        expect(store.detailMissing).toBe(false);
        expect(store.detail?.id).toBe(otherId);
    });

    it("requests the same placement again when it is selected after a 404", async () => {
        api.get.mockRejectedValueOnce(notFound);
        const store = usePlacementsStore();
        await store.loadDetail(removedId);
        api.get.mockResolvedValue(detailOf(removedId));

        await store.loadDetail(removedId);

        expect(api.get).toHaveBeenCalledTimes(2);
        expect(store.detailMissing).toBe(false);
        expect(store.detail?.id).toBe(removedId);
    });

    it("clears the missing flag when the selection is cleared", async () => {
        api.get.mockRejectedValue(notFound);
        const store = usePlacementsStore();
        await store.loadDetail(removedId);

        store.clearSelection();

        expect(store.detailMissing).toBe(false);
        expect(store.selectedId).toBeNull();
    });

    it("reports a series of list failures once", async () => {
        api.list.mockRejectedValue(new ApiError(0, "noConnection"));
        const store = usePlacementsStore();

        await store.refresh();
        await store.refresh();

        expect(notifyError).toHaveBeenCalledTimes(1);
    });

    it("reports a new failure after a successful request", async () => {
        const failure = new ApiError(0, "noConnection");
        api.list
            .mockRejectedValueOnce(failure)
            .mockResolvedValueOnce([])
            .mockRejectedValueOnce(failure);
        const store = usePlacementsStore();

        await store.refresh();
        await store.refresh();
        await store.refresh();

        expect(notifyError).toHaveBeenCalledTimes(2);
    });

    it("keeps the details and does not request them when the list fails", async () => {
        api.get.mockResolvedValue(detailOf(otherId));
        const store = usePlacementsStore();
        await store.loadDetail(otherId);
        api.get.mockClear();
        api.list.mockRejectedValue(new ApiError(0, "noConnection"));

        await store.refresh();

        expect(api.get).not.toHaveBeenCalled();
        expect(store.detail?.id).toBe(otherId);
    });

    it("shows other errors and keeps requesting the details", async () => {
        const failure = new ApiError(500, "server");
        api.get.mockRejectedValue(failure);
        const store = usePlacementsStore();

        await store.loadDetail(removedId);
        await store.refresh();

        expect(store.detailMissing).toBe(false);
        expect(notifyError).toHaveBeenCalledWith(failure);
        expect(api.get).toHaveBeenCalledTimes(2);
    });
});
