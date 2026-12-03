import { get } from "./client";
import type { JournalEntry, JournalQuery } from "./types";

export const journalApi = {
    get: (query: JournalQuery) => {
        const params = new URLSearchParams();
        if (query.placementId) {
            params.set("placementId", query.placementId);
        }
        if (query.minLevel) {
            params.set("minLevel", query.minLevel);
        }
        if (query.search) {
            params.set("search", query.search);
        }
        for (const code of query.codes ?? []) {
            params.append("codes", code);
        }
        if (query.limit) {
            params.set("limit", String(query.limit));
        }
        return get<JournalEntry[]>(`/api/journal?${params.toString()}`);
    },
};
