import { get, post } from "./client";
import type { PlacementCommandRequest, PlacementDetailDto, PlacementSummaryDto } from "./types";

export const placementsApi = {
    list: () => get<PlacementSummaryDto[]>("/api/placements"),
    get: (id: string) => get<PlacementDetailDto>(`/api/placements/${id}`),
    command: (id: string, request: PlacementCommandRequest) =>
        post(`/api/placements/${id}/commands`, request),
    approveAll: () => post<{ count: number }>("/api/placements/approve-all"),
};
