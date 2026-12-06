export const processingModes = ["DryRun", "Approval", "Automatic"] as const;
export type ProcessingMode = (typeof processingModes)[number];

export const categoryLayouts = ["PreserveStructure", "Flatten", "Template"] as const;
export type CategoryLayout = (typeof categoryLayouts)[number];

export const fileActions = ["Hardlink", "Copy", "Move"] as const;
export type FileAction = (typeof fileActions)[number];

export const collisionPolicies = ["Fail", "Skip", "AddSuffix"] as const;
export type CollisionPolicy = (typeof collisionPolicies)[number];

export const nameMismatchPolicies = ["Skip", "PreserveStructure"] as const;
export type NameMismatchPolicy = (typeof nameMismatchPolicies)[number];

export const cleanupKinds = ["Never", "AfterThreshold", "Immediately"] as const;
export type CleanupKind = (typeof cleanupKinds)[number];

export const skipReasons = [
    "NotWanted",
    "ExtensionFiltered",
    "Extra",
    "TooSmall",
    "InvalidName",
    "TemplateFailed",
] as const;
export type SkipReason = (typeof skipReasons)[number];

export const placementStatuses = [
    "Unclassified",
    "Planned",
    "Applying",
    "Done",
    "Failed",
    "Ignored",
    "RollingBack",
    "RolledBack",
    "CleaningSource",
] as const;
export type PlacementStatus = (typeof placementStatuses)[number];

export const placementFileStates = [
    "Pending",
    "Staged",
    "Installed",
    "Skipped",
    "RolledBack",
] as const;
export type PlacementFileState = (typeof placementFileStates)[number];

export const placementCommandKinds = [
    "Approve",
    "AssignCategory",
    "Retry",
    "Ignore",
    "Rollback",
] as const;
export type PlacementCommandKind = (typeof placementCommandKinds)[number];

export const journalLevels = ["Info", "Warning", "Error"] as const;
export type JournalLevel = (typeof journalLevels)[number];

export interface CleanupPolicy {
    kind: CleanupKind;
    seedDays: number | null;
    ratio: number | null;
}

export interface PathMapping {
    transmissionDownloadDir: string;
    librarySourceDir: string;
}

export interface Category {
    id: string;
    name: string;
    destination: string;
    layout: CategoryLayout;
    template: string;
    namePattern: string;
    matchEachFile: boolean;
    keepSubfolders: boolean;
    nameMismatchPolicy: NameMismatchPolicy;
    action: FileAction;
    collisionPolicy: CollisionPolicy;
    includeExtensions: string[];
    skipExtras: boolean;
    minFileSizeMiB: number;
    cleanup: CleanupPolicy | null;
}

export interface ClassificationRule {
    id: string;
    name: string;
    enabled: boolean;
    categoryId: string;
    labels: string[];
    trackerDomain: string;
    namePattern: string;
    extensions: string[];
    minExtensionSharePercent: number;
    maxMatchingFiles: number | null;
}

export interface TransmissionConnection {
    url: string;
    user: string;
    password: string | null;
}

export interface StowageSettings {
    revision: number;
    transmission: TransmissionConnection;
    mode: ProcessingMode;
    pathMapping: PathMapping;
    pollIntervalSeconds: number;
    defaultCleanup: CleanupPolicy;
    retentionDays: number;
    categories: Category[];
    rules: ClassificationRule[];
}

export interface LocalizedTextDto {
    code: string;
    args: Record<string, string>;
    nested?: Record<string, LocalizedTextDto>;
    message: string;
}

export interface ValidationError extends LocalizedTextDto {
    field: string;
}

export interface PlannedFile {
    source: string;
    destination: string;
    action: FileAction;
    length: number;
}

export interface SkippedFile {
    path: string;
    reason: SkipReason;
    detail: LocalizedTextDto | null;
}

export interface PlacementPlan {
    categoryId: string;
    destinationRoot: string;
    files: PlannedFile[];
    skippedFiles: SkippedFile[];
    coversAllFiles: boolean;
    error: LocalizedTextDto | null;
    warning: LocalizedTextDto | null;
}

export interface JournalEntry {
    id: string;
    time: string;
    level: JournalLevel;
    placementId: string | null;
    torrentName: string;
    message: LocalizedTextDto;
}

export interface HealthDto {
    status: string;
    version: string;
}

export interface StatusDto {
    mode: ProcessingMode;
    transmission: { connected: boolean; error: LocalizedTextDto | null; version: string | null };
    lastScanAt: string | null;
    nextScanAt: string | null;
    counts: Record<PlacementStatus, number>;
}

export interface PlacementSummaryDto {
    id: string;
    torrentName: string;
    status: PlacementStatus;
    categoryId: string | null;
    categoryName: string | null;
    reason: LocalizedTextDto;
    error: LocalizedTextDto | null;
    destinationRoot: string;
    fileCount: number;
    totalBytes: number;
    skippedCount: number;
    sourceRemoved: boolean;
    queuedCommand: PlacementCommandKind | null;
    availableActions: PlacementCommandKind[];
    updatedAt: string;
    planVersion?: string | null;
}

export interface PlacementFileDto {
    source: string;
    destination: string;
    action: FileAction;
    length: number;
    state: PlacementFileState;
    sourceMissing?: boolean;
    destinationMissing?: boolean;
}

export interface PlacementDetailDto extends PlacementSummaryDto {
    action: FileAction;
    coversAllFiles: boolean;
    files: PlacementFileDto[];
    skippedFiles: SkippedFile[];
    journal: JournalEntry[];
    torrentPresent?: boolean;
    plannedCleanup?: CleanupPolicy | null;
    rollbackError?: LocalizedTextDto | null;
}

export interface PlacementCommandRequest {
    kind: PlacementCommandKind;
    categoryId?: string;
    planVersion?: string;
}

export interface PreviewRequest {
    placementId?: string;
    fileName?: string;
    categoryId?: string;
    draftCategory?: Category;
    draftRules?: ClassificationRule[];
}

export interface PreviewResultDto {
    classification: {
        categoryId: string | null;
        ruleName: string | null;
        reason: LocalizedTextDto;
    };
    plan: PlacementPlan | null;
}

export interface RulePreviewDto {
    torrentName: string;
    savedCategoryId: string | null;
    savedRuleName: string | null;
    draftCategoryId: string | null;
    draftRuleName: string | null;
}

export interface CategoryDiagnosticsDto {
    categoryId: string;
    destination: string;
    exists: boolean;
    writable: boolean;
    hardlinkSupported: boolean;
    message: LocalizedTextDto | null;
}

export interface TransmissionDiagnosticsDto {
    ok: boolean;
    text: LocalizedTextDto;
}

export interface DiagnosticsDto {
    transmission: TransmissionDiagnosticsDto;
    source: { path: string; exists: boolean };
    categories: CategoryDiagnosticsDto[];
}

export interface JournalQuery {
    placementId?: string;
    minLevel?: JournalLevel;
    search?: string;
    codes?: string[];
    limit?: number;
}
