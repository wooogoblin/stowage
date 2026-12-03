import { currentLocale, i18n } from "@/i18n";

const nbsp = String.fromCharCode(160);
const units = ["b", "kb", "mb", "gb", "tb"] as const;

export function formatBytes(bytes: number): string {
    let value = bytes;
    let index = 0;
    while (value >= 1024 && index < units.length - 1) {
        value /= 1024;
        index++;
    }
    const number = new Intl.NumberFormat(currentLocale(), { maximumFractionDigits: 1 }).format(
        value
    );
    return `${number}${nbsp}${i18n.global.t(`units.${units[index]}`)}`;
}
