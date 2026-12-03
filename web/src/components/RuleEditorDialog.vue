<template>
    <q-dialog v-model="visible" :maximized="$q.screen.lt.sm">
        <q-card class="rule-dialog column no-wrap">
            <q-card-section class="text-h6">{{
                isNew ? "Новое правило" : "Изменить правило"
            }}</q-card-section>
            <q-card-section class="column no-wrap q-gutter-y-md scroll rule-dialog-body">
                <div class="text-caption">
                    Пустые условия не участвуют в проверке. Правило сработает, когда выполнены все
                    заполненные условия.
                </div>
                <q-input
                    v-model="form.name"
                    dense
                    outlined
                    label="Название"
                    hide-bottom-space
                    :error="!!errorFor(errors, 'name')"
                    :error-message="errorFor(errors, 'name')"
                />
                <q-select
                    v-model="form.categoryId"
                    dense
                    outlined
                    emit-value
                    map-options
                    label="Категория"
                    hide-bottom-space
                    :options="categoryOptions"
                    :error="!!errorFor(errors, 'categoryId')"
                    :error-message="errorFor(errors, 'categoryId')"
                />
                <ChipsInput
                    v-model="form.labels"
                    label="Метки Transmission"
                    hint="Ярлык на раздаче в Transmission, например series: его ставят при добавлении, через transmission-remote -L или Sonarr/Radarr. Сработает любая из меток"
                />
                <q-input
                    v-model="form.trackerDomain"
                    dense
                    outlined
                    label="Домен трекера"
                    hint="example.org подойдёт и для tracker.example.org"
                />
                <q-input
                    v-model="form.namePattern"
                    dense
                    outlined
                    label="Шаблон имени (регулярное выражение)"
                    hint="Проверяется по имени раздачи и по путям файлов"
                    :error="!!errorFor(errors, 'namePattern')"
                    :error-message="errorFor(errors, 'namePattern')"
                />
                <ChipsInput
                    v-model="form.extensions"
                    label="Расширения файлов"
                    hint="Например, flac, mp3"
                    :error="errorFor(errors, 'extensions')"
                />
                <div class="limits-grid">
                    <div>
                        <q-input
                            v-model.number="form.minExtensionSharePercent"
                            dense
                            outlined
                            type="number"
                            min="1"
                            max="100"
                            label="Доля размера, %"
                            hint="Сколько данных должны занимать эти расширения"
                            :error="!!errorFor(errors, 'minExtensionSharePercent')"
                            :error-message="errorFor(errors, 'minExtensionSharePercent')"
                        />
                    </div>
                    <div>
                        <q-input
                            :model-value="form.maxMatchingFiles"
                            dense
                            outlined
                            type="number"
                            min="1"
                            label="Не больше файлов"
                            hint="Только вместе с расширениями; пусто — без ограничения"
                            :error="!!errorFor(errors, 'maxMatchingFiles')"
                            :error-message="errorFor(errors, 'maxMatchingFiles')"
                            @update:model-value="setMaxFiles"
                        />
                    </div>
                </div>
                <div v-if="localError" class="text-negative">{{ localError }}</div>
            </q-card-section>
            <q-card-actions align="right">
                <q-btn flat no-caps label="Отмена" @click="visible = false" />
                <q-btn unelevated no-caps color="primary" label="Применить" @click="apply" />
            </q-card-actions>
        </q-card>
    </q-dialog>
</template>

<script setup lang="ts">
import { computed, ref, watch } from "vue";
import type { Category, ClassificationRule, ValidationError } from "@/api/types";
import { errorFor } from "@/utils/fieldErrors";
import ChipsInput from "./ChipsInput.vue";

const props = defineProps<{
    rule: ClassificationRule;
    isNew: boolean;
    categories: Category[];
    errors: ValidationError[];
}>();

const emit = defineEmits<{ apply: [rule: ClassificationRule] }>();

const visible = defineModel<boolean>({ required: true });

const form = ref<ClassificationRule>(JSON.parse(JSON.stringify(props.rule)) as ClassificationRule);
const localError = ref<string | null>(null);

const categoryOptions = computed(() =>
    props.categories.map(category => ({
        label: category.name || "Без названия",
        value: category.id,
    }))
);

watch(
    () => visible.value,
    value => {
        if (value) {
            form.value = JSON.parse(JSON.stringify(props.rule)) as ClassificationRule;
            localError.value = null;
        }
    }
);

function setMaxFiles(value: string | number | null): void {
    form.value.maxMatchingFiles = value === null || value === "" ? null : Number(value);
}

function apply(): void {
    if (!form.value.name.trim()) {
        localError.value = "Укажите название правила";
        return;
    }
    if (!form.value.categoryId) {
        localError.value = "Выберите категорию, в которую правило будет раскладывать раздачи";
        return;
    }
    emit("apply", JSON.parse(JSON.stringify(form.value)) as ClassificationRule);
    visible.value = false;
}
</script>

<style scoped>
.rule-dialog {
    width: 640px;
    max-width: 100vw;
}

.rule-dialog-body {
    max-height: 70vh;
}

.limits-grid {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(220px, 1fr));
    gap: 16px;
}

@media (max-width: 599px) {
    .rule-dialog-body {
        max-height: none;
        flex: 1 1 auto;
    }
}
</style>
