import { post } from "./client";
import type { ClassificationRule, PreviewRequest, PreviewResultDto, RulePreviewDto } from "./types";

export const previewApi = {
    preview: (request: PreviewRequest, signal?: AbortSignal) =>
        post<PreviewResultDto>("/api/preview", request, signal),
    rules: (rules: ClassificationRule[], signal?: AbortSignal) =>
        post<RulePreviewDto[]>("/api/preview/rules", { rules }, signal),
};
