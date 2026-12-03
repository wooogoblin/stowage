<template>
    <div class="column q-gutter-y-md">
        <q-card flat class="surface">
            <q-card-section>
                <div class="text-subtitle1">Название</div>
                <q-input
                    v-model="category.name"
                    dense
                    outlined
                    label="Название категории"
                    :error="!!errorFor(errors, 'name')"
                    :error-message="errorFor(errors, 'name')"
                />
            </q-card-section>
        </q-card>

        <q-card flat class="surface">
            <q-card-section>
                <div class="text-subtitle1">Куда</div>
                <q-input
                    v-model="category.destination"
                    dense
                    outlined
                    label="Папка в библиотеке"
                    hint="Путь от корня библиотеки, например Movies. Пусто — категория не раскладывает файлы"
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
                <div class="text-subtitle1">Структура</div>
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
                                :aria-label="layoutTexts[layout].title"
                            />
                        </q-item-section>
                        <q-item-section>
                            <q-item-label>{{ layoutTexts[layout].title }}</q-item-label>
                            <q-item-label caption class="wrap-path">
                                {{ layoutTexts[layout].example }}
                            </q-item-label>
                        </q-item-section>
                    </q-item>
                </q-list>
                <div v-if="category.layout === 'Template'" class="q-mt-sm template-block">
                    <div class="text-caption q-mb-xs">Начать с примера</div>
                    <div class="row q-gutter-xs q-mb-md">
                        <q-btn
                            v-for="preset in templatePresets"
                            :key="preset.name"
                            outline
                            dense
                            no-caps
                            color="primary"
                            :label="preset.name"
                            @click="applyPreset(preset.fields)"
                        />
                    </div>
                    <q-input
                        v-model="category.namePattern"
                        dense
                        outlined
                        label="Разбор имени (необязательно)"
                        input-class="mono"
                        hint="Именованные группы, например (?<artist>…), становятся токенами шаблона"
                        :error="!!errorFor(errors, 'namePattern')"
                        :error-message="errorFor(errors, 'namePattern')"
                    />
                    <q-input
                        v-model="category.template"
                        dense
                        outlined
                        class="q-mt-md"
                        label="Шаблон пути"
                        :error="!!errorFor(errors, 'template')"
                        :error-message="errorFor(errors, 'template')"
                    />
                    <div class="q-mt-xs">
                        <q-chip
                            v-for="item in builtInChips"
                            :key="item.token"
                            clickable
                            dense
                            :aria-label="`Вставить ${item.token}`"
                            @click="category.template += item.token"
                        >
                            {{ item.token }}
                            <q-tooltip>{{ item.description }}</q-tooltip>
                        </q-chip>
                        <q-chip
                            v-for="name in groupNames"
                            :key="name"
                            clickable
                            dense
                            color="teal-8"
                            text-color="white"
                            :aria-label="`Вставить ${groupToken(name)}`"
                            @click="category.template += groupToken(name)"
                        >
                            {{ groupToken(name) }}
                            <q-tooltip>группа разбора имени</q-tooltip>
                        </q-chip>
                    </div>
                    <ul class="text-caption q-pl-md q-my-xs">
                        <li v-for="item in templateTokens" :key="item.token">
                            <span class="mono">{{ item.token }}</span> — {{ item.description }}
                        </li>
                        <li>{{ customTokensNote }}</li>
                    </ul>
                    <q-toggle
                        v-model="category.matchEachFile"
                        class="q-mt-sm"
                        label="Разбирать путь каждого файла, а не имя раздачи"
                    />
                    <q-toggle
                        v-model="category.keepSubfolders"
                        label="Сохранять подпапки раздачи (CD1, Subs, BDMV)"
                    />
                    <div class="text-caption q-mt-sm">Если имя не подошло</div>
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
                                    :aria-label="nameMismatchTexts[policy]"
                                />
                            </q-item-section>
                            <q-item-section>
                                <q-item-label>{{ nameMismatchTexts[policy] }}</q-item-label>
                            </q-item-section>
                        </q-item>
                    </q-list>
                </div>
            </q-card-section>
        </q-card>

        <q-card flat class="surface">
            <q-card-section>
                <div class="text-subtitle1">Действие</div>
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
                                :aria-label="actionTexts[action].title"
                            />
                        </q-item-section>
                        <q-item-section>
                            <q-item-label>{{ actionTexts[action].title }}</q-item-label>
                            <q-item-label caption>{{
                                actionTexts[action].description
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
                    После раскладки раздача удаляется из Transmission вместе с файлами. Убедитесь,
                    что хотите именно этого.
                </q-banner>
                <q-select
                    v-model="category.collisionPolicy"
                    dense
                    outlined
                    emit-value
                    map-options
                    class="q-mt-md"
                    label="Если путь уже занят"
                    :options="collisionOptions"
                />
            </q-card-section>
        </q-card>

        <q-card flat class="surface">
            <q-card-section>
                <div class="text-subtitle1">Фильтры</div>
                <ChipsInput
                    v-model="category.includeExtensions"
                    label="Только расширения"
                    hint="Пусто — брать все файлы. Например, mkv, mp4"
                />
                <q-toggle
                    v-model="category.skipExtras"
                    label="Пропускать сэмплы и служебные файлы"
                />
                <q-input
                    v-model.number="category.minFileSizeMiB"
                    dense
                    outlined
                    type="number"
                    min="0"
                    label="Минимальный размер файла, МиБ"
                    :error="!!errorFor(errors, 'minFileSizeMiB')"
                    :error-message="errorFor(errors, 'minFileSizeMiB')"
                />
            </q-card-section>
        </q-card>

        <q-card flat class="surface">
            <q-card-section>
                <div class="text-subtitle1">Очистка</div>
                <div v-if="category.action === 'Move'" class="text-caption q-mb-sm">
                    Для «Переместить» очистка не используется: раздача удаляется сразу.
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
import type { Category, CategoryDiagnosticsDto, ValidationError } from "@/api/types";
import { categoryLayouts, collisionPolicies, fileActions, nameMismatchPolicies } from "@/api/types";
import { actionTexts } from "@/texts/actionTexts";
import { collisionTexts } from "@/texts/collisionTexts";
import { layoutTexts } from "@/texts/layoutTexts";
import { nameMismatchTexts } from "@/texts/nameMismatchTexts";
import { templatePresets, type TemplateFields } from "@/texts/templatePresets";
import { customTokensNote, templateTokens } from "@/texts/templateTokens";
import { errorFor, errorsUnder } from "@/utils/fieldErrors";
import { extractGroupNames } from "@/utils/namePatternGroups";
import ChipsInput from "./ChipsInput.vue";
import CleanupEditor from "./CleanupEditor.vue";

const props = defineProps<{
    errors: ValidationError[];
    diagnostics?: CategoryDiagnosticsDto;
}>();

const category = defineModel<Category>({ required: true });

const layouts = categoryLayouts;
const actions = fileActions;
const mismatchPolicies = nameMismatchPolicies;
const collisionOptions = collisionPolicies.map(value => ({
    label: collisionTexts[value],
    value,
}));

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

const cleanupError = computed(() => errorsUnder(props.errors, "cleanup")[0]?.message);

const diagnosticsText = computed(() => {
    const info = props.diagnostics;
    if (!category.value.destination) {
        return "Папка не указана";
    }
    if (!info) {
        return "Проверка папки ещё не выполнялась";
    }
    if (!info.exists) {
        return info.message ?? "Папки нет: Stowage создаст её при раскладке";
    }
    if (!info.writable) {
        return info.message ?? "Папка есть, но запись запрещена: проверьте права и PUID/PGID";
    }
    if (!info.hardlinkSupported) {
        return (
            info.message ??
            "Папка есть, запись разрешена, но хардлинк не работает: выберите действие «Копия»"
        );
    }
    return "Папка есть, запись разрешена, хардлинк работает";
});

const diagnosticsClass = computed(() => {
    const info = props.diagnostics;
    if (!category.value.destination) {
        return "text-warning";
    }
    if (!info) {
        return "text-grey-7";
    }
    return info.exists && info.writable && info.hardlinkSupported
        ? "text-positive"
        : "text-negative";
});
</script>
