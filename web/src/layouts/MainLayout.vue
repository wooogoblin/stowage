<template>
    <q-layout view="hHh Lpr fFf" :style="{ '--stowage-header-height': headerHeight + 'px' }">
        <q-header elevated class="bg-primary text-white">
            <q-toolbar>
                <q-btn
                    flat
                    round
                    dense
                    icon="sym_o_menu"
                    aria-label="Открыть меню"
                    class="lt-md"
                    @click="menuOpen = !menuOpen"
                />
                <q-toolbar-title class="text-weight-bold">Stowage</q-toolbar-title>
                <ModeBadge v-if="status.status" :mode="status.status.mode" class="gt-xs" />
                <span class="q-mx-sm row items-center no-wrap">
                    <q-icon
                        name="sym_o_circle"
                        size="14px"
                        :color="connected ? 'positive' : 'negative'"
                        :aria-label="
                            connected ? 'Transmission подключён' : 'Transmission недоступен'
                        "
                    />
                    <q-tooltip>{{ connectionTooltip }}</q-tooltip>
                </span>
                <span class="gt-sm tabular q-mr-md">Последняя проверка: {{ lastScan }}</span>
                <q-btn
                    flat
                    no-caps
                    dense
                    icon="sym_o_refresh"
                    label="Проверить сейчас"
                    class="gt-xs"
                    @click="status.scanNow()"
                />
                <q-btn
                    flat
                    round
                    dense
                    icon="sym_o_refresh"
                    aria-label="Проверить сейчас"
                    class="lt-sm"
                    @click="status.scanNow()"
                />
                <q-btn flat round dense icon="sym_o_logout" aria-label="Выйти" @click="logout" />
            </q-toolbar>
            <q-banner v-if="status.status?.mode === 'DryRun'" dense class="bg-warning text-black">
                Пробный режим: Stowage только строит планы и ничего не меняет на диске.
                <router-link :to="{ name: 'settings' }" class="text-black text-weight-medium">
                    Включить раскладку →
                </router-link>
            </q-banner>
            <q-resize-observer @resize="size => (headerHeight = size.height)" />
        </q-header>

        <q-drawer
            v-model="menuOpen"
            show-if-above
            :width="220"
            :breakpoint="menuBreakpoint"
            bordered
        >
            <q-list padding>
                <q-item
                    v-for="item in navItems"
                    :key="item.name"
                    clickable
                    :to="{ name: item.name }"
                    active-class="nav-active"
                    @click="closeMenuOnNarrowScreen"
                >
                    <q-item-section avatar>
                        <q-icon :name="item.icon" />
                    </q-item-section>
                    <q-item-section>{{ item.label }}</q-item-section>
                    <q-item-section v-if="item.badge" side>
                        <q-badge color="warning" text-color="black" :label="item.badge">
                            <q-tooltip>Нужно внимание</q-tooltip>
                        </q-badge>
                    </q-item-section>
                    <q-item-section v-else-if="item.dirty" side>
                        <q-icon
                            name="sym_o_circle"
                            size="10px"
                            color="warning"
                            aria-label="Есть несохранённые изменения"
                        />
                    </q-item-section>
                </q-item>
            </q-list>
            <div v-if="version" class="app-version text-caption q-px-md q-pb-sm">
                Stowage {{ version }}
            </div>
        </q-drawer>

        <q-page-container>
            <router-view />
        </q-page-container>
    </q-layout>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from "vue";
import { useQuasar } from "quasar";
import { useRouter } from "vue-router";
import { healthApi } from "@/api/health";
import ModeBadge from "@/components/ModeBadge.vue";
import { useAuthStore } from "@/stores/auth";
import { useSettingsStore } from "@/stores/settings";
import { useStatusStore } from "@/stores/status";
import { formatRelativeTime } from "@/utils/formatRelativeTime";

const status = useStatusStore();
const settings = useSettingsStore();
const auth = useAuthStore();
const router = useRouter();
const $q = useQuasar();
const menuBreakpoint = 1000;
const menuOpen = ref(false);
const headerHeight = ref(50);
const version = ref<string | null>(null);
const now = ref(new Date());
let clock: ReturnType<typeof setInterval> | null = null;

const connected = computed(() => status.status?.transmission.connected ?? false);
const connectionTooltip = computed(() => {
    const transmission = status.status?.transmission;
    if (!transmission) {
        return "Связь с Transmission ещё не проверена";
    }
    return transmission.connected
        ? `Transmission подключён, версия ${transmission.version ?? "неизвестна"}`
        : (transmission.error ?? "Transmission недоступен");
});
const lastScan = computed(() => formatRelativeTime(status.status?.lastScanAt ?? null, now.value));

const navItems = computed(() => [
    {
        name: "placements",
        label: "Раздачи",
        icon: "sym_o_inventory_2",
        badge: status.attentionCount > 0 ? status.attentionCount : null,
        dirty: false,
    },
    {
        name: "categories",
        label: "Категории",
        icon: "sym_o_folder_copy",
        badge: null,
        dirty: settings.isDirty,
    },
    {
        name: "rules",
        label: "Правила",
        icon: "sym_o_rule",
        badge: null,
        dirty: settings.isDirty,
    },
    {
        name: "journal",
        label: "Журнал",
        icon: "sym_o_history",
        badge: null,
        dirty: false,
    },
    {
        name: "settings",
        label: "Настройки",
        icon: "sym_o_settings",
        badge: null,
        dirty: settings.isDirty,
    },
]);

function closeMenuOnNarrowScreen(): void {
    if ($q.screen.width < menuBreakpoint) {
        menuOpen.value = false;
    }
}

async function logout(): Promise<void> {
    await auth.logout();
    await router.push({ name: "login" });
}

function warnAboutUnsavedSettings(event: BeforeUnloadEvent): void {
    if (settings.isDirty) {
        event.preventDefault();
    }
}

onMounted(() => {
    status.start();
    void settings.load();
    clock = setInterval(() => (now.value = new Date()), 30000);
    window.addEventListener("beforeunload", warnAboutUnsavedSettings);
    healthApi
        .get()
        .then(health => (version.value = health.version))
        .catch(() => (version.value = null));
});

onBeforeUnmount(() => {
    window.removeEventListener("beforeunload", warnAboutUnsavedSettings);
    status.stop();
    if (clock) {
        clearInterval(clock);
    }
});
</script>
