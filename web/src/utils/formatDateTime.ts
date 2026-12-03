import { currentLocale } from "@/i18n";

export function formatDateTime(value: string | null): string {
    if (!value) {
        return "—";
    }
    return new Intl.DateTimeFormat(currentLocale(), {
        dateStyle: "short",
        timeStyle: "medium",
    }).format(new Date(value));
}
