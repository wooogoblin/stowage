<template>
    <q-page class="page-wrap">
        <div v-if="!settings.draft" class="text-grey-7">
            {{
                settings.loadError ? describeError(settings.loadError) : t("common.loadingSettings")
            }}
        </div>
        <template v-else>
            <SaveBar :label="t('rules.save')" />
            <ValidationErrorList :errors="settings.errors" :title="t('common.saveFailed')" />
            <div class="row items-center q-mb-sm">
                <div class="col text-caption">{{ t("rules.order") }}</div>
                <q-btn
                    unelevated
                    no-caps
                    color="primary"
                    icon="sym_o_add"
                    :label="t('rules.add')"
                    @click="addRule"
                />
            </div>
            <div class="rules-list q-mb-lg">
                <RuleCard
                    v-for="(rule, index) in settings.draft.rules"
                    :key="rule.id"
                    :rule="rule"
                    :categories="settings.draft.categories"
                    :is-first="index === 0"
                    :is-last="index === settings.draft.rules.length - 1"
                    :problem="firstErrorUnder(settings.errors, `rules[${index}]`)"
                    @toggle="rule.enabled = $event"
                    @move="move(index, $event)"
                    @edit="edit(index)"
                    @remove="confirmRemove(index)"
                    @dragstart="dragIndex = index"
                    @drop="dropOn(index)"
                />
                <div v-if="settings.draft.rules.length === 0" class="text-grey-7">
                    {{ t("rules.empty") }}
                </div>
            </div>
            <RulesPreviewPanel :rules="settings.draft.rules" />
        </template>
        <RuleEditorDialog
            v-if="editing"
            v-model="dialogOpen"
            :rule="editing.rule"
            :is-new="editing.index === null"
            :categories="settings.draft?.categories ?? []"
            :errors="editingErrors"
            @apply="applyRule"
        />
    </q-page>
</template>

<script setup lang="ts">
import { computed, nextTick, ref } from "vue";
import { Dialog } from "quasar";
import { useI18n } from "vue-i18n";
import type { ClassificationRule } from "@/api/types";
import RuleCard from "@/components/RuleCard.vue";
import RuleEditorDialog from "@/components/RuleEditorDialog.vue";
import RulesPreviewPanel from "@/components/RulesPreviewPanel.vue";
import SaveBar from "@/components/SaveBar.vue";
import ValidationErrorList from "@/components/ValidationErrorList.vue";
import { useSettingsStore } from "@/stores/settings";
import { describeError } from "@/utils/describeError";
import { errorsUnder, firstErrorUnder, stripPrefix } from "@/utils/fieldErrors";
import { newGuid } from "@/utils/guid";

const { t } = useI18n();
const settings = useSettingsStore();
const dialogOpen = ref(false);
const editing = ref<{ index: number | null; rule: ClassificationRule } | null>(null);
const dragIndex = ref<number | null>(null);

const editingErrors = computed(() => {
    if (!editing.value || editing.value.index === null) {
        return [];
    }
    const prefix = `rules[${editing.value.index}]`;
    return errorsUnder(settings.errors, prefix).map(error => stripPrefix(error, prefix));
});

async function openDialog(index: number | null, rule: ClassificationRule): Promise<void> {
    editing.value = { index, rule };
    await nextTick();
    dialogOpen.value = true;
}

function addRule(): void {
    void openDialog(null, {
        id: newGuid(),
        name: "",
        enabled: true,
        categoryId: settings.draft?.categories[0]?.id ?? "",
        labels: [],
        trackerDomain: "",
        namePattern: "",
        extensions: [],
        minExtensionSharePercent: 80,
        maxMatchingFiles: null,
    });
}

function edit(index: number): void {
    const rule = settings.draft?.rules[index];
    if (rule) {
        void openDialog(index, rule);
    }
}

function applyRule(rule: ClassificationRule): void {
    if (!settings.draft || !editing.value) {
        return;
    }
    if (editing.value.index === null) {
        settings.draft.rules.push(rule);
    } else {
        settings.draft.rules[editing.value.index] = rule;
    }
}

function move(index: number, direction: -1 | 1): void {
    if (!settings.draft) {
        return;
    }
    const rules = settings.draft.rules;
    const target = index + direction;
    if (target < 0 || target >= rules.length) {
        return;
    }
    [rules[index], rules[target]] = [rules[target], rules[index]];
}

function dropOn(index: number): void {
    if (!settings.draft || dragIndex.value === null || dragIndex.value === index) {
        return;
    }
    const [moved] = settings.draft.rules.splice(dragIndex.value, 1);
    settings.draft.rules.splice(index, 0, moved);
    dragIndex.value = null;
}

function confirmRemove(index: number): void {
    const rule = settings.draft?.rules[index];
    if (!rule) {
        return;
    }
    Dialog.create({
        color: "primary",
        title: t("rules.deleteTitle"),
        message: t("rules.deleteMessage", { rule: rule.name }),
        cancel: { label: t("common.cancel"), flat: true, noCaps: true },
        ok: { label: t("common.delete"), color: "negative", noCaps: true },
        persistent: true,
    }).onOk(() => settings.draft?.rules.splice(index, 1));
}
</script>

<style scoped>
.rules-list {
    display: grid;
    gap: 8px;
}
</style>
