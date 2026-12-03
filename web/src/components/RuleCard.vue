<template>
    <q-card
        flat
        class="surface rule-card"
        :class="{ 'rule-card--off': !rule.enabled }"
        draggable="true"
        @dragstart="$emit('dragstart')"
        @dragover.prevent
        @drop.prevent="$emit('drop')"
    >
        <q-card-section class="rule-row q-py-sm">
            <q-icon name="sym_o_drag_indicator" class="gt-xs rule-handle text-grey-6" />
            <div class="rule-text">
                <div class="text-weight-medium">{{ rule.name || t("common.untitled") }}</div>
                <div class="text-body2 rule-phrase">{{ phrase }}</div>
            </div>
            <div class="rule-controls">
                <q-toggle
                    :model-value="rule.enabled"
                    :label="rule.enabled ? t('ruleCard.enabled') : t('ruleCard.disabled')"
                    class="rule-toggle"
                    @update:model-value="$emit('toggle', $event)"
                />
                <q-btn
                    flat
                    round
                    dense
                    icon="sym_o_arrow_upward"
                    :aria-label="t('ruleCard.moveUp')"
                    :disable="isFirst"
                    @click="$emit('move', -1)"
                />
                <q-btn
                    flat
                    round
                    dense
                    icon="sym_o_arrow_downward"
                    :aria-label="t('ruleCard.moveDown')"
                    :disable="isLast"
                    @click="$emit('move', 1)"
                />
                <q-btn flat round dense icon="sym_o_more_vert" :aria-label="t('ruleCard.actions')">
                    <q-menu>
                        <q-list dense style="min-width: 140px">
                            <q-item v-close-popup clickable @click="$emit('edit')">
                                <q-item-section>{{ t("ruleCard.edit") }}</q-item-section>
                            </q-item>
                            <q-item v-close-popup clickable @click="$emit('remove')">
                                <q-item-section>{{ t("common.delete") }}</q-item-section>
                            </q-item>
                        </q-list>
                    </q-menu>
                </q-btn>
            </div>
        </q-card-section>
        <q-card-section v-if="problem" class="q-pt-none text-negative text-caption">
            {{ problem }}
        </q-card-section>
    </q-card>
</template>

<script setup lang="ts">
import { computed } from "vue";
import { useI18n } from "vue-i18n";
import type { Category, ClassificationRule } from "@/api/types";
import { describeRule } from "@/utils/describeRule";

const props = defineProps<{
    rule: ClassificationRule;
    categories: Category[];
    isFirst: boolean;
    isLast: boolean;
    problem?: string;
}>();

defineEmits<{
    toggle: [value: boolean];
    move: [direction: -1 | 1];
    edit: [];
    remove: [];
    dragstart: [];
    drop: [];
}>();

const { t } = useI18n();

const phrase = computed(() => describeRule(props.rule, props.categories));
</script>

<style scoped>
.rule-card--off .rule-text {
    opacity: 0.6;
}

.rule-card[draggable="true"] {
    cursor: grab;
}

.rule-row {
    display: grid;
    grid-template-columns: auto minmax(0, 1fr) auto;
    align-items: center;
    gap: 4px 12px;
}

.rule-text {
    min-width: 0;
}

@media (max-width: 599px) {
    .rule-row {
        grid-template-columns: minmax(0, 1fr);
    }
}

.rule-phrase {
    overflow-wrap: anywhere;
}

.rule-controls {
    display: flex;
    align-items: center;
    flex-wrap: nowrap;
    margin-left: auto;
}

.rule-toggle {
    min-width: 132px;
}
</style>
