<template>
    <div>
        <div v-if="!diagnostics" class="text-grey-7">{{ t("diagnostics.notRun") }}</div>
        <template v-else>
            <q-list dense class="q-mb-md">
                <q-item>
                    <q-item-section avatar>
                        <q-icon
                            :name="
                                diagnostics.transmission.ok ? 'sym_o_check_circle' : 'sym_o_error'
                            "
                            :color="diagnostics.transmission.ok ? 'positive' : 'negative'"
                        />
                    </q-item-section>
                    <q-item-section>
                        <q-item-label>Transmission</q-item-label>
                        <q-item-label caption>{{
                            localize(diagnostics.transmission.text)
                        }}</q-item-label>
                    </q-item-section>
                </q-item>
                <q-item>
                    <q-item-section avatar>
                        <q-icon
                            :name="diagnostics.source.exists ? 'sym_o_check_circle' : 'sym_o_error'"
                            :color="diagnostics.source.exists ? 'positive' : 'negative'"
                        />
                    </q-item-section>
                    <q-item-section>
                        <q-item-label
                            >{{ t("diagnostics.sourceFolder") }}
                            <span class="mono">{{ diagnostics.source.path }}</span></q-item-label
                        >
                        <q-item-label caption>
                            {{
                                diagnostics.source.exists
                                    ? t("diagnostics.folderFound")
                                    : t("diagnostics.folderNotFound")
                            }}
                        </q-item-label>
                    </q-item-section>
                </q-item>
            </q-list>
            <q-list v-if="$q.screen.lt.sm" dense separator class="surface">
                <q-item v-for="item in diagnostics.categories" :key="item.categoryId">
                    <q-item-section>
                        <q-item-label>{{ categoryName(item.categoryId) }}</q-item-label>
                        <q-item-label caption class="mono wrap-path">
                            {{ item.destination || t("diagnostics.notSet") }}
                        </q-item-label>
                        <q-item-label class="row q-gutter-x-md text-caption">
                            <span
                                ><q-icon v-bind="mark(item.exists)" />
                                {{ t("diagnostics.exists") }}</span
                            >
                            <span
                                ><q-icon v-bind="mark(item.writable)" />
                                {{ t("diagnostics.writable") }}</span
                            >
                            <span
                                ><q-icon v-bind="mark(item.hardlinkSupported)" />
                                {{ t("diagnostics.hardlink") }}</span
                            >
                        </q-item-label>
                        <q-item-label v-if="item.message" caption class="text-negative">
                            {{ localize(item.message) }}
                        </q-item-label>
                    </q-item-section>
                </q-item>
            </q-list>
            <q-markup-table v-else flat dense class="surface">
                <thead>
                    <tr>
                        <th class="text-left">{{ t("diagnostics.columnCategory") }}</th>
                        <th class="text-left">{{ t("diagnostics.columnFolder") }}</th>
                        <th>{{ t("diagnostics.exists") }}</th>
                        <th>{{ t("diagnostics.writable") }}</th>
                        <th>{{ t("diagnostics.hardlink") }}</th>
                        <th class="text-left">{{ t("diagnostics.columnNote") }}</th>
                    </tr>
                </thead>
                <tbody>
                    <tr v-for="item in diagnostics.categories" :key="item.categoryId">
                        <td>{{ categoryName(item.categoryId) }}</td>
                        <td class="mono">{{ item.destination || t("diagnostics.notSet") }}</td>
                        <td class="text-center">
                            <q-icon v-bind="mark(item.exists)" />
                        </td>
                        <td class="text-center">
                            <q-icon v-bind="mark(item.writable)" />
                        </td>
                        <td class="text-center">
                            <q-icon v-bind="mark(item.hardlinkSupported)" />
                        </td>
                        <td class="wrap-path">{{ item.message ? localize(item.message) : "" }}</td>
                    </tr>
                </tbody>
            </q-markup-table>
        </template>
    </div>
</template>

<script setup lang="ts">
import { useI18n } from "vue-i18n";
import type { DiagnosticsDto } from "@/api/types";
import { localize } from "@/i18n";
import { useSettingsStore } from "@/stores/settings";

defineProps<{ diagnostics: DiagnosticsDto | null }>();

const { t } = useI18n();
const settings = useSettingsStore();

function categoryName(id: string): string {
    return settings.saved?.categories.find(category => category.id === id)?.name ?? id;
}

function mark(ok: boolean): { name: string; color: string; "aria-label": string } {
    return ok
        ? { name: "sym_o_check_circle", color: "positive", "aria-label": t("diagnostics.yes") }
        : { name: "sym_o_cancel", color: "negative", "aria-label": t("diagnostics.no") };
}
</script>
