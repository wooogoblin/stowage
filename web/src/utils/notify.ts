import { Notify } from "quasar";
import { describeError } from "@/utils/describeError";

export function notifySuccess(message: string): void {
    Notify.create({ type: "positive", message, timeout: 2500 });
}

export function notifyError(error: unknown): void {
    Notify.create({ type: "negative", message: describeError(error), timeout: 5000 });
}
