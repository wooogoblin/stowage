<template>
    <div class="column q-gutter-y-md">
        <q-card flat class="surface">
            <q-card-section>
                <div class="text-subtitle1">{{ t("categoryEditor.name") }}</div>
                <q-input
                    v-model="category.name"
                    dense
                    outlined
                    :label="t('categoryEditor.nameLabel')"
                    :error="!!errorFor(errors, 'name')"
                    :error-message="errorFor(errors, 'name')"
                />
            </q-card-section>
        </q-card>

        <q-card flat class="surface">
            <q-card-section>
                <div class="text-subtitle1">{{ t("categoryEditor.destination") }}</div>
                <q-input
                    v-model="category.destination"
                    dense
                    outlined
                    :label="t('categoryEditor.destinationLabel')"
                    :hint="t('categoryEditor.destinationHint')"
                    :error="!!errorFor(errors, 'destination')"
                    :error-message="errorFor(errors, 'destination')"
                />
                <div class="text-caption q-mt-sm" :class="diagnosticsClass">
                    {{ diagnosticsText }}
                </div>
            </q-card-section>
        </q-card>

        <q-card flat class="surface">
            <q-card-section>
                <div class="text-subtitle1">{{ t("categoryEditor.structure") }}</div>
                <q-list>
                    <q-item
                        v-for="layout in layouts"
                        :key="layout"
                        v-ripple
                        tag="label"
                        class="q-px-none"
                    >
                        <q-item-section side top>
                            <q-radio
                                v-model="category.layout"
                                :val="layout"
                                :aria-label="t(`layoutKind.${layout}.title`)"
                            />
                        </q-item-section>
                        <q-item-section>
                            <q-item-label>{{ t(`layoutKind.${layout}.title`) }}</q-item-label>
                            <q-item-label caption class="wrap-path">
                                {{ t(`layoutKind.${layout}.example`) }}
                            </q-item-label>
                        </q-item-section>
                    </q-item>
                </q-list>
                <div v-if="category.layout === 'Template'" class="q-mt-sm template-block">
                    <div class="text-caption q-mb-xs">
                        {{ t("categoryEditor.startFromExample") }}
                    </div>
                    <div class="row q-gutter-xs q-mb-md">
                        <q-btn
                            v-for="preset in templatePresets"
                            :key="preset.key"
                            outline
                            dense
                            no-caps
                            color="primary"
                            :label="t(`templatePreset.${preset.key}`)"
                            @click="applyPreset(preset.fields)"
                        />
                    </div>
                    <q-input
                        v-model="category.namePattern"
                        dense
                        outlined
                        :label="t('categoryEditor.namePattern')"
                        input-class="mono"
                        :hint="t('categoryEditor.namePatternHint')"
                        :error="!!errorFor(errors, 'namePattern')"
                        :error-message="errorFor(errors, 'namePattern')"
                    />
                    <q-input
                        v-model="category.template"
                        dense
                        outlined
                        class="q-mt-md"
                        :label="t('categoryEditor.template')"
                        :error="!!errorFor(errors, 'template')"
                        :error-message="errorFor(errors, 'template')"
                    />
                    <div class="q-mt-xs">
                        <q-chip
                            v-for="item in builtInChips"
                            :key="item.token"
                            clickable
                            dense
                            :aria-label="t('categoryEditor.insert', { token: item.token })"
                            @click="category.template += item.token"
                        >
                            {{ item.token }}
                            <q-tooltip>{{ t(`templateToken.${item.key}`) }}</q-tooltip>
                        </q-chip>
                        <q-chip
                            v-for="name in groupNames"
                            :key="name"
                            clickable
                            dense
                            color="teal-8"
                            text-color="white"
                            :aria-label="t('categoryEditor.insert', { token: groupToken(name) })"
                            @click="category.template += groupToken(name)"
                        >
                            {{ groupToken(name) }}
                            <q-tooltip>{{ t("categoryEditor.groupTooltip") }}</q-tooltip>
                        </q-chip>
                    </div>
                    <ul class="text-caption q-pl-md q-my-xs">
                        <li v-for="item in templateTokens" :key="item.token">
                            <span class="mono">{{ item.token }}</span> —
                            {{ t(`templateToken.${item.key}`) }}
                        </li>
                        <li>{{ t("templateToken.customNote") }}</li>
                    </ul>
                    <q-toggle
                        v-model="category.matchEachFile"
                        class="q-mt-sm"
                        :label="t('categoryEditor.matchEachFile')"
                    />
                    <q-toggle
                        v-model="category.keepSubfolders"
                        :label="t('categoryEditor.keepSubfolders')"
                    />
                    <div class="text-caption q-mt-sm">{{ t("categoryEditor.ifMismatch") }}</div>
                    <q-list>
                        <q-item
                            v-for="policy in mismatchPolicies"
                            :key="policy"
                            v-ripple
                            tag="label"
                            class="q-px-none"
                        >
                            <q-item-section side top>
                                <q-radio
                                    v-model="category.nameMismatchPolicy"
                                    :val="policy"
                                    :aria-label="t(`nameMismatch.${policy}`)"
                                />
                            </q-item-section>
                            <q-item-section>
                                <q-item-label>{{ t(`nameMismatch.${policy}`) }}</q-item-label>
                            </q-item-section>
                        </q-item>
                    </q-list>
                </div>
            </q-card-section>
        </q-card>

        <q-card flat class="surface">
            <q-card-section>
                <div class="text-subtitle1">{{ t("categoryEditor.action") }}</div>
                <q-list>
                    <q-item
                        v-for="action in actions"
                        :key="action"
                        v-ripple
                        tag="label"
                        class="q-px-none"
                    >
                        <q-item-section side top>
                            <q-radio
                                v-model="category.action"
                                :val="action"
                                :aria-label="t(`fileAction.${action}.title`)"
                            />
                        </q-item-section>
                        <q-item-section>
                            <q-item-label>{{ t(`fileAction.${action}.title`) }}</q-item-label>
                            <q-item-label caption>{{
                                t(`fileAction.${action}.description`)
                            }}</q-item-label>
                        </q-item-section>
                    </q-item>
                </q-list>
                <q-banner
                    v-if="category.action === 'Move'"
                    dense
                    rounded
                    class="bg-warning text-black q-mt-sm"
                >
                    {{ t("categoryEditor.moveWarning") }}
                </q-banner>
                <q-select
                    v-model="category.collisionPolicy"
                    dense
                    outlined
                    emit-value
                    map-options
                    class="q-mt-md"
                    :label="t('categoryEditor.collision')"
                    :options="collisionOptions"
                />
            </q-card-section>
        </q-card>

        <q-card flat class="surface">
            <q-card-section>
                <div class="text-subtitle1">{{ t("categoryEditor.filters") }}</div>
                <ChipsInput
                    v-model="category.includeExtensions"
                    :label="t('categoryEditor.extensions')"
                    :hint="t('categoryEditor.extensionsHint')"
                />
                <q-toggle v-model="category.skipExtras" :label="t('categoryEditor.skipExtras')" />
                <q-input
                    v-model.number="category.minFileSizeMiB"
                    dense
                    outlined
                    type="number"
                    min="0"
                    :label="t('categoryEditor.minSize')"
                    :error="!!errorFor(errors, 'minFileSizeMiB')"
                    :error-message="errorFor(errors, 'minFileSizeMiB')"
                />
            </q-card-section>
        </q-card>

        <q-card flat class="surface">
            <q-card-section>
                <div class="text-subtitle1">{{ t("categoryEditor.cleanup") }}</div>
                <div v-if="category.action === 'Move'" class="text-caption q-mb-sm">
                    {{ t("categoryEditor.moveNoCleanup") }}
                </div>
                <CleanupEditor
                    v-model="category.cleanup"
                    inheritable
                    :disabled="category.action === 'Move'"
                    :error="cleanupError"
                />
            </q-card-section>
        </q-card>
    </div>
</template>

<script setup lang="ts">
import { computed } from "vue";
import { useI18n } from "vue-i18n";
import type { Category, CategoryDiagnosticsDto, ValidationError } from "@/api/types";
import { categoryLayouts, collisionPolicies, fileActions, nameMismatchPolicies } from "@/api/types";
import { localize } from "@/i18n";
import { templatePresets, type TemplateFields } from "@/texts/templatePresets";
import { templateTokens } from "@/texts/templateTokens";
import { errorFor, firstErrorUnder } from "@/utils/fieldErrors";
import { folderState, type FolderState } from "@/utils/folderCheck";
import { extractGroupNames } from "@/utils/namePatternGroups";
import ChipsInput from "./ChipsInput.vue";
import CleanupEditor from "./CleanupEditor.vue";

const props = defineProps<{
    errors: ValidationError[];
    diagnostics?: CategoryDiagnosticsDto;
}>();

const category = defineModel<Category>({ required: true });

const { t } = useI18n();

const layouts = categoryLayouts;
const actions = fileActions;
const mismatchPolicies = nameMismatchPolicies;
const collisionOptions = computed(() =>
    collisionPolicies.map(value => ({ label: t(`collision.${value}`), value }))
);

const groupNames = computed(() => extractGroupNames(category.value.namePattern));

const builtInChips = computed(() =>
    templateTokens.filter(item => !groupNames.value.includes(item.token.slice(1, -1)))
);

function groupToken(name: string): string {
    return `{${name}}`;
}

function applyPreset(fields: TemplateFields): void {
    Object.assign(category.value, fields);
}

const cleanupError = computed(() => firstErrorUnder(props.errors, "cleanup"));

const state = computed(() => folderState(category.value, props.diagnostics));

const stateClasses: Record<FolderState, string> = {
    notSet: "text-warning",
    notChecked: "text-grey-7",
    problem: "text-negative",
    hardlinkUnknown: "text-grey-7",
    ok: "text-positive",
};

function problemText(info: CategoryDiagnosticsDto): string {
    if (info.message) {
        return localize(info.message);
    }
    if (!info.exists) {
        return t("categoryEditor.folderMissing");
    }
    if (!info.writable) {
        return t("categoryEditor.folderNotWritable");
    }
    return t("categoryEditor.folderNoHardlink");
}

const diagnosticsText = computed(() => {
    switch (state.value) {
        case "notSet":
            return t("categoryEditor.folderNotSet");
        case "notChecked":
            return t("categoryEditor.folderNotChecked");
        case "problem":
        case "hardlinkUnknown":
            return problemText(props.diagnostics!);
        case "ok":
            return category.value.action === "Copy"
                ? t("categoryEditor.folderOkCopy")
                : t("categoryEditor.folderOk");
    }
});

const diagnosticsClass = computed(() => stateClasses[state.value]);
</script>
