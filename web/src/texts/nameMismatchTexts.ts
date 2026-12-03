import type { NameMismatchPolicy } from "@/api/types";

export const nameMismatchTexts: Record<NameMismatchPolicy, string> = {
    Skip: "Не раскладывать — раздача попадёт в «Нужно внимание»",
    PreserveStructure: "Разложить как в раздаче",
};
