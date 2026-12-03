import { applyLocale, i18n, type Locale } from "@/i18n";

export function withI18n(locale: Locale = "ru"): typeof i18n {
    applyLocale(locale);
    return i18n;
}
