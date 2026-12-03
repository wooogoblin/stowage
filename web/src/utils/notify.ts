import { Notify } from "quasar";

export function notifySuccess(message: string): void {
    Notify.create({ type: "positive", message, timeout: 2500 });
}

export function notifyError(error: unknown): void {
    const message = error instanceof Error ? error.message : "Неизвестная ошибка";
    Notify.create({ type: "negative", message, timeout: 5000 });
}
