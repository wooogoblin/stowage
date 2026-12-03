import type { ValidationError } from "./types";

export class ApiError extends Error {
    constructor(
        message: string,
        public status: number,
        public errors: ValidationError[] = [],
        public conflict = false
    ) {
        super(message);
        this.name = "ApiError";
    }
}

type UnauthorizedListener = () => void;

const unauthorizedListeners = new Set<UnauthorizedListener>();
const loginPath = "/api/auth/login";

export function onUnauthorized(listener: UnauthorizedListener): () => void {
    unauthorizedListeners.add(listener);
    return () => unauthorizedListeners.delete(listener);
}

async function readBody(response: Response): Promise<unknown> {
    const type = response.headers.get("content-type") ?? "";
    if (!type.includes("json")) {
        return undefined;
    }
    try {
        return await response.json();
    } catch {
        return undefined;
    }
}

function toApiError(response: Response, body: unknown): ApiError {
    const payload = (body ?? {}) as {
        errors?: ValidationError[];
        message?: string;
        title?: string;
    };
    const errors = Array.isArray(payload.errors) ? payload.errors : [];
    const text = errors[0]?.message ?? payload.message;
    if (response.status === 400) {
        return new ApiError(text ?? "Некорректный запрос", 400, errors);
    }
    if (response.status === 409) {
        return new ApiError(text ?? "Данные изменились, обновите страницу", 409, errors, true);
    }
    if (response.status === 429) {
        return new ApiError("Слишком много попыток, подождите минуту", 429, errors);
    }
    if (response.status === 401) {
        return new ApiError("Требуется вход", 401, errors);
    }
    return new ApiError(text ?? `Ошибка сервера (${response.status})`, response.status, errors);
}

async function request<T>(
    method: string,
    path: string,
    body?: unknown,
    signal?: AbortSignal
): Promise<T> {
    const headers: Record<string, string> = {};
    if (method !== "GET") {
        headers["X-Stowage-Request"] = "1";
    }
    if (body !== undefined) {
        headers["Content-Type"] = "application/json";
    }
    let response: Response;
    try {
        response = await fetch(path, {
            method,
            headers,
            credentials: "same-origin",
            body: body === undefined ? undefined : JSON.stringify(body),
            signal,
        });
    } catch (error) {
        if (error instanceof DOMException && error.name === "AbortError") {
            throw error;
        }
        throw new ApiError("Нет связи с сервером Stowage", 0);
    }
    if (response.ok) {
        return (await readBody(response)) as T;
    }
    const parsed = await readBody(response);
    if (response.status === 401 && path !== loginPath) {
        unauthorizedListeners.forEach(listener => listener());
    }
    throw toApiError(response, parsed);
}

export function get<T>(path: string, signal?: AbortSignal): Promise<T> {
    return request<T>("GET", path, undefined, signal);
}

export function post<T = void>(path: string, body?: unknown, signal?: AbortSignal): Promise<T> {
    return request<T>("POST", path, body, signal);
}

export function put<T>(path: string, body: unknown): Promise<T> {
    return request<T>("PUT", path, body);
}
