import type { LocalizedTextDto, ValidationError } from "../src/api/types";
import en from "../src/i18n/en";

type Args = Record<string, string>;
type Nested = Record<string, LocalizedTextDto>;
type BackendCode = keyof typeof en.backend;

function lookup(path: string): string {
    const value = path
        .split(".")
        .reduce<unknown>((node, key) => (node as Record<string, unknown>)?.[key], en);
    return typeof value === "string" ? value : path;
}

function format(code: BackendCode, args: Args, nested: Nested): string {
    let template: string = en.backend[code] ?? code;
    if (template.startsWith("@:")) {
        template = lookup(template.slice(2));
    }
    const forms = template.split(" | ");
    const chosen = forms.length > 1 && args.count === "1" ? forms[0] : forms[forms.length - 1];
    return chosen.replace(
        /\{'([{}])'\}|\{(\w+)\}/g,
        (all, brace?: string, name?: string) =>
            brace ??
            (name && name in args
                ? args[name]
                : name && name in nested
                  ? nested[name].message
                  : all)
    );
}

export function text(code: BackendCode, args: Args = {}, nested?: Nested): LocalizedTextDto {
    const message = format(code, args, nested ?? {});
    return nested ? { code, args, nested, message } : { code, args, message };
}

export function validation(
    field: string,
    code: BackendCode,
    args: Args = {},
    nested?: Nested
): ValidationError {
    return { field, ...text(code, args, nested) };
}

function hasCode(value: LocalizedTextDto, codes: string[]): boolean {
    return (
        codes.includes(value.code) ||
        Object.values(value.nested ?? {}).some(inner => hasCode(inner, codes))
    );
}

export function matchesSearch(
    message: LocalizedTextDto,
    torrentName: string,
    search: string,
    codes: string[]
): boolean {
    const query = search.toLowerCase();
    return (
        torrentName.toLowerCase().includes(query) ||
        message.message.toLowerCase().includes(query) ||
        hasCode(message, codes)
    );
}
