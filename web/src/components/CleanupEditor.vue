<template>
    <div>
        <q-option-group
            v-model="kind"
            :options="options"
            type="radio"
            :disable="disabled"
            aria-label="Очистка"
        />
        <div v-if="model && model.kind === 'AfterThreshold'" class="row q-col-gutter-md q-mt-xs">
            <div class="col-12 col-sm-6">
                <q-input
                    :model-value="model.seedDays"
                    dense
                    outlined
                    type="number"
                    min="0"
                    label="Дней раздачи"
                    hint="Пусто — не учитывать"
                    :disable="disabled"
                    @update:model-value="setThreshold('seedDays', $event)"
                />
            </div>
            <div class="col-12 col-sm-6">
                <q-input
                    :model-value="model.ratio"
                    dense
                    outlined
                    type="number"
                    min="0"
                    step="0.1"
                    label="Ратио"
                    hint="Пусто — не учитывать"
                    :disable="disabled"
                    @update:model-value="setThreshold('ratio', $event)"
                />
            </div>
        </div>
        <div v-if="error" class="text-negative text-caption q-mt-xs">{{ error }}</div>
    </div>
</template>

<script setup lang="ts">
import { computed } from "vue";
import type { CleanupKind, CleanupPolicy } from "@/api/types";
import { cleanupTexts } from "@/texts/cleanupTexts";

const props = defineProps<{ inheritable?: boolean; disabled?: boolean; error?: string }>();

const model = defineModel<CleanupPolicy | null>({ required: true });

const options = computed(() => {
    const list: { label: string; value: CleanupKind | "Inherit" }[] = (
        Object.keys(cleanupTexts) as CleanupKind[]
    ).map(key => ({ label: cleanupTexts[key], value: key }));
    if (props.inheritable) {
        list.unshift({ label: "Как в общих настройках", value: "Inherit" });
    }
    return list;
});

const kind = computed<CleanupKind | "Inherit">({
    get: () => model.value?.kind ?? "Inherit",
    set: value => {
        if (value === "Inherit") {
            model.value = null;
        } else if (value === "AfterThreshold") {
            model.value = {
                kind: value,
                seedDays: model.value?.seedDays ?? 14,
                ratio: model.value?.ratio ?? 1,
            };
        } else {
            model.value = { kind: value, seedDays: null, ratio: null };
        }
    },
});

function setThreshold(field: "seedDays" | "ratio", value: string | number | null): void {
    if (!model.value) {
        return;
    }
    const parsed = value === null || value === "" ? null : Number(value);
    model.value = { ...model.value, [field]: parsed };
}
</script>
