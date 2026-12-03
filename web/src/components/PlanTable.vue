<template>
    <div>
        <q-banner v-if="warning" dense rounded class="bg-warning text-black q-mb-sm plan-warning">
            {{ warning }}
        </q-banner>
        <q-banner v-if="error" dense rounded class="bg-negative text-white q-mb-sm">
            {{ error }}
        </q-banner>
        <q-table
            v-else
            flat
            dense
            class="surface"
            row-key="source"
            :rows="files"
            :columns="columns"
            :pagination="{ rowsPerPage: 50 }"
            :rows-per-page-options="[50]"
            :grid="compact || $q.screen.lt.sm"
            no-data-label="Файлов в плане нет"
        >
            <template #item="cell">
                <div class="col-12 q-pa-sm plan-item">
                    <div class="mono wrap-path">{{ cell.row.destination }}</div>
                    <div class="mono text-caption text-grey-6 wrap-path">{{ cell.row.source }}</div>
                    <div class="text-caption q-mt-xs">
                        {{ actionTexts[cell.row.action as FileAction].title }} ·
                        <span class="tabular">{{ formatBytes(cell.row.length) }}</span>
                        <template v-if="showState">
                            ·
                            {{
                                cell.row.state
                                    ? fileStateTexts[cell.row.state as PlacementFileState]
                                    : "—"
                            }}
                        </template>
                    </div>
                </div>
            </template>
            <template #body-cell-path="cell">
                <q-td :props="cell" class="wrap-path plan-path">
                    <div class="mono">{{ cell.row.destination }}</div>
                    <div class="mono text-caption text-grey-6">{{ cell.row.source }}</div>
                </q-td>
            </template>
            <template #body-cell-length="cell">
                <q-td :props="cell" class="tabular">{{ formatBytes(cell.row.length) }}</q-td>
            </template>
            <template #body-cell-action="cell">
                <q-td :props="cell">{{ actionTexts[cell.row.action as FileAction].title }}</q-td>
            </template>
            <template #body-cell-state="cell">
                <q-td :props="cell">
                    {{
                        cell.row.state ? fileStateTexts[cell.row.state as PlacementFileState] : "—"
                    }}
                </q-td>
            </template>
        </q-table>
        <q-expansion-item
            v-if="skipped.length > 0"
            dense
            class="q-mt-sm surface"
            :label="`Пропущено: ${skipped.length}`"
        >
            <q-list dense separator>
                <q-item v-for="file in skipped" :key="file.path">
                    <q-item-section>
                        <q-item-label class="mono wrap-path">{{ file.path }}</q-item-label>
                        <q-item-label caption>
                            {{ skipReasonTexts[file.reason]
                            }}<template v-if="file.detail">: {{ file.detail }}</template>
                        </q-item-label>
                    </q-item-section>
                </q-item>
            </q-list>
        </q-expansion-item>
    </div>
</template>

<script setup lang="ts">
import { computed } from "vue";
import type { QTableColumn } from "quasar";
import type { FileAction, PlacementFileState, PlannedFile, SkippedFile } from "@/api/types";
import { actionTexts } from "@/texts/actionTexts";
import { fileStateTexts } from "@/texts/fileStateTexts";
import { skipReasonTexts } from "@/texts/skipReasonTexts";
import { formatBytes } from "@/utils/formatBytes";

export type PlanRow = PlannedFile & { state?: PlacementFileState };

const props = withDefaults(
    defineProps<{
        files: PlanRow[];
        skipped: SkippedFile[];
        showState?: boolean;
        compact?: boolean;
        error?: string | null;
        warning?: string | null;
    }>(),
    { showState: false, compact: false, error: null, warning: null }
);

const columns = computed<QTableColumn[]>(() => {
    const result: QTableColumn[] = [
        { name: "path", label: "Назначение и источник", field: "source", align: "left" },
        { name: "action", label: "Действие", field: "action", align: "left" },
        { name: "length", label: "Размер", field: "length", align: "right" },
    ];
    if (props.showState) {
        result.push({ name: "state", label: "Состояние", field: "state", align: "left" });
    }
    return result;
});
</script>
