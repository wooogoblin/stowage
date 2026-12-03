export type PluralForms = readonly [one: string, few: string, many: string];

export const fileForms: PluralForms = ["файл", "файла", "файлов"];
export const torrentForms: PluralForms = ["раздачу", "раздачи", "раздач"];

export function pluralForm(count: number, forms: PluralForms): string {
    const lastTwo = Math.abs(count) % 100;
    const last = lastTwo % 10;
    if (lastTwo >= 11 && lastTwo <= 14) {
        return forms[2];
    }
    if (last === 1) {
        return forms[0];
    }
    if (last >= 2 && last <= 4) {
        return forms[1];
    }
    return forms[2];
}

export function plural(count: number, forms: PluralForms): string {
    return `${count} ${pluralForm(count, forms)}`;
}
