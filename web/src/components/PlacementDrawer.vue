<template>
    <div v-if="placements.detailLoading && !detail" class="q-pa-md text-grey-7">
        {{ t("drawer.loading") }}
    </div>
    <div v-else-if="placements.detailMissing" class="q-pa-md row items-start no-wrap">
        <div class="col" role="status">{{ t("drawer.planRemoved") }}</div>
        <q-btn
            flat
            round
            dense
            icon="sym_o_close"
            :aria-label="t('drawer.close')"
            @click="$emit('close')"
        />
    </div>
    <div v-else-if="detail" class="column no-wrap full-height">
        <div class="q-pa-md row items-start no-wrap">
            <div class="col">
                <div class="text-h6 wrap-path">{{ detail.torrentName }}</div>
                <div class="q-mt-xs">
                    <StatusBadge :status="detail.status" />
                    <q-badge v-if="detail.queuedCommand" outline color="primary" class="q-ml-xs">
                        {{
                            t("drawer.queued", {
                                command: t(`command.${detail.queuedCommand}.label`),
                            })
                        }}
                    </q-badge>
                </div>
            </div>
            <q-btn
                flat
                round
                dense
                icon="sym_o_close"
                :aria-label="t('drawer.close')"
                @click="$emit('close')"
            />
        </div>
        <div class="q-px-md q-pb-sm">
            <div class="text-body2">{{ localize(detail.reason) }}</div>
            <div v-if="detail.status === 'Planned'" class="text-caption q-mt-xs">
                {{ t(`fileAction.${detail.action}.title`) }}
                <span v-if="cleanupText"> · {{ t("cleanup.label") }} · {{ cleanupText }}</span>
            </div>
            <div v-if="detail.torrentPresent === false" class="text-caption q-mt-xs">
                {{ t("drawer.torrentRemoved") }}
            </div>
            <div v-if="detail.destinationRoot" class="text-caption mono wrap-path q-mt-xs">
                {{ detail.destinationRoot }}
            </div>
            <q-banner
                v-if="detail.error && !sameText(detail.error, detail.reason)"
                dense
                rounded
                class="bg-negative text-white q-mt-sm"
            >
                {{ localize(detail.error) }}
            </q-banner>
            <q-banner
                v-if="detail.rollbackError"
                dense
                rounded
                class="bg-warning text-black q-mt-sm"
            >
                {{
                    t("drawer.rollbackUnavailable", {
                        reason: localize(detail.rollbackError),
                    })
                }}
            </q-banner>
        </div>
        <div class="q-px-md q-pb-md">
            <div class="row q-gutter-sm">
                <q-btn
                    v-for="kind in buttonActions"
                    :key="kind"
                    unelevated
                    no-caps
                    :color="
                        kind === 'Approve'
                            ? 'primary'
                            : kind === 'Rollback'
                              ? 'negative'
                              : undefined
                    "
                    :outline="kind !== 'Approve'"
                    :label="t(`command.${kind}.label`)"
                    @click="run(kind)"
                />
            </div>
            <div v-if="canAssign" class="q-mt-md">
                <q-select
                    v-model="chosenCategoryId"
                    dense
                    outlined
                    emit-value
                    map-options
                    :label="t('drawer.category')"
                    :options="categoryOptions"
                />
                <q-btn
                    unelevated
                    no-caps
                    color="primary"
                    class="q-mt-sm"
                    :label="t('drawer.chooseCategory')"
                    :disable="!chosenCategoryId || chosenCategoryId === detail.categoryId"
                    @click="assign"
                />
            </div>
        </div>
        <q-tabs v-model="tab" dense align="left" active-color="primary">
            <q-tab name="plan" no-caps :label="t('drawer.tabPlan')" />
            <q-tab name="history" no-caps :label="t('drawer.tabHistory')" />
        </q-tabs>
        <q-separator />
        <q-tab-panels v-model="tab" animated class="col bg-transparent">
            <q-tab-panel name="plan">
                <div
                    v-if="chosenCategoryId && chosenCategoryId !== detail.categoryId"
                    class="q-mb-sm"
                >
                    <div class="text-caption q-mb-xs">
                        {{ t("drawer.previewFor", { category: chosenCategoryName }) }}
                    </div>
                    <div v-if="previewLoading" class="text-grey-7">
                        {{ t("common.buildingPlan") }}
                    </div>
                    <div v-else-if="previewError" class="text-negative">
                        {{ previewErrorText }}
                    </div>
                    <PlanTable
                        v-else-if="preview?.plan"
                        :files="preview.plan.files"
                        :skipped="preview.plan.skippedFiles"
                        :error="preview.plan.error"
                    />
                    <div v-else class="text-grey-7">{{ t("drawer.noPlan") }}</div>
                </div>
                <PlanTable v-else show-state :files="detail.files" :skipped="detail.skippedFiles" />
            </q-tab-panel>
            <q-tab-panel name="history">
                <div v-if="detail.journal.length === 0" class="text-grey-7">
                    {{ t("drawer.noHistory") }}
                </div>
                <q-list v-else dense separator>
                    <q-item v-for="entry in detail.journal" :key="entry.id">
                        <q-item-section side top>
                            <q-badge
                                :color="journalLevelColors[entry.level]"
                                :text-color="entry.level === 'Error' ? 'white' : 'black'"
                                :label="t(`journalLevel.${entry.level}`)"
                            />
                        </q-item-section>
                        <q-item-section>
                            <q-item-label class="wrap-path">{{
                                localize(entry.message)
                            }}</q-item-label>
                            <q-item-label caption class="tabular">{{
                                formatDateTime(entry.time)
                            }}</q-item-label>
                        </q-item-section>
                    </q-item>
                </q-list>
            </q-tab-panel>
        </q-tab-panels>
    </div>
</template>

<script setup lang="ts">
import { computed, ref, watch } from "vue";
import { Dialog } from "quasar";
import { useI18n } from "vue-i18n";
import { ApiError } from "@/api/client";
import { previewApi } from "@/api/preview";
import type { PlacementCommandKind, PreviewResultDto } from "@/api/types";
import { localize, sameText } from "@/i18n";
import { usePlacementsStore } from "@/stores/placements";
import { useSettingsStore } from "@/stores/settings";
import { journalLevelColors } from "@/texts/colors";
import { describeError } from "@/utils/describeError";
import { formatDateTime } from "@/utils/formatDateTime";
import PlanTable from "./PlanTable.vue";
import StatusBadge from "./StatusBadge.vue";

defineEmits<{ close: [] }>();

const { t } = useI18n();
const placements = usePlacementsStore();
const settings = useSettingsStore();
const tab = ref("plan");
const chosenCategoryId = ref<string | null>(null);
const preview = ref<PreviewResultDto | null>(null);
const previewLoading = ref(false);
const previewError = ref<unknown>(null);
let controller: AbortController | null = null;

const previewErrorText = computed(() =>
    previewError.value instanceof ApiError
        ? describeError(previewError.value)
        : t("common.planFailed")
);

const detail = computed(() => placements.detail);
const cleanupText = computed(() => {
    if (detail.value?.action === "Move") {
        return t("cleanup.Immediately");
    }
    const policy = detail.value?.plannedCleanup;
    if (!policy) {
        return null;
    }
    if (policy.kind !== "AfterThreshold") {
        return t(`cleanup.${policy.kind}`);
    }
    const days =
        policy.seedDays && policy.seedDays > 0
            ? t("cleanup.daysValue", { count: policy.seedDays })
            : "";
    const ratio =
        policy.ratio && policy.ratio > 0 ? t("cleanup.ratioValue", { value: policy.ratio }) : "";
    return days && ratio
        ? t("cleanup.either", { days, ratio })
        : days || ratio || t("cleanup.Never");
});
const canAssign = computed(() => !!detail.value?.availableActions.includes("AssignCategory"));
const buttonActions = computed(
    () => detail.value?.availableActions.filter(kind => kind !== "AssignCategory") ?? []
);
const categoryOptions = computed(
    () =>
        settings.saved?.categories.map(category => ({
            label: category.name,
            value: category.id,
        })) ?? []
);
const chosenCategoryName = computed(
    () => categoryOptions.value.find(option => option.value === chosenCategoryId.value)?.label ?? ""
);

watch(
    () => detail.value?.id,
    () => {
        chosenCategoryId.value = null;
        preview.value = null;
        tab.value = "plan";
    }
);

watch(chosenCategoryId, async categoryId => {
    controller?.abort();
    preview.value = null;
    previewError.value = null;
    if (!categoryId || !detail.value || categoryId === detail.value.categoryId) {
        return;
    }
    const current = new AbortController();
    controller = current;
    previewLoading.value = true;
    try {
        preview.value = await previewApi.preview(
            { placementId: detail.value.id, categoryId },
            current.signal
        );
        previewLoading.value = false;
    } catch (e) {
        if (current.signal.aborted) {
            return;
        }
        previewError.value = e;
        previewLoading.value = false;
    }
});

async function assign(): Promise<void> {
    if (!detail.value || !chosenCategoryId.value) {
        return;
    }
    if (await placements.sendCommand(detail.value.id, "AssignCategory", chosenCategoryId.value)) {
        chosenCategoryId.value = null;
    }
}

function run(kind: PlacementCommandKind): void {
    const current = detail.value;
    if (!current) {
        return;
    }
    if (kind === "Rollback") {
        const count = current.files.filter(
            file => file.state === "Installed" || file.state === "Staged"
        ).length;
        Dialog.create({
            color: "primary",
            title: t("drawer.rollbackTitle"),
            message: t("drawer.rollbackMessage", { files: t("common.files", count) }),
            cancel: { label: t("common.cancel"), flat: true, noCaps: true },
            ok: { label: t("drawer.rollbackOk"), color: "negative", noCaps: true },
            persistent: true,
        }).onOk(() => void placements.sendCommand(current.id, kind));
        return;
    }
    void placements.sendCommand(current.id, kind, undefined, current.planVersion ?? undefined);
}
</script>
