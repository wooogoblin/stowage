import { get, post } from "./client";

export const authApi = {
    login: (password: string) => post("/api/auth/login", { password }),
    logout: () => post("/api/auth/logout"),
    me: () => get<void>("/api/auth/me"),
};
