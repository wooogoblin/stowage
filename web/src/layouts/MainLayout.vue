<template>
    <q-layout view="hHh Lpr fFf" :style="{ '--stowage-header-height': headerHeight + 'px' }">
        <q-header elevated class="bg-primary text-white">
            <q-toolbar>
                <q-btn
                    flat
                    round
                    dense
                    icon="sym_o_menu"
                    :aria-label="t('layout.openMenu')"
                    class="lt-md"
                    @click="menuOpen = !menuOpen"
                />
                <q-toolbar-title class="text-weight-bold">Stowage</q-toolbar-title>
                <ModeBadge v-if="status.status" :mode="status.status.mode" class="gt-xs" />
                <span class="q-mx-sm row items-center no-wrap">
                    <q-icon
                        name="sym_o_circle"
                        size="14px"
                        :color="connection.color"
                        :aria-label="connection.label"
                    />
                    <q-tooltip>{{ connection.tooltip }}</q-tooltip>
                </span>
                <span class="gt-sm tabular q-mr-md">{{
                    t("layout.lastScan", { time: lastScan })
                }}</span>
                <q-btn
                    flat
                    no-caps
                    dense
                    icon="sym_o_refresh"
                    :label="t('layout.scanNow')"
                    class="gt-xs"
                    @click="status.scanNow()"
                />
                <q-btn
                    flat
                    round
                    dense
                    icon="sym_o_refresh"
                    :aria-label="t('layout.scanNow')"
                    class="lt-sm"
                    @click="status.scanNow()"
                />
                <LanguageSwitch />
                <q-btn
                    flat
                    round
                    dense
                    icon="sym_o_logout"
                    :aria-label="t('layout.logout')"
                    @click="logout"
                />
            </q-toolbar>
            <q-banner v-if="status.error" dense class="bg-negative text-white" role="alert">
                {{ describeError(status.error) }}. {{ t("layout.staleData") }}
            </q-banner>
            <q-banner
                v-else-if="transmissionError"
                dense
                class="bg-negative text-white"
                role="alert"
            >
                {{ transmissionError }}
                <router-link
                    :to="{ name: 'settings', hash: '#transmission' }"
                    class="text-white text-weight-medium"
                >
                    {{ t("layout.openSettings") }}
                </router-link>
            </q-banner>
            <q-banner v-if="status.status?.mode === 'DryRun'" dense class="bg-warning text-black">
                {{ t("layout.dryRunBanner") }}
                <router-link :to="{ name: 'settings' }" class="text-black text-weight-medium">
                    {{ t("layout.enablePlacing") }}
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
                            <q-tooltip>{{ t("layout.needsAttention") }}</q-tooltip>
                        </q-badge>
                    </q-item-section>
                    <q-item-section v-else-if="item.dirty" side>
                        <q-icon
                            name="sym_o_circle"
                            size="10px"
                            color="warning"
                            :aria-label="t('layout.unsaved')"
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
import { useI18n } from "vue-i18n";
import { useRouter } from "vue-router";
import { healthApi } from "@/api/health";
import LanguageSwitch from "@/components/LanguageSwitch.vue";
import ModeBadge from "@/components/ModeBadge.vue";
import { localize } from "@/i18n";
import { useAuthStore } from "@/stores/auth";
import { useSettingsStore } from "@/stores/settings";
import { useStatusStore } from "@/stores/status";
import { describeError } from "@/utils/describeError";
import { formatRelativeTime } from "@/utils/formatRelativeTime";

const status = useStatusStore();
const settings = useSettingsStore();
const auth = useAuthStore();
const router = useRouter();
const $q = useQuasar();
const { t } = useI18n();
const menuBreakpoint = 1000;
const menuOpen = ref(false);
const headerHeight = ref(50);
const version = ref<string | null>(null);
const now = ref(new Date());
let clock: ReturnType<typeof setInterval> | null = null;

const connection = computed(() => {
    if (status.error) {
        const message = describeError(status.error);
        return { color: "negative", label: message, tooltip: message };
    }
    const transmission = status.status?.transmission;
    if (transmission?.connected) {
        return {
            color: "positive",
            label: t("layout.connected"),
            tooltip: t("layout.connectedVersion", {
                version: transmission.version ?? t("layout.versionUnknown"),
            }),
        };
    }
    if (transmission?.error) {
        return {
            color: "negative",
            label: t("layout.unavailable"),
            tooltip: localize(transmission.error),
        };
    }
    return { color: "grey-5", label: t("layout.notChecked"), tooltip: t("layout.notChecked") };
});
const transmissionError = computed(() => {
    const transmission = status.status?.transmission;
    if (
        !transmission?.error ||
        transmission.connected ||
        transmission.error.code === "transmissionUrlNotSet"
    ) {
        return null;
    }
    return localize(transmission.error);
});
const lastScan = computed(() => formatRelativeTime(status.status?.lastScanAt ?? null, now.value));

const navItems = computed(() => [
    {
        name: "placements",
        label: t("nav.placements"),
        icon: "sym_o_inventory_2",
        badge: status.attentionCount > 0 ? status.attentionCount : null,
        dirty: false,
    },
    {
        name: "categories",
        label: t("nav.categories"),
        icon: "sym_o_folder_copy",
        badge: null,
        dirty: settings.isDirty,
    },
    {
        name: "rules",
        label: t("nav.rules"),
        icon: "sym_o_rule",
        badge: null,
        dirty: settings.isDirty,
    },
    {
        name: "journal",
        label: t("nav.journal"),
        icon: "sym_o_history",
        badge: null,
        dirty: false,
    },
    {
        name: "settings",
        label: t("nav.settings"),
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
