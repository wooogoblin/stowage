<template>
    <div>
        <q-option-group
            v-model="kind"
            :options="options"
            type="radio"
            :disable="disabled"
            :aria-label="t('cleanup.label')"
        />
        <div v-if="model && model.kind === 'AfterThreshold'" class="row q-col-gutter-md q-mt-xs">
            <div class="col-12 col-sm-6">
                <q-input
                    :model-value="model.seedDays"
                    dense
                    outlined
                    type="number"
                    min="0"
                    :label="t('cleanup.seedDays')"
                    :hint="t('cleanup.notUsed')"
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
                    :label="t('cleanup.ratio')"
                    :hint="t('cleanup.notUsed')"
                    :disable="disabled"
                    @update:model-value="setThreshold('ratio', $event)"
                />
            </div>
        </div>
        <div v-if="model && model.kind !== 'Never'" class="text-caption q-mt-xs">
            {{ t("cleanup.needsAllFiles") }}
        </div>
        <div v-if="error" class="text-negative text-caption q-mt-xs">{{ error }}</div>
    </div>
</template>

<script setup lang="ts">
import { computed } from "vue";
import { useI18n } from "vue-i18n";
import { cleanupKinds, type CleanupKind, type CleanupPolicy } from "@/api/types";

const props = defineProps<{ inheritable?: boolean; disabled?: boolean; error?: string }>();

const model = defineModel<CleanupPolicy | null>({ required: true });

const { t } = useI18n();

const options = computed(() => {
    const list: { label: string; value: CleanupKind | "Inherit" }[] = cleanupKinds.map(key => ({
        label: t(`cleanup.${key}`),
        value: key,
    }));
    if (props.inheritable) {
        list.unshift({ label: t("cleanup.inherit"), value: "Inherit" });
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
