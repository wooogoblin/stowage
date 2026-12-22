<template>
    <q-page class="page-wrap">
        <div class="row q-col-gutter-sm q-mb-md">
            <div class="col-12 col-sm-4 col-md-3">
                <q-select
                    v-model="level"
                    dense
                    outlined
                    emit-value
                    map-options
                    :label="t('journal.level')"
                    :options="levelOptions"
                />
            </div>
            <div class="col-12 col-sm-6">
                <q-input
                    v-model="search"
                    dense
                    outlined
                    clearable
                    debounce="300"
                    :label="t('journal.search')"
                >
                    <template #prepend>
                        <q-icon name="sym_o_search" />
                    </template>
                </q-input>
            </div>
        </div>
        <q-table
            flat
            class="surface"
            row-key="id"
            :rows="entries"
            :columns="columns"
            :loading="loading"
            :pagination="{ rowsPerPage: 50 }"
            :rows-per-page-options="[50]"
            :grid="$q.screen.lt.sm"
            :no-data-label="t('journal.noData')"
        >
            <template #item="cell">
                <div class="col-12 q-pa-xs">
                    <q-card flat class="surface">
                        <q-card-section class="q-py-sm">
                            <div class="row items-center q-gutter-x-sm">
                                <q-badge
                                    :color="journalLevelColors[cell.row.level as JournalLevel]"
                                    :text-color="cell.row.level === 'Error' ? 'white' : 'black'"
                                    :label="t(`journalLevel.${cell.row.level}`)"
                                />
                                <span class="text-caption tabular">
                                    {{ formatDateTime(cell.row.time) }}
                                </span>
                            </div>
                            <router-link
                                v-if="cell.row.placementId"
                                class="block q-mt-xs wrap-path"
                                :to="{ name: 'placements', query: { id: cell.row.placementId } }"
                            >
                                {{ cell.row.torrentName }}
                            </router-link>
                            <div class="q-mt-xs wrap-path">{{ localize(cell.row.message) }}</div>
                        </q-card-section>
                    </q-card>
                </div>
            </template>
            <template #body-cell-time="cell">
                <q-td :props="cell" class="tabular">{{ formatDateTime(cell.row.time) }}</q-td>
            </template>
            <template #body-cell-level="cell">
                <q-td :props="cell">
                    <q-badge
                        :color="journalLevelColors[cell.row.level as JournalLevel]"
                        :text-color="cell.row.level === 'Error' ? 'white' : 'black'"
                        :label="t(`journalLevel.${cell.row.level}`)"
                    />
                </q-td>
            </template>
            <template #body-cell-message="cell">
                <q-td :props="cell" class="wrap-path">{{ localize(cell.row.message) }}</q-td>
            </template>
            <template #body-cell-torrent="cell">
                <q-td :props="cell" class="wrap-path">
                    <router-link
                        v-if="cell.row.placementId"
                        :to="{ name: 'placements', query: { id: cell.row.placementId } }"
                    >
                        {{ cell.row.torrentName }}
                    </router-link>
                    <span v-else>—</span>
                </q-td>
            </template>
        </q-table>
    </q-page>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from "vue";
import type { QTableColumn } from "quasar";
import { useI18n } from "vue-i18n";
import { journalApi } from "@/api/journal";
import type { JournalEntry, JournalLevel } from "@/api/types";
import { journalLevels } from "@/api/types";
import { localize, searchCodes } from "@/i18n";
import { journalLevelColors } from "@/texts/colors";
import { formatDateTime } from "@/utils/formatDateTime";
import { notifyError } from "@/utils/notify";

const refreshIntervalMs = 10000;
const limit = 500;

const { t, locale } = useI18n();
const entries = ref<JournalEntry[]>([]);
const loading = ref(false);
const level = ref<JournalLevel | null>(null);
const search = ref("");
let timer: ReturnType<typeof setInterval> | null = null;
let failed = false;

const levelOptions = computed(() => [
    { label: t("journal.allLevels"), value: null },
    ...journalLevels.map(value => ({ label: t(`journalLevel.${value}`), value })),
]);

const columns = computed<QTableColumn[]>(() => [
    { name: "time", label: t("journal.columnTime"), field: "time", align: "left" },
    { name: "level", label: t("journal.columnLevel"), field: "level", align: "left" },
    { name: "torrent", label: t("journal.columnTorrent"), field: "torrentName", align: "left" },
    {
        name: "message",
        label: t("journal.columnMessage"),
        field: "message",
        align: "left",
        classes: "wrap-path",
    },
]);

async function load(): Promise<void> {
    loading.value = true;
    try {
        entries.value = await journalApi.get({
            minLevel: level.value ?? undefined,
            search: search.value?.trim() || undefined,
            codes: searchCodes(search.value ?? ""),
            limit,
        });
        failed = false;
    } catch (e) {
        if (!failed) {
            notifyError(e);
        }
        failed = true;
    } finally {
        loading.value = false;
    }
}

watch([level, search, locale], () => void load());

onMounted(() => {
    void load();
    timer = setInterval(() => {
        if (document.visibilityState === "visible") {
            void load();
        }
    }, refreshIntervalMs);
});

onBeforeUnmount(() => {
    if (timer) {
        clearInterval(timer);
    }
});
</script>
