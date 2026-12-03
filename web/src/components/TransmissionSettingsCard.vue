<template>
    <q-card id="transmission" flat class="surface q-mb-md form-col transmission-card">
        <q-card-section v-if="connection" class="column q-gutter-y-md">
            <div>
                <div class="text-h6">Transmission</div>
                <div class="text-caption">Откуда Stowage берёт список раздач.</div>
            </div>
            <q-input
                v-model="connection.url"
                dense
                outlined
                label="Адрес"
                placeholder="http://192.168.1.10:9091"
                hint="Адрес веб-интерфейса Transmission. Путь /transmission/rpc можно не указывать."
                autocomplete="off"
                :error="!!errorFor(fieldErrors, 'transmission.url')"
                :error-message="errorFor(fieldErrors, 'transmission.url')"
            />
            <q-input
                v-model="connection.user"
                dense
                outlined
                label="Логин"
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
                    label="Пароль"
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
                    label="Удалить пароль"
                    @click="connection.password = ''"
                />
                <q-btn
                    v-else-if="passwordSaved && connection.password === ''"
                    flat
                    no-caps
                    dense
                    class="q-mt-sm"
                    icon="sym_o_undo"
                    label="Не удалять пароль"
                    @click="connection.password = null"
                />
            </div>
            <div>
                <q-btn
                    outline
                    no-caps
                    icon="sym_o_lan"
                    label="Проверить подключение"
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
                    <span role="status">{{
                        result.ok ? `Подключено, Transmission ${result.message}` : result.message
                    }}</span>
                </div>
            </div>
            <div class="text-caption">
                Если Transmission в той же сети Docker — укажите имя контейнера, например
                http://transmission:9091, иначе IP сервера
            </div>
        </q-card-section>
    </q-card>
</template>

<script setup lang="ts">
import { computed, ref, watch } from "vue";
import { ApiError } from "@/api/client";
import { settingsApi } from "@/api/settings";
import type { TransmissionDiagnosticsDto, ValidationError } from "@/api/types";
import { useSettingsStore } from "@/stores/settings";
import { errorFor } from "@/utils/fieldErrors";
import { notifyError } from "@/utils/notify";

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
        ? "Пароль будет удалён при сохранении"
        : "Пароль сохранён. Оставьте пустым, чтобы не менять";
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
            testErrors.value =
                e.errors.length > 0
                    ? e.errors
                    : [{ field: "transmission.url", message: e.message }];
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
