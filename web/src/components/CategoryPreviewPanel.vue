<template>
    <q-card flat class="surface">
        <q-card-section>
            <div class="text-subtitle1">{{ t("categoryPreview.title") }}</div>
            <q-btn-toggle
                v-model="source"
                no-caps
                dense
                unelevated
                toggle-color="primary"
                class="q-my-sm"
                :options="[
                    { label: t('categoryPreview.torrent'), value: 'placement' },
                    { label: t('categoryPreview.fileName'), value: 'file' },
                ]"
            />
            <q-select
                v-if="source === 'placement'"
                v-model="placementId"
                dense
                outlined
                emit-value
                map-options
                :label="t('categoryPreview.torrentFromList')"
                :options="placementOptions"
            />
            <q-input
                v-else
                v-model="fileName"
                dense
                outlined
                :label="t('categoryPreview.fileName')"
                :hint="t('categoryPreview.fileNameHint')"
            />
        </q-card-section>
        <q-card-section v-if="loading" class="text-caption text-grey-7">
            {{ t("common.buildingPlan") }}
        </q-card-section>
        <q-card-section v-else-if="requestError" class="text-negative">
            {{ requestErrorText }}
        </q-card-section>
        <q-card-section v-else-if="plan">
            <PlanTable
                compact
                :files="plan.files"
                :skipped="plan.skippedFiles"
                :error="plan.error"
                :warning="plan.warning"
            />
        </q-card-section>
        <q-card-section v-else class="text-caption text-grey-7">
            {{ t("categoryPreview.empty") }}
        </q-card-section>
    </q-card>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from "vue";
import { useI18n } from "vue-i18n";
import { ApiError } from "@/api/client";
import { previewApi } from "@/api/preview";
import type { Category, PlacementPlan, PreviewRequest } from "@/api/types";
import { usePlacementsStore } from "@/stores/placements";
import { describeError } from "@/utils/describeError";
import PlanTable from "./PlanTable.vue";

const debounceMs = 400;

const props = defineProps<{ category: Category }>();

const { t } = useI18n();
const placements = usePlacementsStore();
const source = ref<"placement" | "file">("placement");
const placementId = ref<string | null>(null);
const fileName = ref("");
const plan = ref<PlacementPlan | null>(null);
const loading = ref(false);
const requestError = ref<unknown>(null);
let timer: ReturnType<typeof setTimeout> | null = null;
let controller: AbortController | null = null;

const requestErrorText = computed(() =>
    requestError.value instanceof ApiError
        ? describeError(requestError.value)
        : t("common.planFailed")
);

const placementOptions = computed(() =>
    placements.items.map(item => ({ label: item.torrentName, value: item.id }))
);

function buildRequest(): PreviewRequest | null {
    if (source.value === "placement" && placementId.value) {
        return { placementId: placementId.value, draftCategory: props.category };
    }
    if (source.value === "file" && fileName.value.trim()) {
        return { fileName: fileName.value.trim(), draftCategory: props.category };
    }
    return null;
}

async function run(): Promise<void> {
    controller?.abort();
    const request = buildRequest();
    if (!request) {
        plan.value = null;
        loading.value = false;
        return;
    }
    const current = new AbortController();
    controller = current;
    loading.value = true;
    try {
        const result = await previewApi.preview(request, current.signal);
        plan.value = result.plan;
        requestError.value = null;
        loading.value = false;
    } catch (e) {
        if (current.signal.aborted) {
            return;
        }
        plan.value = null;
        requestError.value = e;
        loading.value = false;
    }
}

function schedule(): void {
    if (timer) {
        clearTimeout(timer);
    }
    timer = setTimeout(() => void run(), debounceMs);
}

watch(() => JSON.stringify(props.category), schedule);
watch([source, placementId, fileName], schedule);

onMounted(() => {
    if (!placements.loaded) {
        void placements.refresh();
    }
});

onBeforeUnmount(() => {
    if (timer) {
        clearTimeout(timer);
    }
    controller?.abort();
});
</script>
