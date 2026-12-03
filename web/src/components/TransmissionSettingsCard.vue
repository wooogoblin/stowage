<template>
    <q-card id="transmission" flat class="surface q-mb-md form-col transmission-card">
        <q-card-section v-if="connection" class="column q-gutter-y-md">
            <div>
                <div class="text-h6">Transmission</div>
                <div class="text-caption">{{ t("transmission.intro") }}</div>
            </div>
            <q-input
                v-model="connection.url"
                dense
                outlined
                :label="t('transmission.url')"
                placeholder="http://192.168.1.10:9091"
                :hint="t('transmission.urlHint')"
                autocomplete="off"
                :error="!!errorFor(fieldErrors, 'transmission.url')"
                :error-message="errorFor(fieldErrors, 'transmission.url')"
            />
            <q-input
                v-model="connection.user"
                dense
                outlined
                :label="t('transmission.user')"
                autocomplete="off"
                :error="!!errorFor(fieldErrors, 'transmission.user')"
                :error-message="errorFor(fieldErrors, 'transmission.user')"
            />
            <div>
                <q-input
                    v-model="password"
                    dense
                    outlined
                    type="password"
                    :label="t('transmission.password')"
                    autocomplete="new-password"
                    :hint="passwordHint"
                />
                <q-btn
                    v-if="passwordSaved && connection.password === null"
                    flat
                    no-caps
                    dense
                    class="q-mt-sm"
                    icon="sym_o_delete"
                    :label="t('transmission.deletePassword')"
                    @click="connection.password = ''"
                />
                <q-btn
                    v-else-if="passwordSaved && connection.password === ''"
                    flat
                    no-caps
                    dense
                    class="q-mt-sm"
                    icon="sym_o_undo"
                    :label="t('transmission.keepPassword')"
                    @click="connection.password = null"
                />
            </div>
            <div>
                <q-btn
                    outline
                    no-caps
                    icon="sym_o_lan"
                    :label="t('transmission.test')"
                    :loading="testing"
                    @click="test"
                />
                <div
                    v-if="result"
                    class="test-result q-mt-sm row no-wrap items-start"
                    :class="result.ok ? 'test-result--ok' : 'text-negative'"
                >
                    <q-icon
                        :name="result.ok ? 'sym_o_check_circle' : 'sym_o_error'"
                        size="20px"
                        class="q-mr-xs"
                    />
                    <span role="status">{{ localize(result.text) }}</span>
                </div>
            </div>
            <div class="text-caption">{{ t("transmission.dockerHint") }}</div>
        </q-card-section>
    </q-card>
</template>

<script setup lang="ts">
import { computed, ref, watch } from "vue";
import { useI18n } from "vue-i18n";
import { ApiError } from "@/api/client";
import { settingsApi } from "@/api/settings";
import type { TransmissionDiagnosticsDto, ValidationError } from "@/api/types";
import { localize } from "@/i18n";
import { useSettingsStore } from "@/stores/settings";
import { errorList } from "@/utils/describeError";
import { errorFor } from "@/utils/fieldErrors";
import { notifyError } from "@/utils/notify";

const { t } = useI18n();
const settings = useSettingsStore();
const testing = ref(false);
const result = ref<TransmissionDiagnosticsDto | null>(null);
const testErrors = ref<ValidationError[]>([]);

const connection = computed(() => settings.draft?.transmission);
const passwordSaved = computed(() => settings.saved?.transmission.password === null);
const fieldErrors = computed(() => [...testErrors.value, ...settings.errors]);

const password = computed<string>({
    get: () => connection.value?.password ?? "",
    set: value => {
        if (connection.value) {
            connection.value.password = value === "" && passwordSaved.value ? null : value;
        }
    },
});

const passwordHint = computed(() => {
    if (!passwordSaved.value || connection.value?.password) {
        return undefined;
    }
    return connection.value?.password === ""
        ? t("transmission.passwordWillBeDeleted")
        : t("transmission.passwordSaved");
});

watch(
    connection,
    () => {
        result.value = null;
        testErrors.value = [];
    },
    { deep: true }
);

async function test(): Promise<void> {
    if (!connection.value) {
        return;
    }
    testing.value = true;
    result.value = null;
    testErrors.value = [];
    try {
        result.value = await settingsApi.testTransmission({ ...connection.value });
    } catch (e) {
        if (e instanceof ApiError && e.status === 400) {
            testErrors.value = errorList(e, "transmission.url");
        } else {
            notifyError(e);
        }
    } finally {
        testing.value = false;
    }
}
</script>

<style>
.transmission-card .test-result {
    overflow-wrap: anywhere;
}

.transmission-card .test-result--ok {
    color: #1b7a34;
}

.body--dark .transmission-card .test-result--ok {
    color: #7ad99a;
}
</style>
