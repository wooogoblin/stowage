<template>
    <q-card flat class="surface">
        <q-card-section>
            <div class="text-subtitle1">{{ t("rulesPreview.title") }}</div>
            <div class="text-caption">{{ t("rulesPreview.intro") }}</div>
        </q-card-section>
        <q-card-section v-if="error" class="text-negative">{{ errorText }}</q-card-section>
        <q-table
            v-else
            flat
            dense
            row-key="torrentName"
            :rows="rows"
            :columns="columns"
            :loading="loading"
            :pagination="{ rowsPerPage: 50 }"
            :rows-per-page-options="[50]"
            :grid="$q.screen.lt.sm"
            :no-data-label="t('rulesPreview.noData')"
        >
            <template #item="cell">
                <div class="col-12 q-px-md q-py-xs">
                    <div class="preview-item q-pa-sm" :class="{ changed: cell.row.changed }">
                        <div class="text-weight-medium wrap-path">{{ cell.row.torrentName }}</div>
                        <div class="text-caption">
                            {{ cell.row.ruleName ?? t("rulesPreview.noRule") }} →
                            {{ cell.row.categoryName }}
                            <span v-if="cell.row.changed" class="text-warning">
                                {{
                                    t("rulesPreview.was", { category: cell.row.savedCategoryName })
                                }}
                            </span>
                        </div>
                    </div>
                </div>
            </template>
            <template #body="cell">
                <q-tr :props="cell" :class="{ changed: cell.row.changed }">
                    <q-td key="torrentName" :props="cell" class="wrap-path">
                        {{ cell.row.torrentName }}
                    </q-td>
                    <q-td key="rule" :props="cell">{{ cell.row.ruleName ?? "—" }}</q-td>
                    <q-td key="category" :props="cell">
                        {{ cell.row.categoryName }}
                        <span v-if="cell.row.changed" class="text-warning">
                            {{ t("rulesPreview.was", { category: cell.row.savedCategoryName }) }}
                        </span>
                    </q-td>
                </q-tr>
            </template>
        </q-table>
    </q-card>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from "vue";
import type { QTableColumn } from "quasar";
import { useI18n } from "vue-i18n";
import { previewApi } from "@/api/preview";
import type { ClassificationRule, RulePreviewDto } from "@/api/types";
import { useSettingsStore } from "@/stores/settings";
import { describeError } from "@/utils/describeError";

const debounceMs = 400;

const props = defineProps<{ rules: ClassificationRule[] }>();

const { t } = useI18n();
const settings = useSettingsStore();
const results = ref<RulePreviewDto[]>([]);
const loading = ref(false);
const error = ref<unknown>(null);
let timer: ReturnType<typeof setTimeout> | null = null;
let controller: AbortController | null = null;

const columns = computed<QTableColumn[]>(() => [
    {
        name: "torrentName",
        label: t("rulesPreview.columnTorrent"),
        field: "torrentName",
        align: "left",
    },
    { name: "rule", label: t("rulesPreview.columnRule"), field: "ruleName", align: "left" },
    {
        name: "category",
        label: t("rulesPreview.columnCategory"),
        field: "categoryName",
        align: "left",
    },
]);

const errorText = computed(() =>
    error.value instanceof Error ? describeError(error.value) : t("rulesPreview.failed")
);

function categoryName(id: string | null): string {
    if (!id) {
        return t("rulesPreview.notDetermined");
    }
    return (
        settings.draft?.categories.find(category => category.id === id)?.name ??
        t("rulesPreview.deleted")
    );
}

const rows = computed(() =>
    results.value.map(item => ({
        torrentName: item.torrentName,
        ruleName: item.draftRuleName,
        categoryName: categoryName(item.draftCategoryId),
        savedCategoryName: categoryName(item.savedCategoryId),
        changed: item.draftCategoryId !== item.savedCategoryId,
    }))
);

async function run(): Promise<void> {
    controller?.abort();
    const current = new AbortController();
    controller = current;
    loading.value = true;
    try {
        results.value = await previewApi.rules(props.rules, current.signal);
        error.value = null;
        loading.value = false;
    } catch (e) {
        if (current.signal.aborted) {
            return;
        }
        error.value = e;
        loading.value = false;
    }
}

function schedule(): void {
    if (timer) {
        clearTimeout(timer);
    }
    timer = setTimeout(() => void run(), debounceMs);
}

watch(() => JSON.stringify(props.rules), schedule, { immediate: true });

onBeforeUnmount(() => {
    if (timer) {
        clearTimeout(timer);
    }
    controller?.abort();
});
</script>

<style scoped>
.changed {
    background: rgba(242, 192, 55, 0.18);
}

.preview-item {
    border-bottom: 1px solid rgba(127, 127, 127, 0.2);
}
</style>
