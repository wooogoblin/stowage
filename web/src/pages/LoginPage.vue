<template>
    <q-layout view="hHh lpR fFf">
        <q-page-container>
            <q-page class="flex flex-center q-pa-md">
                <q-card flat bordered class="login-card">
                    <q-form @submit.prevent="submit">
                        <q-card-section class="row items-start no-wrap">
                            <div class="col">
                                <div class="text-h5 text-primary">Stowage</div>
                                <div class="text-caption">{{ t("login.prompt") }}</div>
                            </div>
                            <LanguageSwitch show-label />
                        </q-card-section>
                        <q-card-section>
                            <q-input
                                v-model="password"
                                outlined
                                autofocus
                                type="password"
                                :label="t('login.password')"
                                autocomplete="current-password"
                                :error="!!error"
                                :error-message="error ?? undefined"
                            />
                        </q-card-section>
                        <q-card-actions class="q-px-md q-pb-md">
                            <q-btn
                                unelevated
                                no-caps
                                type="submit"
                                color="primary"
                                class="full-width"
                                :label="t('login.submit')"
                                :loading="loading"
                                :disable="!password"
                            />
                        </q-card-actions>
                    </q-form>
                </q-card>
            </q-page>
        </q-page-container>
    </q-layout>
</template>

<script setup lang="ts">
import { computed, ref } from "vue";
import { useI18n } from "vue-i18n";
import { useRouter } from "vue-router";
import { ApiError } from "@/api/client";
import LanguageSwitch from "@/components/LanguageSwitch.vue";
import { useAuthStore } from "@/stores/auth";
import { describeError } from "@/utils/describeError";

const { t } = useI18n();
const auth = useAuthStore();
const router = useRouter();
const password = ref("");
const failure = ref<unknown>(null);
const error = computed(() => {
    if (failure.value === null) {
        return null;
    }
    if (failure.value instanceof ApiError && failure.value.status === 401) {
        return t("login.wrongPassword");
    }
    return failure.value instanceof Error ? describeError(failure.value) : t("login.failed");
});
const loading = ref(false);

async function submit(): Promise<void> {
    loading.value = true;
    failure.value = null;
    try {
        await auth.login(password.value);
        await router.push({ name: "placements" });
    } catch (e) {
        failure.value = e;
    } finally {
        loading.value = false;
    }
}
</script>

<style scoped>
.login-card {
    width: 360px;
    max-width: 100%;
}
</style>
