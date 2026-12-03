<template>
    <q-layout view="hHh lpR fFf">
        <q-page-container>
            <q-page class="flex flex-center q-pa-md">
                <q-card flat bordered class="login-card">
                    <q-form @submit.prevent="submit">
                        <q-card-section>
                            <div class="text-h5 text-primary">Stowage</div>
                            <div class="text-caption">Введите пароль администратора</div>
                        </q-card-section>
                        <q-card-section>
                            <q-input
                                v-model="password"
                                outlined
                                autofocus
                                type="password"
                                label="Пароль"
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
                                label="Войти"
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
import { ref } from "vue";
import { useRouter } from "vue-router";
import { ApiError } from "@/api/client";
import { useAuthStore } from "@/stores/auth";

const auth = useAuthStore();
const router = useRouter();
const password = ref("");
const error = ref<string | null>(null);
const loading = ref(false);

async function submit(): Promise<void> {
    loading.value = true;
    error.value = null;
    try {
        await auth.login(password.value);
        await router.push({ name: "placements" });
    } catch (e) {
        if (e instanceof ApiError && e.status === 401) {
            error.value = "Неверный пароль";
        } else {
            error.value = e instanceof Error ? e.message : "Не удалось войти";
        }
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
