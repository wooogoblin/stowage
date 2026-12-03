import { get } from "./client";
import type { HealthDto } from "./types";

export const healthApi = {
    get: () => get<HealthDto>("/api/health"),
};
