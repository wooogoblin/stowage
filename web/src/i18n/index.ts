import { createI18n } from "vue-i18n";
import { Lang } from "quasar";
import quasarEn from "quasar/lang/en-US";
import quasarRu from "quasar/lang/ru";
import type { LocalizedTextDto } from "@/api/types";
import en, { type MessageSchema } from "./en";
import ru from "./ru";

export const locales = ["en", "ru"] as const;
export type Locale = (typeof locales)[number];

export const localeNames: Record<Locale, string> = { en: "English", ru: "Русский" };

export const localeStorageKey = "stowage.locale";

function storage(): Storage | undefined {
    return typeof localStorage === "undefined" ? undefined : localStorage;
}

export function storedLocale(): Locale {
    return storage()?.getItem(localeStorageKey) === "ru" ? "ru" : "en";
}

export function russianPluralRule(choice: number, choicesLength: number): number {
    const count = Math.abs(choice);
    if (choicesLength < 3) {
        return count === 1 ? 0 : 1;
    }
    const lastTwo = count % 100;
    const last = lastTwo % 10;
    if (lastTwo >= 11 && lastTwo <= 14) {
        return 2;
    }
    if (last === 1) {
        return 0;
    }
    if (last >= 2 && last <= 4) {
        return 1;
    }
    return 2;
}

export const i18n = createI18n<[MessageSchema], Locale, false>({
    legacy: false,
    locale: storedLocale(),
    fallbackLocale: "en",
    messages: { en, ru },
    pluralRules: { ru: russianPluralRule },
});

export function currentLocale(): Locale {
    return i18n.global.locale.value;
}

export function applyLocale(locale: Locale): void {
    i18n.global.locale.value = locale;
    Lang.set((locale === "ru" ? quasarRu : quasarEn) as Parameters<typeof Lang.set>[0]);
    document.documentElement.lang = locale;
}

export function initLocale(): void {
    applyLocale(currentLocale());
}

export function setLocale(locale: Locale): void {
    applyLocale(locale);
    storage()?.setItem(localeStorageKey, locale);
}

function translate(text: LocalizedTextDto): string | null {
    const key = `backend.${text.code}`;
    if (!i18n.global.te(key)) {
        return null;
    }
    const named: Record<string, string> = { ...text.args };
    for (const [name, nested] of Object.entries(text.nested ?? {})) {
        const translated = translate(nested);
        if (translated === null) {
            return null;
        }
        named[name] = translated;
    }
    const count = Number(text.args.count);
    return "count" in text.args && Number.isFinite(count)
        ? i18n.global.t(key, named, count)
        : i18n.global.t(key, named);
}

export function localize(text: LocalizedTextDto): string {
    return translate(text) ?? text.message;
}

function lookup(path: string, dictionary: MessageSchema): string {
    const value = path
        .split(".")
        .reduce<unknown>(
            (node, key) => (node as Record<string, unknown> | undefined)?.[key],
            dictionary
        );
    return typeof value === "string" ? value : "";
}

export function resolveLinks(template: string, dictionary: MessageSchema): string {
    return template.replace(/@(?:\.\w+)?:([\w.]*\w)/g, (_, path: string) =>
        lookup(path, dictionary)
    );
}

function templateWords(template: string, dictionary: MessageSchema): string {
    return resolveLinks(template, dictionary)
        .replace(/\{[A-Za-z]\w*\}/g, " ")
        .replace(/\{'([^']*)'\}/g, "$1");
}

export function searchCodes(search: string): string[] {
    const locale = currentLocale();
    const query = search.trim().toLocaleLowerCase(locale);
    if (!query) {
        return [];
    }
    const dictionary = i18n.global.getLocaleMessage(locale);
    return Object.entries(dictionary.backend)
        .filter(([, template]) =>
            templateWords(template, dictionary).toLocaleLowerCase(locale).includes(query)
        )
        .map(([code]) => code);
}

export function sameText(left: LocalizedTextDto | null, right: LocalizedTextDto | null): boolean {
    return JSON.stringify(left) === JSON.stringify(right);
}
