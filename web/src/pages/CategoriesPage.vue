<template>
    <q-page class="page-wrap">
        <div v-if="!settings.draft" class="text-grey-7">
            {{
                settings.loadError ? describeError(settings.loadError) : t("common.loadingSettings")
            }}
        </div>
        <template v-else>
            <SaveBar :label="t('common.save')" />
            <ValidationErrorList :errors="otherErrors" :title="t('common.saveFailed')" />
            <div class="row q-col-gutter-md">
                <div class="col-12 col-md-3">
                    <q-list class="surface" separator>
                        <q-item
                            v-for="(item, index) in settings.draft.categories"
                            :key="item.id"
                            clickable
                            :active="item.id === current?.id"
                            active-class="nav-active"
                            @click="select(item.id)"
                        >
                            <q-item-section>
                                <q-item-label>{{ item.name || t("common.untitled") }}</q-item-label>
                                <q-item-label
                                    caption
                                    :class="item.destination ? 'mono' : 'text-warning'"
                                >
                                    {{ item.destination || t("categories.noFolder") }}
                                </q-item-label>
                            </q-item-section>
                            <q-item-section v-if="problemFor(item.id, index)" side>
                                <q-icon
                                    name="sym_o_warning"
                                    color="negative"
                                    :aria-label="t('categories.problem')"
                                >
                                    <q-tooltip>{{ problemFor(item.id, index) }}</q-tooltip>
                                </q-icon>
                            </q-item-section>
                        </q-item>
                    </q-list>
                    <q-btn
                        flat
                        no-caps
                        icon="sym_o_add"
                        :label="t('categories.add')"
                        class="q-mt-sm"
                        @click="add"
                    />
                </div>
                <div class="col-12 col-md-5">
                    <template v-if="current">
                        <CategoryEditor
                            v-model="settings.draft.categories[currentIndex]"
                            :errors="currentErrors"
                            :diagnostics="diagnostics.forCategory(current.id)"
                        />
                        <q-btn
                            flat
                            no-caps
                            color="negative"
                            icon="sym_o_delete"
                            :label="t('categories.remove')"
                            class="q-mt-md"
                            @click="remove"
                        />
                    </template>
                    <div v-else class="text-grey-7">{{ t("categories.empty") }}</div>
                </div>
                <div class="col-12 col-md-4">
                    <CategoryPreviewPanel v-if="current" :category="current" />
                </div>
            </div>
        </template>
    </q-page>
</template>

<script setup lang="ts">
import { computed, onMounted } from "vue";
import { Dialog } from "quasar";
import { useI18n } from "vue-i18n";
import { useRoute, useRouter } from "vue-router";
import type { Category } from "@/api/types";
import CategoryEditor from "@/components/CategoryEditor.vue";
import CategoryPreviewPanel from "@/components/CategoryPreviewPanel.vue";
import SaveBar from "@/components/SaveBar.vue";
import ValidationErrorList from "@/components/ValidationErrorList.vue";
import { localize } from "@/i18n";
import { useDiagnosticsStore } from "@/stores/diagnostics";
import { useSettingsStore } from "@/stores/settings";
import { describeError } from "@/utils/describeError";
import { errorsUnder, stripPrefix } from "@/utils/fieldErrors";
import { newGuid } from "@/utils/guid";

const { t } = useI18n();
const route = useRoute();
const router = useRouter();
const settings = useSettingsStore();
const diagnostics = useDiagnosticsStore();

const currentIndex = computed(() => {
    const categories = settings.draft?.categories ?? [];
    const index = categories.findIndex(category => category.id === route.params.id);
    return index >= 0 ? index : 0;
});

const current = computed<Category | undefined>(
    () => settings.draft?.categories[currentIndex.value]
);

const currentPrefix = computed(() => `categories[${currentIndex.value}]`);

const currentErrors = computed(() =>
    errorsUnder(settings.errors, currentPrefix.value).map(error =>
        stripPrefix(error, currentPrefix.value)
    )
);

const otherErrors = computed(() =>
    settings.errors.filter(
        error => !(current.value && errorsUnder([error], currentPrefix.value).length > 0)
    )
);

function select(id: string): void {
    void router.replace({ name: "categories", params: { id } });
}

function problemFor(id: string, index: number): string | null {
    const validation = errorsUnder(settings.errors, `categories[${index}]`)[0];
    if (validation) {
        return localize(validation);
    }
    const info = diagnostics.forCategory(id);
    const category = settings.draft?.categories[index];
    if (!info || !category?.destination) {
        return null;
    }
    if (!info.exists || !info.writable) {
        return info.message ? localize(info.message) : t("categories.notWritable");
    }
    if (category.action === "Hardlink" && !info.hardlinkSupported) {
        return info.message ? localize(info.message) : t("categories.noHardlink");
    }
    return null;
}

function add(): void {
    if (!settings.draft) {
        return;
    }
    const category: Category = {
        id: newGuid(),
        name: t("categories.newName"),
        destination: "",
        layout: "PreserveStructure",
        template: "",
        namePattern: "",
        matchEachFile: false,
        keepSubfolders: false,
        nameMismatchPolicy: "Skip",
        action: "Hardlink",
        collisionPolicy: "Fail",
        includeExtensions: [],
        skipExtras: true,
        minFileSizeMiB: 0,
        cleanup: null,
    };
    settings.draft.categories.push(category);
    select(category.id);
}

function remove(): void {
    const target = current.value;
    if (!target || !settings.draft) {
        return;
    }
    const usedBy = settings.draft.rules.filter(rule => rule.categoryId === target.id);
    if (usedBy.length > 0) {
        Dialog.create({
            color: "primary",
            title: t("categories.cannotDeleteTitle"),
            message: t("categories.cannotDeleteMessage", {
                category: target.name,
                rules: usedBy
                    .map(rule => t("common.quoted", { text: rule.name }))
                    .join(t("common.listSeparator")),
            }),
            ok: { label: t("common.gotIt"), noCaps: true, flat: true },
        });
        return;
    }
    Dialog.create({
        color: "primary",
        title: t("categories.deleteTitle"),
        message: t("categories.deleteMessage", { category: target.name }),
        cancel: { label: t("common.cancel"), flat: true, noCaps: true },
        ok: { label: t("common.delete"), color: "negative", noCaps: true },
        persistent: true,
    }).onOk(() => {
        if (!settings.draft) {
            return;
        }
        settings.draft.categories = settings.draft.categories.filter(
            category => category.id !== target.id
        );
        const next = settings.draft.categories[0];
        void router.replace(
            next ? { name: "categories", params: { id: next.id } } : { name: "categories" }
        );
    });
}

onMounted(() => void diagnostics.load());
</script>
