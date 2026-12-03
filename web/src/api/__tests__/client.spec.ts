import { afterEach, describe, expect, it, vi } from "vitest";
import { ApiError, get, onUnauthorized, post, put } from "../client";

function json(status: number, body: unknown): Response {
    return new Response(JSON.stringify(body), {
        status,
        headers: { "content-type": "application/json" },
    });
}

function stubFetch(response: Response): ReturnType<typeof vi.fn> {
    const fetchMock = vi.fn().mockResolvedValue(response);
    vi.stubGlobal("fetch", fetchMock);
    return fetchMock;
}

async function caught(promise: Promise<unknown>): Promise<ApiError> {
    try {
        await promise;
    } catch (e) {
        return e as ApiError;
    }
    throw new Error("Expected the promise to reject");
}

afterEach(() => {
    vi.unstubAllGlobals();
});

describe("api client", () => {
    it("does not send the request header for GET", async () => {
        const fetchMock = stubFetch(json(200, { ok: true }));
        await get("/api/status");
        const init = fetchMock.mock.calls[0][1] as RequestInit;
        expect(init.headers).toEqual({});
        expect(init.method).toBe("GET");
        expect(init.credentials).toBe("same-origin");
    });

    it("sends the request header for POST", async () => {
        const fetchMock = stubFetch(new Response(null, { status: 202 }));
        await post("/api/scan");
        const init = fetchMock.mock.calls[0][1] as RequestInit;
        expect(init.headers).toEqual({ "X-Stowage-Request": "1" });
    });

    it("sends the request header and json body for PUT", async () => {
        const fetchMock = stubFetch(json(200, { revision: 2 }));
        await put("/api/settings", { revision: 1 });
        const init = fetchMock.mock.calls[0][1] as RequestInit;
        expect(init.headers).toEqual({
            "X-Stowage-Request": "1",
            "Content-Type": "application/json",
        });
        expect(init.body).toBe('{"revision":1}');
    });

    it("returns undefined for an empty success response", async () => {
        stubFetch(new Response(null, { status: 204 }));
        expect(await post("/api/auth/logout")).toBeUndefined();
    });

    it("notifies listeners on 401 and throws", async () => {
        stubFetch(new Response(null, { status: 401 }));
        const listener = vi.fn();
        const unsubscribe = onUnauthorized(listener);
        await expect(get("/api/status")).rejects.toMatchObject({ status: 401 });
        expect(listener).toHaveBeenCalledTimes(1);
        unsubscribe();
    });

    it("does not notify listeners on 401 from login", async () => {
        stubFetch(new Response(null, { status: 401 }));
        const listener = vi.fn();
        const unsubscribe = onUnauthorized(listener);
        await expect(post("/api/auth/login", { password: "x" })).rejects.toMatchObject({
            status: 401,
        });
        expect(listener).not.toHaveBeenCalled();
        unsubscribe();
    });

    it("stops notifying after unsubscribe", async () => {
        stubFetch(new Response(null, { status: 401 }));
        const listener = vi.fn();
        onUnauthorized(listener)();
        await expect(get("/api/status")).rejects.toBeInstanceOf(ApiError);
        expect(listener).not.toHaveBeenCalled();
    });

    it("parses validation errors from 400", async () => {
        const errors = [{ field: "categories[2].destination", message: "Недопустимый путь" }];
        stubFetch(json(400, { errors }));
        const error = await caught(put("/api/settings", {}));
        expect(error).toBeInstanceOf(ApiError);
        expect(error.status).toBe(400);
        expect(error.errors).toEqual(errors);
        expect(error.message).toBe("Недопустимый путь");
        expect(error.conflict).toBe(false);
    });

    it("uses the message of a 400 without errors", async () => {
        stubFetch(json(400, { message: "Выберите категорию" }));
        const error = await caught(post("/api/x"));
        expect(error.errors).toEqual([]);
        expect(error.message).toBe("Выберите категорию");
    });

    it("marks 409 as a conflict", async () => {
        stubFetch(json(409, {}));
        const error = await caught(put("/api/settings", {}));
        expect(error.conflict).toBe(true);
        expect(error.status).toBe(409);
    });

    it("explains 429", async () => {
        stubFetch(new Response(null, { status: 429 }));
        const error = await caught(post("/api/auth/login", {}));
        expect(error.message).toBe("Слишком много попыток, подождите минуту");
    });

    it("reports a server error with its status", async () => {
        stubFetch(new Response("oops", { status: 500 }));
        const error = await caught(get("/api/status"));
        expect(error.message).toBe("Ошибка сервера (500)");
    });

    it("takes the text and errors of a 502 response", async () => {
        const errors = [{ field: "", message: "Transmission не отвечает: соединение отклонено" }];
        stubFetch(json(502, { errors }));
        const error = await caught(get("/api/status"));
        expect(error.status).toBe(502);
        expect(error.message).toBe("Transmission не отвечает: соединение отклонено");
        expect(error.errors).toEqual(errors);
    });

    it("wraps network failures", async () => {
        vi.stubGlobal("fetch", vi.fn().mockRejectedValue(new TypeError("failed")));
        const error = await caught(get("/api/status"));
        expect(error).toBeInstanceOf(ApiError);
        expect(error.status).toBe(0);
    });
});
