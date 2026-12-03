import { ref } from "vue";
import { defineStore } from "pinia";
import { diagnosticsApi } from "@/api/diagnostics";
import type { CategoryDiagnosticsDto, DiagnosticsDto } from "@/api/types";

export const useDiagnosticsStore = defineStore("diagnostics", () => {
    const diagnostics = ref<DiagnosticsDto | null>(null);
    const loading = ref(false);
    const error = ref<string | null>(null);

    async function load(): Promise<void> {
        loading.value = true;
        try {
            diagnostics.value = await diagnosticsApi.get();
            error.value = null;
        } catch (e) {
            error.value = e instanceof Error ? e.message : "Не удалось выполнить проверки";
        } finally {
            loading.value = false;
        }
    }

    function forCategory(categoryId: string): CategoryDiagnosticsDto | undefined {
        return diagnostics.value?.categories.find(item => item.categoryId === categoryId);
    }

    return { diagnostics, loading, error, load, forCategory };
});
