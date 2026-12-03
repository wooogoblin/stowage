<template>
    <q-btn
        flat
        no-caps
        dense
        icon="sym_o_translate"
        :round="!showLabel"
        :label="showLabel ? localeNames[locale] : undefined"
        :aria-label="t('language.label')"
    >
        <q-menu>
            <q-list dense class="language-menu">
                <q-item
                    v-for="item in locales"
                    :key="item"
                    v-close-popup
                    clickable
                    :active="item === locale"
                    active-class="nav-active"
                    :lang="item"
                    @click="setLocale(item)"
                >
                    <q-item-section>{{ localeNames[item] }}</q-item-section>
                </q-item>
            </q-list>
        </q-menu>
    </q-btn>
</template>

<script setup lang="ts">
import { computed } from "vue";
import { useI18n } from "vue-i18n";
import { localeNames, locales, setLocale, type Locale } from "@/i18n";

defineProps<{ showLabel?: boolean }>();

const { t, locale: current } = useI18n();
const locale = computed(() => current.value as Locale);
</script>

<style scoped>
.language-menu {
    min-width: 140px;
}
</style>
