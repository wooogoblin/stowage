<template>
    <q-banner v-if="settings.conflict" rounded class="bg-warning text-black q-mb-md">
        Настройки изменились в другой вкладке. Обновить?
        <template #action>
            <q-btn flat label="Обновить" @click="settings.load()" />
        </template>
    </q-banner>
    <q-slide-transition>
        <div v-show="settings.isDirty" class="save-bar surface q-pa-sm q-mb-md row items-center">
            <div class="col">Есть несохранённые изменения</div>
            <q-btn flat no-caps label="Отменить" class="q-mr-sm" @click="settings.reset()" />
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
import { useSettingsStore } from "@/stores/settings";
import { useStatusStore } from "@/stores/status";
import { notifyError, notifySuccess } from "@/utils/notify";

defineProps<{ label: string }>();

const settings = useSettingsStore();
const status = useStatusStore();

async function save(): Promise<void> {
    try {
        if (await settings.save()) {
            notifySuccess("Настройки сохранены");
            await status.refresh();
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
