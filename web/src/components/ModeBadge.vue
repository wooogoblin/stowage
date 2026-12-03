<template>
    <q-chip
        clickable
        square
        dense
        :color="text.color"
        :text-color="['warning', 'info'].includes(text.color) ? 'black' : 'white'"
        :label="text.badge"
        :to="{ name: 'settings' }"
        aria-label="Режим работы, перейти в настройки"
    />
</template>

<script setup lang="ts">
import { computed } from "vue";
import type { ProcessingMode } from "@/api/types";
import { modeTexts } from "@/texts/modeTexts";

const props = defineProps<{ mode: ProcessingMode }>();

const text = computed(() => modeTexts[props.mode]);
</script>
