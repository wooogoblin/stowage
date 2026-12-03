import { computed, ref } from "vue";
import { defineStore } from "pinia";
import { ApiError } from "@/api/client";
import { settingsApi } from "@/api/settings";
import type { StowageSettings, ValidationError } from "@/api/types";

function clone(settings: StowageSettings): StowageSettings {
    return JSON.parse(JSON.stringify(settings)) as StowageSettings;
}

export const useSettingsStore = defineStore("settings", () => {
    const saved = ref<StowageSettings | null>(null);
    const draft = ref<StowageSettings | null>(null);
    const errors = ref<ValidationError[]>([]);
    const conflict = ref(false);
    const saving = ref(false);
    const loadError = ref<string | null>(null);

    const isDirty = computed<boolean>(
        () => !!saved.value && JSON.stringify(saved.value) !== JSON.stringify(draft.value)
    );

    function apply(settings: StowageSettings): void {
        saved.value = settings;
        draft.value = clone(settings);
        errors.value = [];
        conflict.value = false;
    }

    async function load(): Promise<void> {
        try {
            apply(await settingsApi.get());
            loadError.value = null;
        } catch (e) {
            loadError.value = e instanceof Error ? e.message : "Не удалось загрузить настройки";
        }
    }

    function reset(): void {
        if (saved.value) {
            apply(saved.value);
        }
    }

    async function save(): Promise<boolean> {
        if (!draft.value) {
            return false;
        }
        saving.value = true;
        errors.value = [];
        try {
            apply(await settingsApi.put(draft.value));
            return true;
        } catch (e) {
            if (e instanceof ApiError && e.conflict) {
                conflict.value = true;
            } else if (e instanceof ApiError && e.status === 400) {
                errors.value = e.errors.length > 0 ? e.errors : [{ field: "", message: e.message }];
            } else {
                throw e;
            }
            return false;
        } finally {
            saving.value = false;
        }
    }

    return { saved, draft, errors, conflict, saving, loadError, isDirty, load, reset, save };
});
