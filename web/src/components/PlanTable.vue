<template>
    <div>
        <q-banner v-if="warning" dense rounded class="bg-warning text-black q-mb-sm plan-warning">
            {{ localize(warning) }}
        </q-banner>
        <q-banner v-if="error" dense rounded class="bg-negative text-white q-mb-sm">
            {{ localize(error) }}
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
            :no-data-label="t('plan.noFiles')"
        >
            <template #item="cell">
                <div class="col-12 q-pa-sm plan-item">
                    <div class="mono wrap-path">
                        {{ cell.row.destination }}
                        <q-badge
                            v-if="cell.row.destinationMissing"
                            color="negative"
                            :label="t('plan.missing')"
                        />
                    </div>
                    <div class="mono text-caption text-grey-6 wrap-path">
                        {{ cell.row.source }}
                        <q-badge
                            v-if="cell.row.sourceMissing"
                            color="negative"
                            :label="t('plan.missing')"
                        />
                    </div>
                    <div class="text-caption q-mt-xs">
                        {{ t(`fileAction.${cell.row.action as FileAction}.title`) }} ·
                        <span class="tabular">{{ formatBytes(cell.row.length) }}</span>
                        <template v-if="showState">
                            ·
                            {{ stateText(cell.row.state) }}
                        </template>
                    </div>
                </div>
            </template>
            <template #body-cell-path="cell">
                <q-td :props="cell" class="wrap-path plan-path">
                    <div class="mono">
                        {{ cell.row.destination }}
                        <q-badge
                            v-if="cell.row.destinationMissing"
                            color="negative"
                            :label="t('plan.missing')"
                        />
                    </div>
                    <div class="mono text-caption text-grey-6">
                        {{ cell.row.source }}
                        <q-badge
                            v-if="cell.row.sourceMissing"
                            color="negative"
                            :label="t('plan.missing')"
                        />
                    </div>
                </q-td>
            </template>
            <template #body-cell-length="cell">
                <q-td :props="cell" class="tabular">{{ formatBytes(cell.row.length) }}</q-td>
            </template>
            <template #body-cell-action="cell">
                <q-td :props="cell">{{
                    t(`fileAction.${cell.row.action as FileAction}.title`)
                }}</q-td>
            </template>
            <template #body-cell-state="cell">
                <q-td :props="cell">
                    {{ stateText(cell.row.state) }}
                </q-td>
            </template>
        </q-table>
        <q-expansion-item
            v-if="skipped.length > 0"
            dense
            class="q-mt-sm surface"
            :label="t('plan.skipped', { count: skipped.length })"
        >
            <q-list dense separator>
                <q-item v-for="file in skipped" :key="file.path">
                    <q-item-section>
                        <q-item-label class="mono wrap-path">{{ file.path }}</q-item-label>
                        <q-item-label caption>
                            {{ t(`skipReason.${file.reason}`)
                            }}<template v-if="file.detail">: {{ localize(file.detail) }}</template>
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
import { useI18n } from "vue-i18n";
import type {
    FileAction,
    LocalizedTextDto,
    PlacementFileState,
    PlannedFile,
    SkippedFile,
} from "@/api/types";
import { localize } from "@/i18n";
import { formatBytes } from "@/utils/formatBytes";

export type PlanRow = PlannedFile & {
    state?: PlacementFileState;
    sourceMissing?: boolean;
    destinationMissing?: boolean;
};

const props = withDefaults(
    defineProps<{
        files: PlanRow[];
        skipped: SkippedFile[];
        showState?: boolean;
        compact?: boolean;
        error?: LocalizedTextDto | null;
        warning?: LocalizedTextDto | null;
    }>(),
    { showState: false, compact: false, error: null, warning: null }
);

const { t } = useI18n();

const columns = computed<QTableColumn[]>(() => {
    const result: QTableColumn[] = [
        { name: "path", label: t("plan.columnPath"), field: "source", align: "left" },
        { name: "action", label: t("plan.columnAction"), field: "action", align: "left" },
        { name: "length", label: t("plan.columnSize"), field: "length", align: "right" },
    ];
    if (props.showState) {
        result.push({ name: "state", label: t("plan.columnState"), field: "state", align: "left" });
    }
    return result;
});

function stateText(state: PlacementFileState | undefined): string {
    return state ? t(`fileState.${state}`) : "—";
}
</script>
