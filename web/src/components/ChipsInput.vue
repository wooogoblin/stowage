<template>
    <div>
        <q-input
            v-model="text"
            dense
            outlined
            :label="label"
            :hint="hint"
            :error="!!error"
            :error-message="error"
            @keydown.enter.prevent="add"
            @blur="add"
        >
            <template #append>
                <q-btn
                    flat
                    round
                    dense
                    icon="sym_o_add"
                    :aria-label="t('chips.add', { label })"
                    @click="add"
                />
            </template>
        </q-input>
        <div class="q-mt-xs">
            <q-chip
                v-for="(item, index) in model"
                :key="item"
                removable
                dense
                @remove="remove(index)"
            >
                {{ item }}
            </q-chip>
        </div>
    </div>
</template>

<script setup lang="ts">
import { ref } from "vue";
import { useI18n } from "vue-i18n";

defineProps<{ label: string; hint?: string; error?: string }>();

const model = defineModel<string[]>({ required: true });
const { t } = useI18n();
const text = ref("");

function add(): void {
    const value = text.value.trim();
    if (value && !model.value.includes(value)) {
        model.value = [...model.value, value];
    }
    text.value = "";
}

function remove(index: number): void {
    model.value = model.value.filter((_, i) => i !== index);
}
</script>
