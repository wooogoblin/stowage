<template>
    <q-card flat class="surface q-mb-md">
        <q-card-section>
            <div class="text-h6">{{ t("setup.title") }}</div>
            <div class="text-caption">{{ t("setup.intro") }}</div>
        </q-card-section>
        <q-list>
            <q-item v-for="item in items" :key="item.key" clickable :to="item.to">
                <q-item-section avatar>
                    <q-icon
                        :name="item.done ? 'sym_o_check_circle' : 'sym_o_radio_button_unchecked'"
                        :color="item.done ? 'positive' : 'grey-6'"
                    />
                </q-item-section>
                <q-item-section :class="{ 'text-grey-7': item.done }">{{
                    item.label
                }}</q-item-section>
                <q-item-section side>
                    <q-icon name="sym_o_chevron_right" />
                </q-item-section>
            </q-item>
        </q-list>
    </q-card>
</template>

<script setup lang="ts">
import { useI18n } from "vue-i18n";
import { useSetupChecklist } from "@/composables/useSetupChecklist";

const { t } = useI18n();
const { items } = useSetupChecklist();
</script>
