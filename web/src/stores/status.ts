import { computed, ref } from "vue";
import { defineStore } from "pinia";
import { statusApi } from "@/api/status";
import type { StatusDto } from "@/api/types";
import { countForFilter } from "@/utils/placementFilters";
import { notifyError, notifySuccess } from "@/utils/notify";

const pollIntervalMs = 15000;

export const useStatusStore = defineStore("status", () => {
    const status = ref<StatusDto | null>(null);
    const error = ref<string | null>(null);
    let timer: ReturnType<typeof setInterval> | null = null;

    const attentionCount = computed<number>(() =>
        status.value ? countForFilter("attention", status.value.counts, status.value.mode) : 0
    );

    async function refresh(): Promise<void> {
        try {
            status.value = await statusApi.get();
            error.value = null;
        } catch (e) {
            error.value = e instanceof Error ? e.message : "Не удалось получить статус";
        }
    }

    function onVisibilityChange(): void {
        if (document.visibilityState === "visible") {
            void refresh();
        }
    }

    function start(): void {
        stop();
        void refresh();
        timer = setInterval(() => {
            if (document.visibilityState === "visible") {
                void refresh();
            }
        }, pollIntervalMs);
        document.addEventListener("visibilitychange", onVisibilityChange);
    }

    function stop(): void {
        if (timer) {
            clearInterval(timer);
            timer = null;
        }
        document.removeEventListener("visibilitychange", onVisibilityChange);
    }

    async function scanNow(): Promise<void> {
        try {
            await statusApi.scan();
            notifySuccess("Поставлено в очередь: проверка раздач");
            await refresh();
        } catch (e) {
            notifyError(e);
        }
    }

    return { status, error, attentionCount, refresh, start, stop, scanNow };
});
