<template>
    <q-banner v-if="settings.conflict" rounded class="bg-warning text-black q-mb-md">
        {{ t("saveBar.conflict") }}
        <template #action>
            <q-btn flat :label="t('saveBar.reload')" @click="settings.load()" />
        </template>
    </q-banner>
    <q-slide-transition>
        <div v-show="settings.isDirty" class="save-bar surface q-pa-sm q-mb-md row items-center">
            <div class="col">{{ t("saveBar.unsaved") }}</div>
            <q-btn
                flat
                no-caps
                :label="t('saveBar.discard')"
                class="q-mr-sm"
                @click="settings.reset()"
            />
            <q-btn
                unelevated
                no-caps
                color="primary"
                :label="label"
                :loading="settings.saving"
                @click="save"
            />
        </div>
    </q-slide-transition>
</template>

<script setup lang="ts">
import { useI18n } from "vue-i18n";
import { useDiagnosticsStore } from "@/stores/diagnostics";
import { useSettingsStore } from "@/stores/settings";
import { useStatusStore } from "@/stores/status";
import { notifyError, notifySuccess } from "@/utils/notify";

defineProps<{ label: string }>();

const { t } = useI18n();
const settings = useSettingsStore();
const status = useStatusStore();
const diagnostics = useDiagnosticsStore();

async function save(): Promise<void> {
    try {
        if (await settings.save()) {
            notifySuccess(t("saveBar.saved"));
            await status.refresh();
            void diagnostics.load();
        }
    } catch (e) {
        notifyError(e);
    }
}
</script>

<style scoped>
.save-bar {
    position: sticky;
    top: var(--stowage-header-height, 50px);
    z-index: 5;
    background: var(--q-primary-lighter, rgba(47, 111, 115, 0.12));
    backdrop-filter: blur(6px);
}
</style>
