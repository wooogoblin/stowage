<template>
    <q-badge :color="color" :text-color="textColor" class="q-px-sm q-py-xs" :label="label" />
</template>

<script setup lang="ts">
import { computed } from "vue";
import type { PlacementStatus } from "@/api/types";
import { statusColors, statusTexts } from "@/texts/statusTexts";

const props = defineProps<{ status: PlacementStatus }>();

const color = computed(() => statusColors[props.status]);
const label = computed(() => statusTexts[props.status]);
const textColor = computed(() =>
    ["warning", "info", "positive"].includes(color.value) ? "black" : "white"
);
</script>
