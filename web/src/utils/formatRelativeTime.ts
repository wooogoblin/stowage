const formatter = new Intl.RelativeTimeFormat("ru", { style: "short", numeric: "always" });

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
        return "только что";
    }
    for (const step of steps) {
        if (abs >= step.seconds) {
            return formatter
                .format(Math.trunc(diffSeconds / step.seconds), step.unit)
                .replace(".", "");
        }
    }
    return "только что";
}
