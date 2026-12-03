import type { MessageSchema } from "@/i18n/en";

export const templateTokens: { token: string; key: keyof MessageSchema["templateToken"] }[] = [
    { token: "{name}", key: "name" },
    { token: "{title}", key: "title" },
    { token: "{season}", key: "season" },
];
