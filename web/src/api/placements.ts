import { get, post } from "./client";
import type { PlacementCommandRequest, PlacementDetailDto, PlacementSummaryDto } from "./types";

export const placementsApi = {
    list: () => get<PlacementSummaryDto[]>("/api/placements"),
    get: (id: string, signal?: AbortSignal) =>
        get<PlacementDetailDto>(`/api/placements/${id}`, signal),
    command: (id: string, request: PlacementCommandRequest) =>
        post(`/api/placements/${id}/commands`, request),
    approveAll: (planVersions: Record<string, string>) =>
        post<{ count: number }>("/api/placements/approve-all", planVersions),
};
