<template>
    <q-chip
        clickable
        square
        dense
        :color="color"
        :text-color="['warning', 'info'].includes(color) ? 'black' : 'white'"
        :label="t(`mode.${mode}.title`)"
        :to="{ name: 'settings' }"
        :aria-label="t('layout.modeBadge')"
    />
</template>

<script setup lang="ts">
import { computed } from "vue";
import { useI18n } from "vue-i18n";
import type { ProcessingMode } from "@/api/types";
import { modeColors } from "@/texts/colors";

const props = defineProps<{ mode: ProcessingMode }>();

const { t } = useI18n();
const color = computed(() => modeColors[props.mode]);
</script>
