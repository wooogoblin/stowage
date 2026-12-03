import type { LocalizedTextDto, ValidationError } from "./types";

export type ClientErrorKey =
    "badRequest" | "conflict" | "tooManyAttempts" | "unauthorized" | "server" | "noConnection";

export class ApiError extends Error {
    constructor(
        public status: number,
        public key: ClientErrorKey,
        public text: LocalizedTextDto | null = null,
        public errors: ValidationError[] = [],
        public conflict = false
    ) {
        super(text?.message ?? key);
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

function isLocalizedText(value: unknown): value is LocalizedTextDto {
    const candidate = value as Partial<LocalizedTextDto> | null;
    return (
        !!candidate &&
        typeof candidate.code === "string" &&
        typeof candidate.message === "string" &&
        !!candidate.args &&
        typeof candidate.args === "object"
    );
}

function toApiError(response: Response, body: unknown): ApiError {
    const payload = (body ?? {}) as { errors?: unknown };
    const errors = Array.isArray(payload.errors)
        ? (payload.errors as unknown[])
              .filter(isLocalizedText)
              .map(error => error as ValidationError)
        : [];
    const text = errors[0] ?? (isLocalizedText(body) ? body : null);
    if (response.status === 400) {
        return new ApiError(400, "badRequest", text, errors);
    }
    if (response.status === 409) {
        return new ApiError(409, "conflict", text, errors, true);
    }
    if (response.status === 429) {
        return new ApiError(429, "tooManyAttempts", null, errors);
    }
    if (response.status === 401) {
        return new ApiError(401, "unauthorized", null, errors);
    }
    return new ApiError(response.status, "server", text, errors);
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
        throw new ApiError(0, "noConnection");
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
