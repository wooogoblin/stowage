const nbsp = String.fromCharCode(160);
const units = ["Б", "КБ", "МБ", "ГБ", "ТБ"];
const numberFormat = new Intl.NumberFormat("ru-RU", { maximumFractionDigits: 1 });

export function formatBytes(bytes: number): string {
    let value = bytes;
    let index = 0;
    while (value >= 1024 && index < units.length - 1) {
        value /= 1024;
        index++;
    }
    return `${numberFormat.format(value)}${nbsp}${units[index]}`;
}
