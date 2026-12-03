<template>
    <q-badge :color="color" :text-color="textColor" class="q-px-sm q-py-xs" :label="label" />
</template>

<script setup lang="ts">
import { computed } from "vue";
import { useI18n } from "vue-i18n";
import type { PlacementStatus } from "@/api/types";
import { statusColors } from "@/texts/colors";

const props = defineProps<{ status: PlacementStatus }>();

const { t } = useI18n();
const color = computed(() => statusColors[props.status]);
const label = computed(() => t(`status.${props.status}`));
const textColor = computed(() =>
    ["warning", "info", "positive"].includes(color.value) ? "black" : "white"
);
</script>
