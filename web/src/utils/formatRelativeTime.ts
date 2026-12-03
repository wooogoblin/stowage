import { currentLocale, i18n } from "@/i18n";

const steps: { unit: Intl.RelativeTimeFormatUnit; seconds: number }[] = [
    { unit: "day", seconds: 86400 },
    { unit: "hour", seconds: 3600 },
    { unit: "minute", seconds: 60 },
];

export function formatRelativeTime(value: string | null, now: Date = new Date()): string {
    if (!value) {
        return "—";
    }
    const diffSeconds = Math.round((new Date(value).getTime() - now.getTime()) / 1000);
    const abs = Math.abs(diffSeconds);
    if (abs < 45) {
        return i18n.global.t("common.justNow");
    }
    const formatter = new Intl.RelativeTimeFormat(currentLocale(), {
        style: "short",
        numeric: "always",
    });
    for (const step of steps) {
        if (abs >= step.seconds) {
            return formatter
                .format(Math.trunc(diffSeconds / step.seconds), step.unit)
                .replace(".", "");
        }
    }
    return i18n.global.t("common.justNow");
}
