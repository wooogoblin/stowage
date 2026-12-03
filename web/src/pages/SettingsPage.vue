<template>
    <q-page class="page-wrap">
        <div v-if="!settings.draft" class="text-grey-7">
            {{ settings.loadError ?? "Загружаю настройки…" }}
        </div>
        <template v-else>
            <SaveBar label="Сохранить" />
            <ValidationErrorList :errors="unplacedErrors" title="Не удалось сохранить" />

            <TransmissionSettingsCard />

            <q-card flat class="surface q-mb-md">
                <q-card-section>
                    <div class="text-h6">Режим</div>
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
                                            {{ modeTexts[mode].title }}
                                        </div>
                                    </div>
                                    <div class="text-body2 q-mt-xs">
                                        {{ modeTexts[mode].description }}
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
                        <div class="text-h6">Папка загрузок</div>
                        <div class="text-caption">
                            Transmission и Stowage видят одну и ту же папку по-разному. Укажите оба
                            пути, чтобы Stowage находил скачанные файлы.
                        </div>
                    </div>
                    <q-input
                        v-model="settings.draft.pathMapping.transmissionDownloadDir"
                        dense
                        outlined
                        label="Как её видит Transmission"
                        hint="Как в настройках Transmission («Download directory»), например /downloads"
                        :error="!!errorFor(settings.errors, 'pathMapping.transmissionDownloadDir')"
                        :error-message="
                            errorFor(settings.errors, 'pathMapping.transmissionDownloadDir')
                        "
                    />
                    <q-input
                        v-model="settings.draft.pathMapping.librarySourceDir"
                        dense
                        outlined
                        label="Где она в библиотеке"
                        hint="Путь от корня библиотеки, например Downloads"
                        :error="!!errorFor(settings.errors, 'pathMapping.librarySourceDir')"
                        :error-message="errorFor(settings.errors, 'pathMapping.librarySourceDir')"
                    />
                    <div v-if="diagnostics.diagnostics" class="text-caption">
                        <q-icon
                            :name="
                                diagnostics.diagnostics.source.exists
                                    ? 'sym_o_check_circle'
                                    : 'sym_o_error'
                            "
                            :color="diagnostics.diagnostics.source.exists ? 'positive' : 'negative'"
                        />
                        {{
                            diagnostics.diagnostics.source.exists
                                ? "Папка загрузок найдена"
                                : "Папка загрузок не найдена: проверьте путь от корня библиотеки"
                        }}
                    </div>
                </q-card-section>
            </q-card>

            <q-card flat class="surface q-mb-md form-col">
                <q-card-section class="column q-gutter-y-md">
                    <div class="text-h6">Опрос и хранение</div>
                    <q-input
                        v-model.number="settings.draft.pollIntervalSeconds"
                        dense
                        outlined
                        type="number"
                        label="Интервал опроса, секунд"
                        hint="От 10 до 3600"
                        :error="!!errorFor(settings.errors, 'pollIntervalSeconds')"
                        :error-message="errorFor(settings.errors, 'pollIntervalSeconds')"
                    />
                    <q-input
                        v-model.number="settings.draft.retentionDays"
                        dense
                        outlined
                        type="number"
                        label="Хранение истории, дней"
                        hint="От 1 до 3650"
                        :error="!!errorFor(settings.errors, 'retentionDays')"
                        :error-message="errorFor(settings.errors, 'retentionDays')"
                    />
                </q-card-section>
            </q-card>

            <q-card flat class="surface q-mb-md form-col">
                <q-card-section>
                    <div class="text-h6">Очистка по умолчанию</div>
                    <div class="text-caption q-mb-sm">
                        Что делать с раздачей в Transmission после раскладки, если у категории нет
                        своих настроек.
                    </div>
                    <CleanupEditor
                        v-model="settings.draft.defaultCleanup"
                        :error="errorsUnder(settings.errors, 'defaultCleanup')[0]?.message"
                    />
                </q-card-section>
            </q-card>

            <q-card flat class="surface q-mb-md">
                <q-card-section>
                    <div class="row items-center q-mb-sm">
                        <div class="col text-h6">Диагностика</div>
                        <q-btn
                            flat
                            no-caps
                            icon="sym_o_refresh"
                            label="Проверить снова"
                            :loading="diagnostics.loading"
                            @click="diagnostics.load()"
                        />
                    </div>
                    <div v-if="diagnostics.error" class="text-negative q-mb-sm">
                        {{ diagnostics.error }}
                    </div>
                    <DiagnosticsList :diagnostics="diagnostics.diagnostics" />
                </q-card-section>
            </q-card>

            <q-card flat class="surface q-mb-md">
                <q-card-section>
                    <div class="text-h6">Резервная копия настроек</div>
                    <div class="text-caption q-mb-sm">
                        Категории, правила и общие параметры одним файлом.
                    </div>
                    <div class="row q-gutter-sm items-start">
                        <q-btn
                            outline
                            no-caps
                            icon="sym_o_download"
                            label="Скачать"
                            type="a"
                            :href="settingsApi.exportUrl"
                            download="stowage-settings.json"
                        />
                        <q-btn
                            outline
                            no-caps
                            icon="sym_o_upload"
                            label="Загрузить"
                            @click="fileInput?.click()"
                        />
                        <input
                            ref="fileInput"
                            type="file"
                            accept="application/json,.json"
                            class="hidden"
                            aria-label="Файл настроек"
                            @change="importFile"
                        />
                    </div>
                    <ValidationErrorList
                        :errors="importErrors"
                        title="Файл не загружен"
                        class="q-mt-md"
                    />
                </q-card-section>
            </q-card>
        </template>
    </q-page>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from "vue";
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
import { modeTexts } from "@/texts/modeTexts";
import { errorFor, errorsUnder } from "@/utils/fieldErrors";
import { notifyError, notifySuccess } from "@/utils/notify";

const knownFields = [
    "transmission",
    "pathMapping",
    "pollIntervalSeconds",
    "retentionDays",
    "defaultCleanup",
];

const settings = useSettingsStore();
const diagnostics = useDiagnosticsStore();
const status = useStatusStore();
const modes = processingModes;
const fileInput = ref<HTMLInputElement | null>(null);
const importErrors = ref<ValidationError[]>([]);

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
    importErrors.value = [];
    let parsed: unknown;
    try {
        parsed = JSON.parse(await file.text());
    } catch {
        importErrors.value = [
            { field: "", message: "Файл не похож на настройки Stowage: это не JSON" },
        ];
        return;
    }
    try {
        await settingsApi.import(parsed);
        await settings.load();
        await status.refresh();
        notifySuccess("Настройки загружены из файла");
    } catch (e) {
        if (e instanceof ApiError && e.status === 400) {
            importErrors.value =
                e.errors.length > 0 ? e.errors : [{ field: "", message: e.message }];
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
