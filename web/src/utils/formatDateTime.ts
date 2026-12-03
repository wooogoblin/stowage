const formatter = new Intl.DateTimeFormat("ru-RU", { dateStyle: "short", timeStyle: "medium" });

export function formatDateTime(value: string | null): string {
    return value ? formatter.format(new Date(value)) : "—";
}
