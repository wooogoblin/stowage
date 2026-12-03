import type { ValidationError } from "@/api/types";
import { localize } from "@/i18n";

export function errorFor(errors: ValidationError[], field: string): string | undefined {
    const error = errors.find(item => item.field === field);
    return error ? localize(error) : undefined;
}

export function errorsUnder(errors: ValidationError[], prefix: string): ValidationError[] {
    return errors.filter(
        error =>
            error.field === prefix ||
            error.field.startsWith(`${prefix}.`) ||
            error.field.startsWith(`${prefix}[`)
    );
}

export function firstErrorUnder(errors: ValidationError[], prefix: string): string | undefined {
    const error = errorsUnder(errors, prefix)[0];
    return error ? localize(error) : undefined;
}

export function stripPrefix(error: ValidationError, prefix: string): ValidationError {
    return { ...error, field: error.field.slice(prefix.length + 1) };
}
