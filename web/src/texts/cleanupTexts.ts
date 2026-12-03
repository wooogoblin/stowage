import type { CleanupKind } from "@/api/types";

export const cleanupTexts: Record<CleanupKind, string> = {
    Never: "Никогда",
    AfterThreshold: "После порога",
    Immediately: "Сразу после раскладки",
};
