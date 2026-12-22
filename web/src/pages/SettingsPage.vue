<template>
    <q-page class="page-wrap">
        <div v-if="!settings.draft" class="text-grey-7">
            {{
                settings.loadError ? describeError(settings.loadError) : t("common.loadingSettings")
            }}
        </div>
        <template v-else>
            <SaveBar :label="t('common.save')" />
            <ValidationErrorList :errors="unplacedErrors" :title="t('common.saveFailed')" />

            <TransmissionSettingsCard />

            <q-card flat class="surface q-mb-md">
                <q-card-section>
                    <div class="text-h6">{{ t("settings.mode") }}</div>
                    <div class="row q-col-gutter-md q-mt-none">
                        <div v-for="mode in modes" :key="mode" class="col-12 col-md-4">
                            <q-card
                                flat
                                class="mode-card full-height cursor-pointer"
                                :class="{ selected: settings.draft.mode === mode }"
                                tabindex="0"
                                role="radio"
                                :aria-checked="settings.draft.mode === mode"
                                @click="settings.draft.mode = mode"
                                @keydown.enter.space.prevent="settings.draft.mode = mode"
                            >
                                <q-card-section>
                                    <div class="row items-center no-wrap">
                                        <q-icon
                                            :name="
                                                settings.draft.mode === mode
                                                    ? 'sym_o_radio_button_checked'
                                                    : 'sym_o_radio_button_unchecked'
                                            "
                                            color="primary"
                                            class="q-mr-sm"
                                        />
                                        <div class="text-subtitle1">
                                            {{ t(`mode.${mode}.title`) }}
                                        </div>
                                    </div>
                                    <div class="text-body2 q-mt-xs">
                                        {{ t(`mode.${mode}.description`) }}
                                    </div>
                                </q-card-section>
                            </q-card>
                        </div>
                    </div>
                </q-card-section>
            </q-card>

            <q-card flat class="surface q-mb-md form-col">
                <q-card-section class="column q-gutter-y-md">
                    <div>
                        <div class="text-h6">{{ t("settings.downloadsTitle") }}</div>
                        <div class="text-caption">{{ t("settings.downloadsIntro") }}</div>
                    </div>
                    <q-input
                        v-model="settings.draft.pathMapping.transmissionDownloadDir"
                        dense
                        outlined
                        :label="t('settings.transmissionDir')"
                        :hint="t('settings.transmissionDirHint')"
                        :error="!!errorFor(settings.errors, 'pathMapping.transmissionDownloadDir')"
                        :error-message="
                            errorFor(settings.errors, 'pathMapping.transmissionDownloadDir')
                        "
                    />
                    <q-input
                        v-model="settings.draft.pathMapping.librarySourceDir"
                        dense
                        outlined
                        :label="t('settings.libraryDir')"
                        :hint="t('settings.libraryDirHint')"
                        :error="!!errorFor(settings.errors, 'pathMapping.librarySourceDir')"
                        :error-message="errorFor(settings.errors, 'pathMapping.librarySourceDir')"
                    />
                    <div v-if="diagnostics.diagnostics" class="text-caption">
                        <span
                            v-if="
                                diagnostics.diagnostics.source.path !==
                                settings.draft.pathMapping.librarySourceDir
                            "
                            class="text-grey-7"
                        >
                            {{ t("categoryEditor.folderNotChecked") }}
                        </span>
                        <template v-else>
                            <q-icon
                                :name="
                                    diagnostics.diagnostics.source.exists
                                        ? 'sym_o_check_circle'
                                        : 'sym_o_error'
                                "
                                :color="
                                    diagnostics.diagnostics.source.exists ? 'positive' : 'negative'
                                "
                            />
                            {{
                                diagnostics.diagnostics.source.exists
                                    ? t("settings.sourceFound")
                                    : t("settings.sourceNotFound")
                            }}
                        </template>
                    </div>
                </q-card-section>
            </q-card>

            <q-card flat class="surface q-mb-md form-col">
                <q-card-section class="column q-gutter-y-md">
                    <div class="text-h6">{{ t("settings.pollingTitle") }}</div>
                    <q-input
                        v-model.number="settings.draft.pollIntervalSeconds"
                        dense
                        outlined
                        type="number"
                        :label="t('settings.pollInterval')"
                        :hint="t('settings.pollIntervalHint')"
                        :error="!!errorFor(settings.errors, 'pollIntervalSeconds')"
                        :error-message="errorFor(settings.errors, 'pollIntervalSeconds')"
                    />
                    <q-input
                        v-model.number="settings.draft.retentionDays"
                        dense
                        outlined
                        type="number"
                        :label="t('settings.retention')"
                        :hint="t('settings.retentionHint')"
                        :error="!!errorFor(settings.errors, 'retentionDays')"
                        :error-message="errorFor(settings.errors, 'retentionDays')"
                    />
                </q-card-section>
            </q-card>

            <q-card flat class="surface q-mb-md form-col">
                <q-card-section>
                    <div class="text-h6">{{ t("settings.cleanupTitle") }}</div>
                    <div class="text-caption q-mb-sm">{{ t("settings.cleanupIntro") }}</div>
                    <CleanupEditor
                        v-model="settings.draft.defaultCleanup"
                        :error="firstErrorUnder(settings.errors, 'defaultCleanup')"
                    />
                </q-card-section>
            </q-card>

            <q-card flat class="surface q-mb-md">
                <q-card-section>
                    <div class="row items-center q-mb-sm">
                        <div class="col text-h6">{{ t("settings.diagnosticsTitle") }}</div>
                        <q-btn
                            flat
                            no-caps
                            icon="sym_o_refresh"
                            :label="t('settings.recheck')"
                            :loading="diagnostics.loading"
                            @click="diagnostics.load()"
                        />
                    </div>
                    <div v-if="diagnostics.error" class="text-negative q-mb-sm">
                        {{ describeError(diagnostics.error) }}
                    </div>
                    <DiagnosticsList :diagnostics="diagnostics.diagnostics" />
                </q-card-section>
            </q-card>

            <q-card flat class="surface q-mb-md">
                <q-card-section>
                    <div class="text-h6">{{ t("settings.backupTitle") }}</div>
                    <div class="text-caption q-mb-sm">{{ t("settings.backupIntro") }}</div>
                    <div class="row q-gutter-sm items-start">
                        <q-btn
                            outline
                            no-caps
                            icon="sym_o_download"
                            :label="t('settings.download')"
                            type="a"
                            :href="settingsApi.exportUrl"
                            download="stowage-settings.json"
                        />
                        <q-btn
                            outline
                            no-caps
                            icon="sym_o_upload"
                            :label="t('settings.upload')"
                            @click="fileInput?.click()"
                        />
                        <input
                            ref="fileInput"
                            type="file"
                            accept="application/json,.json"
                            class="hidden"
                            :aria-label="t('settings.fileLabel')"
                            @change="importFile"
                        />
                    </div>
                    <ValidationErrorList
                        :errors="importErrors"
                        :title="t('settings.importFailed')"
                        class="q-mt-md"
                    />
                </q-card-section>
            </q-card>
        </template>
    </q-page>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from "vue";
import { useI18n } from "vue-i18n";
import { ApiError } from "@/api/client";
import { settingsApi } from "@/api/settings";
import type { ValidationError } from "@/api/types";
import { processingModes } from "@/api/types";
import CleanupEditor from "@/components/CleanupEditor.vue";
import DiagnosticsList from "@/components/DiagnosticsList.vue";
import SaveBar from "@/components/SaveBar.vue";
import TransmissionSettingsCard from "@/components/TransmissionSettingsCard.vue";
import ValidationErrorList from "@/components/ValidationErrorList.vue";
import { useDiagnosticsStore } from "@/stores/diagnostics";
import { useSettingsStore } from "@/stores/settings";
import { useStatusStore } from "@/stores/status";
import { describeError, errorList } from "@/utils/describeError";
import { errorFor, errorsUnder, firstErrorUnder } from "@/utils/fieldErrors";
import { notifyError, notifySuccess } from "@/utils/notify";

const knownFields = [
    "transmission",
    "pathMapping",
    "pollIntervalSeconds",
    "retentionDays",
    "defaultCleanup",
];

const { t } = useI18n();
const settings = useSettingsStore();
const diagnostics = useDiagnosticsStore();
const status = useStatusStore();
const modes = processingModes;
const fileInput = ref<HTMLInputElement | null>(null);
const importNotJson = ref(false);
const importApiErrors = ref<ValidationError[]>([]);

const importErrors = computed<ValidationError[]>(() => {
    if (!importNotJson.value) {
        return importApiErrors.value;
    }
    const text = t("settings.notJson");
    return [{ field: "", code: "text", args: { text }, message: text }];
});

const unplacedErrors = computed(() =>
    settings.errors.filter(
        error => !knownFields.some(field => errorsUnder([error], field).length > 0)
    )
);

async function importFile(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = "";
    if (!file) {
        return;
    }
    importNotJson.value = false;
    importApiErrors.value = [];
    let parsed: unknown;
    try {
        parsed = JSON.parse(await file.text());
    } catch {
        importNotJson.value = true;
        return;
    }
    try {
        await settingsApi.import(parsed);
        await settings.load();
        await status.refresh();
        void diagnostics.load();
        notifySuccess(t("settings.imported"));
    } catch (e) {
        if (e instanceof ApiError && e.status === 400) {
            importApiErrors.value = errorList(e);
        } else {
            notifyError(e);
        }
    }
}

onMounted(() => void diagnostics.load());
</script>

<style scoped>
.mode-card {
    border: 2px solid rgba(127, 127, 127, 0.3);
    border-radius: 6px;
}

.mode-card.selected {
    border-color: var(--q-primary);
    background: rgba(47, 111, 115, 0.08);
}

.mode-card:focus-visible {
    outline: 2px solid var(--q-primary);
    outline-offset: 2px;
}
</style>
