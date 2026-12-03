import { ref } from "vue";
import { defineStore } from "pinia";
import { authApi } from "@/api/auth";
import { ApiError, onUnauthorized } from "@/api/client";

export type AuthState = "unknown" | "authenticated" | "anonymous";

export const useAuthStore = defineStore("auth", () => {
    const state = ref<AuthState>("unknown");

    async function check(): Promise<void> {
        try {
            await authApi.me();
            state.value = "authenticated";
        } catch (error) {
            if (error instanceof ApiError && error.status === 401) {
                state.value = "anonymous";
                return;
            }
            throw error;
        }
    }

    async function login(password: string): Promise<void> {
        await authApi.login(password);
        state.value = "authenticated";
    }

    async function logout(): Promise<void> {
        await authApi.logout();
        state.value = "anonymous";
    }

    function bindUnauthorized(navigateToLogin: () => void): () => void {
        return onUnauthorized(() => {
            state.value = "anonymous";
            navigateToLogin();
        });
    }

    return { state, check, login, logout, bindUnauthorized };
});
