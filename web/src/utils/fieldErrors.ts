import type { ValidationError } from "@/api/types";

export function errorFor(errors: ValidationError[], field: string): string | undefined {
    return errors.find(error => error.field === field)?.message;
}

export function errorsUnder(errors: ValidationError[], prefix: string): ValidationError[] {
    return errors.filter(
        error =>
            error.field === prefix ||
            error.field.startsWith(`${prefix}.`) ||
            error.field.startsWith(`${prefix}[`)
    );
}

export function stripPrefix(error: ValidationError, prefix: string): ValidationError {
    return { field: error.field.slice(prefix.length + 1), message: error.message };
}
