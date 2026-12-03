import { get, post } from "./client";
import type { StatusDto } from "./types";

export const statusApi = {
    get: () => get<StatusDto>("/api/status"),
    scan: () => post("/api/scan"),
};
