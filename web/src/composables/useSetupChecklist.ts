import { computed } from "vue";
import { useI18n } from "vue-i18n";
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
    const { t } = useI18n();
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
                    ? t("setup.transmissionWorks")
                    : t("setup.transmissionUrl"),
                done: status.status?.transmission.connected ?? false,
                to: { name: "settings", hash: "#transmission" },
            },
            {
                key: "source",
                label: t("setup.source"),
                done: diagnostics.diagnostics?.source.exists ?? false,
                to: { name: "settings" },
            },
            {
                key: "categories",
                label: t("setup.categories"),
                done: categoriesReady,
                to: { name: "categories" },
            },
            {
                key: "plans",
                label: t("setup.plans"),
                done: counts.Planned + counts.Done + counts.Applying > 0,
                to: { name: "placements" },
            },
            {
                key: "mode",
                label: t("setup.mode"),
                done: status.status ? status.status.mode !== "DryRun" : false,
                to: { name: "settings" },
            },
        ];
    });

    const allDone = computed(() => items.value.every(item => item.done));

    return { items, allDone };
}
