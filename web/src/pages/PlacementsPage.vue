<template>
    <q-page class="page-wrap">
        <SetupChecklist v-if="checklist.visible.value && placements.loaded" />

        <div class="row items-center q-mb-sm q-gutter-sm chips-row">
            <q-chip
                v-for="item in filterChips"
                :key="item.key"
                clickable
                :outline="activeFilter !== item.key"
                :color="activeFilter === item.key ? 'primary' : undefined"
                :text-color="activeFilter === item.key ? 'white' : undefined"
                @click="placements.filter = item.key"
            >
                {{ t(`placementFilter.${item.key}`) }}
                <q-badge
                    floating
                    rounded
                    :color="item.count > 0 ? 'primary' : 'grey-6'"
                    class="tabular"
                    :label="item.count"
                    style="position: static; margin-left: 6px"
                />
            </q-chip>
        </div>

        <div class="row items-center q-mb-md q-col-gutter-sm">
            <div class="col-12 col-sm-5">
                <q-input
                    v-model="placements.search"
                    dense
                    outlined
                    clearable
                    :label="t('placements.search')"
                >
                    <template #prepend>
                        <q-icon name="sym_o_search" />
                    </template>
                </q-input>
            </div>
            <div v-if="activeFilter === 'approval' && approvalCount > 0" class="col-auto">
                <q-btn
                    unelevated
                    no-caps
                    color="primary"
                    :label="t('placements.approveAll', { count: approvalCount })"
                    :disable="status.status?.mode === 'DryRun'"
                    @click="confirmApproveAll"
                >
                    <q-tooltip v-if="status.status?.mode === 'DryRun'">
                        {{ t("placements.dryRunDisabled") }}
                    </q-tooltip>
                </q-btn>
            </div>
        </div>

        <q-table
            flat
            class="surface"
            row-key="id"
            :rows="rows"
            :columns="columns"
            :loading="placements.loading && !placements.loaded"
            :pagination="{ rowsPerPage: 50 }"
            :rows-per-page-options="[50]"
            :grid="$q.screen.lt.sm"
            :no-data-label="t('placements.noData')"
        >
            <template #body="cell">
                <q-tr
                    :props="cell"
                    class="cursor-pointer"
                    tabindex="0"
                    @click="open(cell.row.id)"
                    @keydown.enter="open(cell.row.id)"
                >
                    <q-td key="name" :props="cell" class="wrap-path col-name">
                        <div class="text-weight-medium">{{ cell.row.torrentName }}</div>
                        <div v-if="cell.row.status !== 'Unclassified'" class="text-caption tabular">
                            {{ t("common.files", cell.row.fileCount) }} ·
                            {{ formatBytes(cell.row.totalBytes) }}
                        </div>
                        <div
                            v-if="problemLine(cell.row)"
                            class="text-caption error-line"
                            :class="problemLine(cell.row)!.color"
                            :title="problemLine(cell.row)!.title"
                        >
                            {{ problemLine(cell.row)!.text }}
                        </div>
                    </q-td>
                    <q-td key="category" :props="cell">{{ cell.row.categoryName ?? "—" }}</q-td>
                    <q-td key="status" :props="cell">
                        <StatusBadge :status="cell.row.status" />
                        <q-badge
                            v-if="cell.row.queuedCommand"
                            outline
                            color="primary"
                            class="q-ml-xs"
                        >
                            {{ t("placements.queued") }}
                        </q-badge>
                    </q-td>
                    <q-td key="destination" :props="cell" class="mono wrap-path col-dest">
                        {{ cell.row.destinationRoot || "—" }}
                    </q-td>
                    <q-td v-if="!$q.screen.lt.lg" key="updated" :props="cell" class="tabular">
                        {{ formatRelativeTime(cell.row.updatedAt) }}
                    </q-td>
                    <q-td key="action" :props="cell" auto-width>
                        <q-btn
                            v-if="quickAction(cell.row)"
                            outline
                            dense
                            no-caps
                            color="primary"
                            class="q-px-sm"
                            :label="t(`command.${quickAction(cell.row)!}.label`)"
                            @click.stop="runQuick(cell.row, quickAction(cell.row)!)"
                        />
                    </q-td>
                </q-tr>
            </template>
            <template #item="cell">
                <div class="col-12 q-pa-xs">
                    <q-card flat class="surface cursor-pointer" @click="open(cell.row.id)">
                        <q-card-section>
                            <div class="text-weight-medium wrap-path">
                                {{ cell.row.torrentName }}
                            </div>
                            <div
                                v-if="cell.row.status !== 'Unclassified'"
                                class="text-caption tabular"
                            >
                                {{ t("common.files", cell.row.fileCount) }} ·
                                {{ formatBytes(cell.row.totalBytes) }}
                            </div>
                            <div
                                v-if="problemLine(cell.row)"
                                class="text-caption wrap-path"
                                :class="problemLine(cell.row)!.color"
                            >
                                {{ problemLine(cell.row)!.text }}
                            </div>
                            <div class="q-mt-xs">
                                <StatusBadge :status="cell.row.status" />
                                <span class="q-ml-sm">{{ cell.row.categoryName ?? "" }}</span>
                            </div>
                        </q-card-section>
                    </q-card>
                </div>
            </template>
        </q-table>

        <q-drawer
            v-model="drawerOpen"
            side="right"
            overlay
            bordered
            behavior="desktop"
            :width="drawerWidth"
            @hide="close"
        >
            <PlacementDrawer @close="close" />
        </q-drawer>
    </q-page>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, watch } from "vue";
import { Dialog, useQuasar, type QTableColumn } from "quasar";
import { useI18n } from "vue-i18n";
import { useRoute, useRouter } from "vue-router";
import type { LocalizedTextDto, PlacementCommandKind, PlacementSummaryDto } from "@/api/types";
import PlacementDrawer from "@/components/PlacementDrawer.vue";
import SetupChecklist from "@/components/SetupChecklist.vue";
import StatusBadge from "@/components/StatusBadge.vue";
import { useSetupChecklist } from "@/composables/useSetupChecklist";
import { localize } from "@/i18n";
import { useDiagnosticsStore } from "@/stores/diagnostics";
import { usePlacementsStore } from "@/stores/placements";
import { useStatusStore } from "@/stores/status";
import { formatBytes } from "@/utils/formatBytes";
import { formatRelativeTime } from "@/utils/formatRelativeTime";
import {
    countForFilter,
    placementFilters,
    type PlacementFilterKey,
} from "@/utils/placementFilters";

const refreshIntervalMs = 5000;

const $q = useQuasar();
const { t } = useI18n();
const route = useRoute();
const router = useRouter();
const placements = usePlacementsStore();
const status = useStatusStore();
const diagnostics = useDiagnosticsStore();
const checklist = useSetupChecklist();
let timer: ReturnType<typeof setInterval> | null = null;

const allColumns = computed<QTableColumn[]>(() => [
    { name: "name", label: t("placements.columnTorrent"), field: "torrentName", align: "left" },
    {
        name: "category",
        label: t("placements.columnCategory"),
        field: "categoryName",
        align: "left",
    },
    { name: "status", label: t("placements.columnStatus"), field: "status", align: "left" },
    {
        name: "destination",
        label: t("placements.columnDestination"),
        field: "destinationRoot",
        align: "left",
    },
    { name: "updated", label: t("placements.columnUpdated"), field: "updatedAt", align: "left" },
    { name: "action", label: "", field: "id", align: "right" },
]);

const columns = computed(() =>
    $q.screen.lt.lg
        ? allColumns.value.filter(column => column.name !== "updated")
        : allColumns.value
);

const mode = computed(() => status.status?.mode ?? null);

const activeFilter = computed<PlacementFilterKey>(() => {
    if (placements.filter) {
        return placements.filter;
    }
    return countForFilter("attention", placements.counts, mode.value) > 0 ? "attention" : "all";
});

const filterChips = computed(() =>
    placementFilters.map(key => ({
        key,
        count: countForFilter(key, placements.counts, mode.value),
    }))
);

const approvalCount = computed(() => placements.counts.Planned);

const rows = computed(() => placements.visibleItems(activeFilter.value, mode.value));

const drawerWidth = computed(() => Math.min(720, $q.screen.width));

const drawerOpen = computed({
    get: () => !!route.query.id,
    set: value => {
        if (!value) {
            close();
        }
    },
});

function firstLine(text: LocalizedTextDto): string {
    return localize(text).split("\n")[0];
}

function problemLine(
    row: PlacementSummaryDto
): { text: string; title: string; color: string } | null {
    if (!row.error) {
        return null;
    }
    const error = { text: firstLine(row.error), title: localize(row.error) };
    switch (row.status) {
        case "Failed":
            return { ...error, color: "text-negative" };
        case "Unclassified":
            return { ...error, color: "text-warning" };
        case "Done":
        case "CleaningSource":
            return {
                text: t("placements.removalPostponed", { reason: error.text }),
                title: t("placements.removalPostponed", { reason: error.title }),
                color: "text-warning",
            };
        default:
            return null;
    }
}

function open(id: string): void {
    void router.replace({ query: { ...route.query, id } });
}

function close(): void {
    if (route.query.id) {
        const rest = { ...route.query };
        delete rest.id;
        void router.replace({ query: rest });
    }
}

function quickAction(row: PlacementSummaryDto): PlacementCommandKind | null {
    const priority: PlacementCommandKind[] = ["Approve", "Retry", "AssignCategory"];
    return priority.find(kind => row.availableActions.includes(kind)) ?? null;
}

function runQuick(row: PlacementSummaryDto, kind: PlacementCommandKind): void {
    if (kind === "AssignCategory") {
        open(row.id);
    } else {
        void placements.sendCommand(row.id, kind);
    }
}

function confirmApproveAll(): void {
    Dialog.create({
        color: "primary",
        title: t("placements.approveAllTitle"),
        message: t("placements.approveAllMessage", {
            torrents: t("common.torrents", approvalCount.value),
        }),
        cancel: { label: t("common.cancel"), flat: true, noCaps: true },
        ok: { label: t("placements.approveAllTitle"), color: "primary", noCaps: true },
        persistent: true,
    }).onOk(() => void placements.approveAll());
}

watch(
    () => route.query.id,
    id => {
        if (typeof id === "string") {
            void placements.loadDetail(id);
        } else {
            placements.clearSelection();
        }
    },
    { immediate: true }
);

onMounted(() => {
    void placements.refresh();
    void diagnostics.load();
    timer = setInterval(() => {
        if (document.visibilityState === "visible") {
            void placements.refresh();
        }
    }, refreshIntervalMs);
});

onBeforeUnmount(() => {
    if (timer) {
        clearInterval(timer);
    }
    placements.clearSelection();
});
</script>
