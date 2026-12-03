import { ApiError } from "@/api/client";
import type { ValidationError } from "@/api/types";
import { i18n, localize } from "@/i18n";

export function describeError(error: unknown): string {
    if (error instanceof ApiError) {
        return error.text
            ? localize(error.text)
            : i18n.global.t(`errors.${error.key}`, { status: error.status });
    }
    if (error instanceof Error) {
        return error.message;
    }
    return i18n.global.t("errors.unknown");
}

export function errorList(error: ApiError, field = ""): ValidationError[] {
    if (error.errors.length > 0) {
        return error.errors;
    }
    const text = describeError(error);
    return [{ field, code: "text", args: { text }, message: text }];
}
