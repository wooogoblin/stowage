import { computed, ref } from "vue";
import { defineStore } from "pinia";
import { ApiError } from "@/api/client";
import { placementsApi } from "@/api/placements";
import type {
    PlacementCommandKind,
    PlacementDetailDto,
    PlacementStatus,
    PlacementSummaryDto,
    ProcessingMode,
} from "@/api/types";
import { placementStatuses } from "@/api/types";
import { i18n } from "@/i18n";
import { type PlacementFilterKey, statusesForFilter } from "@/utils/placementFilters";
import { notifyError, notifySuccess } from "@/utils/notify";

export const usePlacementsStore = defineStore("placements", () => {
    const items = ref<PlacementSummaryDto[]>([]);
    const loaded = ref(false);
    const loading = ref(false);
    const filter = ref<PlacementFilterKey | null>(null);
    const search = ref("");
    const selectedId = ref<string | null>(null);
    const detail = ref<PlacementDetailDto | null>(null);
    const detailLoading = ref(false);
    const detailMissing = ref(false);

    const counts = computed<Record<PlacementStatus, number>>(() => {
        const result = Object.fromEntries(placementStatuses.map(s => [s, 0])) as Record<
            PlacementStatus,
            number
        >;
        for (const item of items.value) {
            result[item.status]++;
        }
        return result;
    });

    function visibleItems(
        key: PlacementFilterKey,
        mode: ProcessingMode | null
    ): PlacementSummaryDto[] {
        const statuses = statusesForFilter(key, mode);
        const query = search.value.trim().toLowerCase();
        return items.value.filter(
            item =>
                (!statuses || statuses.includes(item.status)) &&
                (!query || item.torrentName.toLowerCase().includes(query))
        );
    }

    let listFailed = false;

    async function refresh(): Promise<void> {
        loading.value = true;
        try {
            items.value = await placementsApi.list();
            loaded.value = true;
            listFailed = false;
        } catch (e) {
            if (!listFailed) {
                notifyError(e);
            }
            listFailed = true;
            return;
        } finally {
            loading.value = false;
        }
        if (selectedId.value && !detailMissing.value) {
            await loadDetail(selectedId.value, false);
        }
    }

    async function loadDetail(id: string, showLoading = true): Promise<void> {
        detailMissing.value = false;
        selectedId.value = id;
        if (showLoading) {
            detailLoading.value = true;
        }
        try {
            const loadedDetail = await placementsApi.get(id);
            if (selectedId.value === id) {
                detail.value = loadedDetail;
            }
        } catch (e) {
            if (selectedId.value === id) {
                detail.value = null;
                if (e instanceof ApiError && e.status === 404) {
                    detailMissing.value = true;
                } else {
                    notifyError(e);
                }
            }
        } finally {
            detailLoading.value = false;
        }
    }

    function clearSelection(): void {
        selectedId.value = null;
        detail.value = null;
        detailMissing.value = false;
    }

    async function sendCommand(
        id: string,
        kind: PlacementCommandKind,
        categoryId?: string
    ): Promise<boolean> {
        try {
            await placementsApi.command(id, { kind, categoryId });
            notifySuccess(i18n.global.t(`command.${kind}.notice`));
            await refresh();
            return true;
        } catch (e) {
            notifyError(e);
            return false;
        }
    }

    async function approveAll(): Promise<void> {
        try {
            const result = await placementsApi.approveAll();
            notifySuccess(i18n.global.t("command.approveAllNotice", { count: result.count }));
            await refresh();
        } catch (e) {
            notifyError(e);
        }
    }

    return {
        items,
        loaded,
        loading,
        filter,
        search,
        selectedId,
        detail,
        detailLoading,
        detailMissing,
        counts,
        visibleItems,
        refresh,
        loadDetail,
        clearSelection,
        sendCommand,
        approveAll,
    };
});
