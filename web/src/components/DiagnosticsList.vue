<template>
    <div>
        <div v-if="!diagnostics" class="text-grey-7">Проверки ещё не выполнялись</div>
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
                        <q-item-label caption>{{ diagnostics.transmission.message }}</q-item-label>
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
                            >Папка загрузок:
                            <span class="mono">{{ diagnostics.source.path }}</span></q-item-label
                        >
                        <q-item-label caption>
                            {{
                                diagnostics.source.exists
                                    ? "Папка найдена"
                                    : "Папка не найдена: проверьте путь от корня библиотеки в настройках"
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
                            {{ item.destination || "не указана" }}
                        </q-item-label>
                        <q-item-label class="row q-gutter-x-md text-caption">
                            <span><q-icon v-bind="mark(item.exists)" /> Есть</span>
                            <span><q-icon v-bind="mark(item.writable)" /> Запись</span>
                            <span><q-icon v-bind="mark(item.hardlinkSupported)" /> Хардлинк</span>
                        </q-item-label>
                        <q-item-label v-if="item.message" caption class="text-negative">
                            {{ item.message }}
                        </q-item-label>
                    </q-item-section>
                </q-item>
            </q-list>
            <q-markup-table v-else flat dense class="surface">
                <thead>
                    <tr>
                        <th class="text-left">Категория</th>
                        <th class="text-left">Папка</th>
                        <th>Есть</th>
                        <th>Запись</th>
                        <th>Хардлинк</th>
                        <th class="text-left">Замечание</th>
                    </tr>
                </thead>
                <tbody>
                    <tr v-for="item in diagnostics.categories" :key="item.categoryId">
                        <td>{{ categoryName(item.categoryId) }}</td>
                        <td class="mono">{{ item.destination || "не указана" }}</td>
                        <td class="text-center">
                            <q-icon v-bind="mark(item.exists)" />
                        </td>
                        <td class="text-center">
                            <q-icon v-bind="mark(item.writable)" />
                        </td>
                        <td class="text-center">
                            <q-icon v-bind="mark(item.hardlinkSupported)" />
                        </td>
                        <td class="wrap-path">{{ item.message ?? "" }}</td>
                    </tr>
                </tbody>
            </q-markup-table>
        </template>
    </div>
</template>

<script setup lang="ts">
import type { DiagnosticsDto } from "@/api/types";
import { useSettingsStore } from "@/stores/settings";

defineProps<{ diagnostics: DiagnosticsDto | null }>();

const settings = useSettingsStore();

function categoryName(id: string): string {
    return settings.saved?.categories.find(category => category.id === id)?.name ?? id;
}

function mark(ok: boolean): { name: string; color: string; "aria-label": string } {
    return ok
        ? { name: "sym_o_check_circle", color: "positive", "aria-label": "Да" }
        : { name: "sym_o_cancel", color: "negative", "aria-label": "Нет" };
}
</script>
