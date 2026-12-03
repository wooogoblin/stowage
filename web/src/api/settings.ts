import { get, post, put } from "./client";
import type { StowageSettings, TransmissionConnection, TransmissionDiagnosticsDto } from "./types";

export const settingsApi = {
    get: () => get<StowageSettings>("/api/settings"),
    put: (settings: StowageSettings) => put<StowageSettings>("/api/settings", settings),
    import: (settings: unknown) => post("/api/settings/import", settings),
    testTransmission: (connection: TransmissionConnection) =>
        post<TransmissionDiagnosticsDto>("/api/settings/transmission/test", connection),
    exportUrl: "/api/settings/export",
};
