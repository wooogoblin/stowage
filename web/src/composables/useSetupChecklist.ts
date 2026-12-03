import { computed } from "vue";
import type { RouteLocationRaw } from "vue-router";
import { useDiagnosticsStore } from "@/stores/diagnostics";
import { usePlacementsStore } from "@/stores/placements";
import { useSettingsStore } from "@/stores/settings";
import { useStatusStore } from "@/stores/status";

export interface ChecklistItem {
    key: string;
    label: string;
    done: boolean;
    to: RouteLocationRaw;
}

export function useSetupChecklist() {
    const status = useStatusStore();
    const diagnostics = useDiagnosticsStore();
    const settings = useSettingsStore();
    const placements = usePlacementsStore();

    const items = computed<ChecklistItem[]>(() => {
        const categories = settings.saved?.categories ?? [];
        const categoriesReady =
            categories.length > 0 &&
            categories
                .filter(category => category.destination)
                .every(category => {
                    const info = diagnostics.forCategory(category.id);
                    return (
                        !!info &&
                        info.writable &&
                        (category.action !== "Hardlink" || info.hardlinkSupported)
                    );
                }) &&
            categories.some(category => category.destination);
        const counts = placements.counts;
        return [
            {
                key: "transmission",
                label: settings.saved?.transmission.url
                    ? "Связь с Transmission работает"
                    : "Укажите адрес Transmission",
                done: status.status?.transmission.connected ?? false,
                to: { name: "settings", hash: "#transmission" },
            },
            {
                key: "source",
                label: "Папка загрузок найдена",
                done: diagnostics.diagnostics?.source.exists ?? false,
                to: { name: "settings" },
            },
            {
                key: "categories",
                label: "У категорий указаны папки, хардлинк работает",
                done: categoriesReady,
                to: { name: "categories" },
            },
            {
                key: "plans",
                label: "Посмотрите планы в пробном режиме",
                done: counts.Planned + counts.Done + counts.Applying > 0,
                to: { name: "placements" },
            },
            {
                key: "mode",
                label: "Включите раскладку",
                done: status.status ? status.status.mode !== "DryRun" : false,
                to: { name: "settings" },
            },
        ];
    });

    const allDone = computed(() => items.value.every(item => item.done));

    return { items, allDone };
}
