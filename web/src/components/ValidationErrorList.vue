<template>
    <q-banner v-if="errors.length > 0" rounded class="bg-negative text-white q-mb-md">
        <div class="text-weight-medium">{{ title }}</div>
        <ul class="q-my-xs q-pl-md">
            <li v-for="error in errors" :key="error.field + error.code + error.message">
                <router-link v-if="linkFor(error)" :to="linkFor(error)!" class="text-white">
                    {{ labelFor(error) }}: {{ localize(error) }}
                </router-link>
                <template v-else>
                    {{ labelFor(error) }}{{ error.field ? ": " : "" }}{{ localize(error) }}
                </template>
            </li>
        </ul>
    </q-banner>
</template>

<script setup lang="ts">
import { useI18n } from "vue-i18n";
import type { RouteLocationRaw } from "vue-router";
import type { ValidationError } from "@/api/types";
import { localize } from "@/i18n";
import { useSettingsStore } from "@/stores/settings";

defineProps<{ errors: ValidationError[]; title: string }>();

const { t } = useI18n();
const settings = useSettingsStore();
const itemPattern = /^(categories|rules)\[(\d+)\]/;

function labelFor(error: ValidationError): string {
    const match = itemPattern.exec(error.field);
    if (!match || !settings.draft) {
        return error.field;
    }
    const index = Number(match[2]);
    const item = settings.draft[match[1] as "categories" | "rules"][index];
    const name = item?.name || t("validation.untitled");
    return match[1] === "categories"
        ? t("validation.category", { name })
        : t("validation.rule", { name });
}

function linkFor(error: ValidationError): RouteLocationRaw | null {
    const match = itemPattern.exec(error.field);
    if (!match || !settings.draft) {
        return null;
    }
    if (match[1] === "rules") {
        return { name: "rules" };
    }
    const category = settings.draft.categories[Number(match[2])];
    return category ? { name: "categories", params: { id: category.id } } : null;
}
</script>
