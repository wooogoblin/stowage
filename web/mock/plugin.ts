import type { IncomingMessage, ServerResponse } from "node:http";
import type { Plugin } from "vite";
import { journalLevels, placementStatuses } from "../src/api/types";
import type {
    Category,
    LocalizedTextDto,
    ClassificationRule,
    DiagnosticsDto,
    JournalEntry,
    PlacementCommandKind,
    PlacementDetailDto,
    PlacementFileDto,
    PlacementPlan,
    PlacementSummaryDto,
    PlannedFile,
    PreviewRequest,
    PreviewResultDto,
    ProcessingMode,
    RulePreviewDto,
    SkippedFile,
    StatusDto,
    StowageSettings,
    TransmissionConnection,
    TransmissionDiagnosticsDto,
    ValidationError,
} from "../src/api/types";
import { extractGroupNames } from "../src/utils/namePatternGroups";
import {
    createJournal,
    createPlacements,
    createSettings,
    programsId,
    type MockFile,
    type MockPlacement,
} from "./data";
import { matchesSearch, text, validation } from "./texts";

const password = "stowage";
const transmissionVersion = "4.1.4";
const knownFolders = new Set(createSettings().categories.map(category => category.destination));
const cookieName = "stowage_mock";
const executionDelayMs = 1000;

interface Classified {
    categoryId: string | null;
    ruleName: string | null;
    reason: LocalizedTextDto;
}

interface Subject {
    name: string;
    labels: string[];
    tracker: string;
    files: MockFile[];
}

const settingsState = { value: createSettings() };
const placements: MockPlacement[] = createPlacements();
const journal: JournalEntry[] = createJournal(placements);
const state = {
    lastScanAt: new Date(Date.now() - 2 * 60000).toISOString(),
};
const pendingCommands = new Set<ReturnType<typeof setTimeout>>();

function resetState(): void {
    pendingCommands.forEach(timer => clearTimeout(timer));
    pendingCommands.clear();
    settingsState.value = createSettings();
    placements.splice(0, placements.length, ...createPlacements());
    journal.splice(0, journal.length, ...createJournal(placements));
    state.lastScanAt = new Date(Date.now() - 2 * 60000).toISOString();
}

function extensionOf(path: string): string {
    const name = path.split("/").pop() ?? "";
    const dot = name.lastIndexOf(".");
    return dot >= 0 ? name.slice(dot + 1).toLowerCase() : "";
}

function isExtra(path: string): boolean {
    return (
        /(^|[/._ -])(samples?|trailers?)([/._ -]|$)/i.test(path) ||
        ["nfo", "txt", "sfv", "diz", "url", "jpg", "png"].includes(extensionOf(path))
    );
}

function toJsPattern(pattern: string): string {
    return pattern.replace(/^\(\?i\)/, "").replace(/\(\?<(?:title|season)>/g, "(");
}

function matchesRule(subject: Subject, rule: ClassificationRule): boolean {
    const hasCondition =
        rule.labels.length > 0 ||
        !!rule.trackerDomain ||
        !!rule.namePattern ||
        rule.extensions.length > 0;
    if (!hasCondition) {
        return false;
    }
    if (rule.labels.length > 0) {
        const wanted = rule.labels.map(label => label.toLowerCase());
        if (!subject.labels.some(label => wanted.includes(label.toLowerCase()))) {
            return false;
        }
    }
    if (rule.trackerDomain) {
        const domain = rule.trackerDomain.toLowerCase();
        if (subject.tracker !== domain && !subject.tracker.endsWith(`.${domain}`)) {
            return false;
        }
    }
    if (rule.namePattern) {
        let regex: RegExp;
        try {
            regex = new RegExp(toJsPattern(rule.namePattern), "iu");
        } catch {
            return false;
        }
        if (!regex.test(subject.name) && !subject.files.some(file => regex.test(file.path))) {
            return false;
        }
    }
    if (rule.extensions.length > 0) {
        const extensions = rule.extensions.map(item => item.replace(/^\./, "").toLowerCase());
        const total = subject.files.reduce((sum, file) => sum + file.length, 0);
        const matching = subject.files.filter(file => extensions.includes(extensionOf(file.path)));
        const matchingSize = matching.reduce((sum, file) => sum + file.length, 0);
        if (total === 0 || (matchingSize / total) * 100 < rule.minExtensionSharePercent) {
            return false;
        }
        if (
            rule.maxMatchingFiles != null &&
            matching.filter(file => !isExtra(file.path)).length > rule.maxMatchingFiles
        ) {
            return false;
        }
    }
    return true;
}

function classify(subject: Subject, rules: ClassificationRule[]): Classified {
    const found = rules.find(rule => rule.enabled && matchesRule(subject, rule));
    if (!found) {
        return {
            categoryId: null,
            ruleName: null,
            reason: text("noRuleMatched"),
        };
    }
    return {
        categoryId: found.categoryId,
        ruleName: found.name,
        reason: text("ruleMatched", { rule: found.name }),
    };
}

function subjectOf(placement: MockPlacement): Subject {
    return {
        name: placement.torrentName,
        labels: placement.labels,
        tracker: placement.tracker,
        files: placement.files,
    };
}

function titleOf(name: string): string {
    const marker = /[. _-]S\d{1,2}|[. _-]Season/i.exec(name);
    return (marker ? name.slice(0, marker.index) : name).replace(/[._]/g, " ").trim();
}

const tokenPattern = /\{([A-Za-z][A-Za-z0-9]*)(:00)?\}/g;

interface Rendered {
    path?: string;
    error?: LocalizedTextDto;
    showFolder?: string;
}

function withoutYears(name: string): string {
    const years = String.raw`(?:19|20)\d{2}(?:\s*[-–—]\s*(?:(?:19|20)\d{2})?)?`;
    return (
        name.replace(new RegExp(String.raw`^\s*(?:\[${years}\]|\(${years}\))[ ._-]*`), "") || name
    );
}

function normalizeValue(value: string): string {
    return value.replace(/[._]/g, " ").replace(/^[ -]+|[ -]+$/g, "");
}

function renderTemplate(category: Category, torrentName: string, filePath: string): Rendered {
    const values = new Map<string, string>();
    let subject = filePath;
    if (category.namePattern) {
        subject = category.matchEachFile ? filePath : torrentName;
        const match = new RegExp(category.namePattern.replace(/^\(\?i\)/, ""), "i").exec(subject);
        if (!match) {
            return {
                error: text("namePatternMismatch", { name: subject, category: category.name }),
            };
        }
        for (const [name, raw] of Object.entries(match.groups ?? {})) {
            const value = normalizeValue(raw ?? "");
            if (value) {
                values.set(name, value);
            }
        }
    }
    if (!values.has("name")) {
        values.set("name", torrentName);
    }
    if (!values.has("title")) {
        values.set("title", titleOf(withoutYears(torrentName)));
    }
    const season = /S(\d{1,2})/i.exec(filePath) ?? /Season[ ._](\d{1,2})/i.exec(filePath);
    if (season && !values.has("season")) {
        values.set("season", String(Number(season[1])));
    }
    let failure: LocalizedTextDto | undefined;
    let showFolder: string | undefined;
    const path = category.template.replace(
        tokenPattern,
        (_all, name: string, padded: string | undefined, offset: number) => {
            const value = values.get(name);
            if (failure) {
                return "";
            }
            if (value === undefined) {
                failure = text("tokenNoValue", { token: `{${name}}`, name: subject });
                const folder = category.template.slice(0, offset).split("/").slice(0, -1).join("/");
                if (name === "season" && folder.includes("{title}")) {
                    showFolder = renderTemplate(
                        { ...category, template: folder },
                        torrentName,
                        filePath
                    ).path;
                }
                return "";
            }
            if (padded) {
                if (!/^\d+$/.test(value)) {
                    failure = text("tokenNotNumber", { token: `{${name}}`, value });
                    return "";
                }
                return String(Number(value)).padStart(2, "0");
            }
            return value.replace(/[/\\:]/g, "_");
        }
    );
    return failure ? { error: failure, showFolder } : { path };
}

function buildPlan(subject: Subject, category: Category): PlacementPlan {
    if (!category.destination) {
        return {
            categoryId: category.id,
            destinationRoot: "",
            files: [],
            skippedFiles: [],
            coversAllFiles: false,
            error: text("categoryDestinationMissing", { category: category.name }),
            warning: null,
        };
    }
    const files: PlannedFile[] = [];
    const skipped: SkippedFile[] = [];
    let preserved = 0;
    const extensions = category.includeExtensions.map(item =>
        item.replace(/^\./, "").toLowerCase()
    );
    for (const file of subject.files) {
        if (extensions.length > 0 && !extensions.includes(extensionOf(file.path))) {
            skipped.push({
                path: file.path,
                reason: "ExtensionFiltered",
                detail: null,
            });
            continue;
        }
        if (category.skipExtras && isExtra(file.path)) {
            skipped.push({ path: file.path, reason: "Extra", detail: null });
            continue;
        }
        if (file.length < category.minFileSizeMiB * 1024 * 1024) {
            skipped.push({ path: file.path, reason: "TooSmall", detail: null });
            continue;
        }
        const baseName = file.path.split("/").pop() ?? file.path;
        let relative = file.path;
        if (category.layout === "Flatten") {
            relative = baseName;
        } else if (category.layout === "Template") {
            const rendered = renderTemplate(category, subject.name, file.path);
            if (rendered.error === undefined) {
                const tail = category.keepSubfolders
                    ? file.path.slice(file.path.indexOf("/") + 1)
                    : baseName;
                relative = `${rendered.path}/${tail}`;
            } else if (category.nameMismatchPolicy === "PreserveStructure") {
                if (rendered.showFolder && file.path.includes("/")) {
                    relative = `${rendered.showFolder}/${file.path.slice(file.path.indexOf("/") + 1)}`;
                }
                preserved++;
            } else {
                skipped.push({
                    path: file.path,
                    reason: "TemplateFailed",
                    detail: rendered.error,
                });
                continue;
            }
        }
        files.push({
            source: `${settingsState.value.pathMapping.librarySourceDir}/${file.path}`,
            destination: `${category.destination}/${relative}`,
            action: category.action === "Move" ? "Hardlink" : category.action,
            length: file.length,
        });
    }
    return {
        categoryId: category.id,
        destinationRoot: category.destination,
        files,
        skippedFiles: skipped,
        coversAllFiles: skipped.length === 0,
        error:
            files.length === 0
                ? (skipped.find(item => item.reason === "TemplateFailed")?.detail ??
                  text("allFilesFiltered"))
                : null,
        warning:
            preserved > 0
                ? text("nameMismatch", { category: category.name, count: String(preserved) })
                : null,
    };
}

function availableActions(placement: MockPlacement, mode: ProcessingMode): PlacementCommandKind[] {
    const hasInstalled = placement.fileState === "Staged" || placement.fileState === "Installed";
    const status = placement.status;
    const result: PlacementCommandKind[] = [];
    if (placement.queuedCommand) {
        return result;
    }
    if (status === "Planned" && mode !== "DryRun") {
        result.push("Approve");
    }
    if (
        ["Unclassified", "Planned", "Failed", "Ignored", "RolledBack"].includes(status) &&
        !hasInstalled
    ) {
        result.push("AssignCategory");
    }
    if (
        ["Failed", "RolledBack", "Ignored"].includes(status) &&
        (!hasInstalled || mode !== "DryRun")
    ) {
        result.push("Retry");
    }
    if (["Unclassified", "Planned", "Failed", "RolledBack"].includes(status) && !hasInstalled) {
        result.push("Ignore");
    }
    if (
        ["Done", "Failed"].includes(status) &&
        hasInstalled &&
        !placement.sourceRemoved &&
        mode !== "DryRun"
    ) {
        result.push("Rollback");
    }
    return result;
}

function categoryName(id: string | null): string | null {
    return settingsState.value.categories.find(category => category.id === id)?.name ?? null;
}

function toSummary(p: MockPlacement): PlacementSummaryDto {
    const skippedCount = p.skippedFiles.length;
    const wanted =
        p.status === "Unclassified"
            ? []
            : p.files.filter(file => !p.skippedFiles.some(skipped => skipped.path === file.path));
    return {
        id: p.id,
        torrentName: p.torrentName,
        status: p.status,
        categoryId: p.categoryId,
        categoryName: categoryName(p.categoryId),
        reason: p.reason,
        error: p.error,
        destinationRoot: p.destinationRoot,
        fileCount: wanted.length,
        totalBytes: wanted.reduce((sum, file) => sum + file.length, 0),
        skippedCount,
        sourceRemoved: p.sourceRemoved,
        queuedCommand: p.queuedCommand,
        availableActions: availableActions(p, settingsState.value.mode),
        updatedAt: p.updatedAt,
    };
}

function toDetail(p: MockPlacement): PlacementDetailDto {
    const category = settingsState.value.categories.find(item => item.id === p.categoryId);
    const skippedPaths = p.skippedFiles.map(item => item.path);
    const planned = p.status === "Unclassified" ? [] : p.files;
    const files: PlacementFileDto[] = planned
        .filter(file => !skippedPaths.includes(file.path))
        .map(file => ({
            source: `${settingsState.value.pathMapping.librarySourceDir}/${file.path}`,
            destination: `${p.destinationRoot}/${file.path.split("/").pop()}`,
            action: category?.action === "Move" ? "Hardlink" : (category?.action ?? "Hardlink"),
            length: file.length,
            state: p.fileState,
        }));
    const action = category?.action ?? "Hardlink";
    const coversAllFiles = p.skippedFiles.length === 0;
    const hasUnplacedFiles = !coversAllFiles || files.some(file => file.state === "Skipped");
    const cleanup = category?.cleanup ?? settingsState.value.defaultCleanup;
    return {
        ...toSummary(p),
        action,
        coversAllFiles,
        cleanupBlocked:
            p.status === "Done" &&
            !p.sourceRemoved &&
            hasUnplacedFiles &&
            (action === "Move" || cleanup.kind !== "Never"),
        files,
        skippedFiles: p.skippedFiles,
        journal: journal.filter(entry => entry.placementId === p.id),
        availableActions: availableActions(p, settingsState.value.mode),
    };
}

function addJournal(
    level: JournalEntry["level"],
    message: LocalizedTextDto,
    p: MockPlacement
): void {
    journal.unshift({
        id: crypto.randomUUID(),
        time: new Date().toISOString(),
        level,
        placementId: p.id,
        torrentName: p.torrentName,
        message,
    });
}

function applyCommand(
    p: MockPlacement,
    kind: PlacementCommandKind,
    categoryId: string | null
): void {
    p.queuedCommand = null;
    p.updatedAt = new Date().toISOString();
    if (kind === "Approve") {
        p.status = "Done";
        p.fileState = "Installed";
        addJournal(
            "Info",
            text("applyDone", { installed: String(p.files.length), skipped: "0" }),
            p
        );
    } else if (kind === "AssignCategory" && categoryId) {
        const category = settingsState.value.categories.find(item => item.id === categoryId);
        if (category) {
            const plan = buildPlan(subjectOf(p), category);
            p.categoryId = category.id;
            p.status = "Planned";
            p.error = null;
            p.reason = text("categoryChosenManually");
            p.destinationRoot = `${category.destination}/${titleOf(p.torrentName)}`;
            p.skippedFiles = plan.skippedFiles;
            addJournal("Info", text("categoryAssigned", { category: category.name }), p);
        }
    } else if (kind === "Retry") {
        p.status = p.fileState === "Installed" ? "Done" : "Planned";
        p.error = null;
        addJournal("Info", text("planUpdated"), p);
    } else if (kind === "Ignore") {
        p.status = "Ignored";
        p.reason = text("ignoredManually");
        addJournal("Info", text("ignoredManually"), p);
    } else if (kind === "Rollback") {
        p.status = "RolledBack";
        p.fileState = "RolledBack";
        addJournal("Info", text("rollbackDone"), p);
    }
}

function enqueue(p: MockPlacement, kind: PlacementCommandKind, categoryId: string | null): void {
    p.queuedCommand = kind;
    const timer = setTimeout(() => {
        pendingCommands.delete(timer);
        applyCommand(p, kind, categoryId);
    }, executionDelayMs);
    pendingCommands.add(timer);
}

const commandCodes = {
    Approve: "commandApprove",
    AssignCategory: "commandAssignCategory",
    Retry: "commandRetry",
    Ignore: "commandIgnore",
    Rollback: "commandRollback",
} as const;

const statusCodes = {
    Unclassified: "statusUnclassified",
    Planned: "statusPlanned",
    Applying: "statusApplying",
    Done: "statusDone",
    Failed: "statusFailed",
    Ignored: "statusIgnored",
    RollingBack: "statusRollingBack",
    RolledBack: "statusRolledBack",
    CleaningSource: "statusCleaningSource",
} as const;

function statusDto(): StatusDto {
    const counts = Object.fromEntries(
        placementStatuses.map(status => [status, 0])
    ) as StatusDto["counts"];
    placements.forEach(p => counts[p.status]++);
    return {
        mode: settingsState.value.mode,
        transmission: { connected: true, error: null, version: "4.1.0 (mock)" },
        lastScanAt: state.lastScanAt,
        nextScanAt: new Date(
            new Date(state.lastScanAt).getTime() + settingsState.value.pollIntervalSeconds * 1000
        ).toISOString(),
        counts,
    };
}

function diagnosticsDto(): DiagnosticsDto {
    return {
        transmission: { ok: true, text: text("transmissionVersion", { version: "4.1.0 (mock)" }) },
        source: {
            path: settingsState.value.pathMapping.librarySourceDir,
            exists: true,
        },
        categories: settingsState.value.categories
            .filter(category => category.destination)
            .map(category => {
                const exists = knownFolders.has(category.destination);
                const broken = category.id === programsId;
                const problem = broken ? text("crossDevice") : null;
                return {
                    categoryId: category.id,
                    destination: category.destination,
                    exists,
                    writable: exists,
                    hardlinkSupported: exists && !broken,
                    message: exists
                        ? problem
                        : text("destinationDirNotFound", { path: category.destination }),
                };
            }),
    };
}

function validateTemplateFields(category: Category, field: string): ValidationError[] {
    const errors: ValidationError[] = [];
    const patternField = `${field}.namePattern`;
    const templateField = `${field}.template`;
    let groups: string[] | null = [];
    if (category.namePattern) {
        try {
            new RegExp(category.namePattern.replace(/^\(\?i\)/, ""), "i");
        } catch (e) {
            groups = null;
            errors.push(
                validation(patternField, "patternNotCompiled", { error: (e as Error).message })
            );
        }
        for (const match of category.namePattern.matchAll(/\(\?<([^>!=][^>]*)>/g)) {
            if (!/^[A-Za-z][A-Za-z0-9]*$/.test(match[1])) {
                errors.push(validation(patternField, "groupNameInvalid", { group: match[1] }));
            }
        }
        if (groups) {
            groups = extractGroupNames(category.namePattern);
        }
    }
    if (groups === null) {
        return errors;
    }
    const known = [...new Set(["name", "title", "season", ...groups])];
    for (const match of category.template.matchAll(tokenPattern)) {
        if (!known.includes(match[1])) {
            errors.push(
                validation(templateField, "unknownToken", {
                    token: `{${match[1]}}`,
                    allowed: known.map(name => `{${name}}`).join(", "),
                })
            );
            return errors;
        }
    }
    if (/[{}]/.test(category.template.replace(tokenPattern, ""))) {
        errors.push(validation(templateField, "malformedToken"));
    } else if (!category.template) {
        errors.push(validation(templateField, "pathNotSet"));
    }
    return errors;
}

function normalizeTransmissionUrl(url: string): string {
    const trimmed = url.trim();
    if (!trimmed) {
        return "";
    }
    const absolute = trimmed.includes("://") ? trimmed : `http://${trimmed}`;
    const authorityStart = absolute.indexOf("://") + 3;
    const pathOffset = absolute.slice(authorityStart).search(/[/?#]/);
    if (pathOffset < 0) {
        return `${absolute}/transmission/rpc`;
    }
    const pathStart = authorityStart + pathOffset;
    const queryOffset = absolute.slice(pathStart).search(/[?#]/);
    const pathLength = queryOffset < 0 ? absolute.length - pathStart : queryOffset;
    if (pathLength > 1) {
        return absolute;
    }
    return `${absolute.slice(0, pathStart)}/transmission/rpc${absolute.slice(pathStart + pathLength)}`;
}

function hasCredentialsInUrl(url: string): boolean {
    const parsed = new URL(url);
    return parsed.username !== "" || parsed.password !== "";
}

function isValidTransmissionUrl(url: string): boolean {
    try {
        const parsed = new URL(url);
        return (
            (parsed.protocol === "http:" || parsed.protocol === "https:") &&
            parsed.hostname !== "" &&
            !/[?#]/.test(url)
        );
    } catch {
        return false;
    }
}

function validateTransmission(connection: TransmissionConnection): ValidationError[] {
    const errors: ValidationError[] = [];
    if (connection.url && !isValidTransmissionUrl(connection.url)) {
        errors.push(validation("transmission.url", "transmissionUrlInvalid"));
    } else if (connection.url && hasCredentialsInUrl(connection.url)) {
        errors.push(validation("transmission.url", "transmissionUrlCredentials"));
    }
    if (!connection.user && connection.password) {
        errors.push(validation("transmission.user", "passwordWithoutUser"));
    }
    return errors;
}

function resolveConnection(draft: TransmissionConnection): TransmissionConnection {
    return {
        url: normalizeTransmissionUrl(draft.url ?? ""),
        user: draft.user ?? "",
        password: draft.password ?? settingsState.value.transmission.password,
    };
}

function publicSettings(settings: StowageSettings): StowageSettings {
    return {
        ...settings,
        transmission: {
            ...settings.transmission,
            password: settings.transmission.password ? null : "",
        },
    };
}

function testTransmission(connection: TransmissionConnection): TransmissionDiagnosticsDto {
    if (!connection.url) {
        return { ok: false, text: text("transmissionUrlNotSet") };
    }
    const host = new URL(connection.url);
    if (host.hostname === "unreachable") {
        return {
            ok: false,
            text: text("transmissionUnavailable", {
                error: `Name or service not known (${host.host})`,
            }),
        };
    }
    if (connection.password === "wrong") {
        return { ok: false, text: text("transmissionUnauthorized") };
    }
    return { ok: true, text: text("transmissionVersion", { version: transmissionVersion }) };
}

function validateSettings(settings: StowageSettings): ValidationError[] {
    const errors: ValidationError[] = [...validateTransmission(settings.transmission)];
    if (settings.pollIntervalSeconds < 10 || settings.pollIntervalSeconds > 3600) {
        errors.push(validation("pollIntervalSeconds", "pollIntervalRange"));
    }
    settings.categories.forEach((category, index) => {
        if (!category.name.trim()) {
            errors.push(validation(`categories[${index}].name`, "categoryNameRequired"));
        }
        if (category.destination.startsWith("/")) {
            errors.push(
                validation(`categories[${index}].destination`, "pathEmptySegment", {
                    path: category.destination,
                })
            );
        }
        if (category.layout === "Template") {
            errors.push(...validateTemplateFields(category, `categories[${index}]`));
        }
    });
    settings.rules.forEach((rule, index) => {
        if (!rule.name.trim()) {
            errors.push(validation(`rules[${index}].name`, "ruleNameRequired"));
        }
    });
    return errors;
}

function previewFor(request: PreviewRequest): PreviewResultDto {
    const settings = settingsState.value;
    const found = request.placementId
        ? placements.find(p => p.id === request.placementId)
        : undefined;
    const subject: Subject = found
        ? subjectOf(found)
        : {
              name: request.fileName ?? "",
              labels: [],
              tracker: "",
              files: [{ path: request.fileName ?? "", length: 1024 ** 3 }],
          };
    const classification = classify(subject, request.draftRules ?? settings.rules);
    const category =
        request.draftCategory ??
        settings.categories.find(
            item => item.id === (request.categoryId ?? classification.categoryId)
        );
    return {
        classification,
        plan: category ? buildPlan(subject, category) : null,
    };
}

function rulesPreview(rules: ClassificationRule[]): RulePreviewDto[] {
    return placements.map(p => {
        const saved = classify(subjectOf(p), settingsState.value.rules);
        const draft = classify(subjectOf(p), rules);
        return {
            torrentName: p.torrentName,
            savedCategoryId: saved.categoryId,
            savedRuleName: saved.ruleName,
            draftCategoryId: draft.categoryId,
            draftRuleName: draft.ruleName,
        };
    });
}

function send(
    res: ServerResponse,
    status: number,
    body?: unknown,
    headers: Record<string, string> = {}
): void {
    if (body === undefined) {
        res.writeHead(status, headers);
        res.end();
        return;
    }
    res.writeHead(status, {
        "Content-Type": "application/json; charset=utf-8",
        ...headers,
    });
    res.end(JSON.stringify(body));
}

function readBody(req: IncomingMessage): Promise<unknown> {
    return new Promise(resolve => {
        const chunks: Buffer[] = [];
        req.on("data", chunk => chunks.push(chunk as Buffer));
        req.on("end", () => {
            const text = Buffer.concat(chunks).toString("utf-8");
            try {
                resolve(text ? JSON.parse(text) : undefined);
            } catch {
                resolve(undefined);
            }
        });
    });
}

async function handle(req: IncomingMessage, res: ServerResponse): Promise<void> {
    const url = new URL(
        (req as IncomingMessage & { originalUrl?: string }).originalUrl ?? req.url ?? "/",
        "http://localhost"
    );
    const path = url.pathname;
    const method = req.method ?? "GET";
    const authenticated = (req.headers.cookie ?? "").includes(`${cookieName}=1`);

    if (method !== "GET" && req.headers["x-stowage-request"] !== "1") {
        send(res, 403);
        return;
    }
    if (path === "/api/__mock/reset" && method === "POST") {
        resetState();
        send(res, 204);
        return;
    }
    if (path === "/api/health" && method === "GET") {
        send(res, 200, { status: "healthy", version: "0.1.0-mock" });
        return;
    }
    if (path === "/api/auth/login" && method === "POST") {
        const body = (await readBody(req)) as { password?: string } | undefined;
        if (body?.password === password) {
            send(res, 204, undefined, {
                "Set-Cookie": `${cookieName}=1; Path=/; HttpOnly; SameSite=Strict`,
            });
        } else {
            send(res, 401);
        }
        return;
    }
    if (!authenticated) {
        send(res, 401);
        return;
    }
    if (path === "/api/auth/logout" && method === "POST") {
        send(res, 204, undefined, {
            "Set-Cookie": `${cookieName}=; Path=/; Max-Age=0`,
        });
    } else if (path === "/api/auth/me") {
        send(res, 204);
    } else if (path === "/api/status") {
        send(res, 200, statusDto());
    } else if (path === "/api/scan" && method === "POST") {
        state.lastScanAt = new Date().toISOString();
        send(res, 202);
    } else if (path === "/api/placements" && method === "GET") {
        const search = (url.searchParams.get("search") ?? "").toLowerCase();
        const status = url.searchParams.get("status");
        send(
            res,
            200,
            placements
                .filter(
                    p =>
                        (!status || p.status === status) &&
                        p.torrentName.toLowerCase().includes(search)
                )
                .map(toSummary)
        );
    } else if (path === "/api/placements/approve-all" && method === "POST") {
        if (settingsState.value.mode === "DryRun") {
            send(res, 400, {
                errors: [
                    validation(
                        "",
                        "actionUnavailable",
                        {},
                        { action: text("commandApprove"), status: text("statusPlanned") }
                    ),
                ],
            });
            return;
        }
        const planned = placements.filter(p => p.status === "Planned" && !p.queuedCommand);
        planned.forEach(p => enqueue(p, "Approve", null));
        send(res, 202, { count: planned.length });
    } else if (/^\/api\/placements\/[^/]+\/commands$/.test(path) && method === "POST") {
        const id = path.split("/")[3];
        const target = placements.find(p => p.id === id);
        const body = (await readBody(req)) as
            { kind: PlacementCommandKind; categoryId?: string } | undefined;
        if (!target) {
            send(res, 404);
        } else if (
            !body ||
            !availableActions(target, settingsState.value.mode).includes(body.kind)
        ) {
            send(res, 400, {
                errors: [
                    validation(
                        "",
                        "actionUnavailable",
                        {},
                        {
                            action: text(commandCodes[body?.kind ?? "Approve"]),
                            status: text(statusCodes[target.status]),
                        }
                    ),
                ],
            });
        } else if (body.kind === "AssignCategory" && !body.categoryId) {
            send(res, 400, { errors: [validation("categoryId", "categoryNotFound")] });
        } else {
            enqueue(target, body.kind, body.categoryId ?? null);
            send(res, 202);
        }
    } else if (/^\/api\/placements\/[^/]+$/.test(path) && method === "GET") {
        const target = placements.find(p => p.id === path.split("/")[3]);
        if (target) {
            send(res, 200, toDetail(target));
        } else {
            send(res, 404);
        }
    } else if (path === "/api/settings" && method === "GET") {
        send(res, 200, publicSettings(settingsState.value));
    } else if (path === "/api/settings" && method === "PUT") {
        const body = (await readBody(req)) as StowageSettings;
        if (body.revision !== settingsState.value.revision) {
            send(res, 409, text("settingsConflict"));
            return;
        }
        const resolved = {
            ...body,
            transmission: resolveConnection(body.transmission),
        };
        const errors = validateSettings(resolved);
        if (errors.length > 0) {
            send(res, 400, { errors });
            return;
        }
        settingsState.value = { ...resolved, revision: body.revision + 1 };
        send(res, 200, publicSettings(settingsState.value));
    } else if (path === "/api/settings/transmission/test" && method === "POST") {
        const body = (await readBody(req)) as TransmissionConnection | undefined;
        const connection = resolveConnection(body ?? { url: "", user: "", password: null });
        const errors = validateTransmission(connection);
        if (errors.length > 0) {
            send(res, 400, { errors });
            return;
        }
        send(res, 200, testTransmission(connection));
    } else if (path === "/api/settings/export") {
        const exported = {
            ...settingsState.value,
            transmission: {
                ...settingsState.value.transmission,
                password: null,
            },
        };
        send(res, 200, exported, {
            "Content-Disposition": 'attachment; filename="stowage-settings.json"',
        });
    } else if (path === "/api/settings/import" && method === "POST") {
        const body = (await readBody(req)) as StowageSettings | undefined;
        if (!body || !Array.isArray(body.categories) || !Array.isArray(body.rules)) {
            send(res, 400, {
                errors: [
                    validation("", "notSettingsFile", {
                        error: "categories and rules are missing",
                    }),
                ],
            });
            return;
        }
        if (!body.transmission) {
            send(res, 400, {
                errors: [validation("transmission", "valueNotSet")],
            });
            return;
        }
        const resolved = {
            ...body,
            transmission: resolveConnection(body.transmission),
        };
        const errors = validateSettings(resolved);
        if (errors.length > 0) {
            send(res, 400, { errors });
            return;
        }
        settingsState.value = {
            ...resolved,
            revision: settingsState.value.revision + 1,
        };
        send(res, 200, publicSettings(settingsState.value));
    } else if (path === "/api/preview" && method === "POST") {
        const body = (await readBody(req)) as PreviewRequest;
        const errors = body.draftCategory
            ? validateSettings({
                  ...settingsState.value,
                  categories: [body.draftCategory],
                  rules: [],
              })
            : [];
        if (errors.length > 0) {
            send(res, 400, { errors });
            return;
        }
        send(res, 200, previewFor(body));
    } else if (path === "/api/preview/rules" && method === "POST") {
        const body = (await readBody(req)) as { rules: ClassificationRule[] };
        send(res, 200, rulesPreview(body.rules));
    } else if (path === "/api/diagnostics") {
        send(res, 200, diagnosticsDto());
    } else if (path === "/api/journal") {
        const placementId = url.searchParams.get("placementId");
        const minLevel = url.searchParams.get("minLevel");
        const search = url.searchParams.get("search") ?? "";
        const codes = url.searchParams.getAll("codes");
        const limit = Number(url.searchParams.get("limit") ?? 200);
        const minIndex = minLevel
            ? journalLevels.indexOf(minLevel as (typeof journalLevels)[number])
            : 0;
        send(
            res,
            200,
            journal
                .filter(
                    entry =>
                        (!placementId || entry.placementId === placementId) &&
                        journalLevels.indexOf(entry.level) >= minIndex &&
                        matchesSearch(entry.message, entry.torrentName, search, codes)
                )
                .slice(0, limit)
        );
    } else {
        send(res, 404);
    }
}

export function mockApiPlugin(): Plugin {
    return {
        name: "stowage-mock-api",
        apply: "serve",
        configureServer(server) {
            server.middlewares.use("/api", (req, res) => {
                void handle(req, res);
            });
        },
    };
}
