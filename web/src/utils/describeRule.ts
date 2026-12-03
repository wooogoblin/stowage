import type { Category, ClassificationRule } from "@/api/types";
import { i18n } from "@/i18n";
import { extensionGroups } from "@/texts/extensionGroups";
import { knownPatternKeys } from "@/texts/knownPatterns";

const maxListedExtensions = 4;
const maxPatternLength = 40;

function normalize(extensions: string[]): string[] {
    return extensions.map(extension => extension.replace(/^\./, "").toLowerCase());
}

function describeExtensions(extensions: string[]): string {
    const { t } = i18n.global;
    const normalized = normalize(extensions);
    const set = new Set(normalized);
    const group = extensionGroups.find(
        item => item.extensions.length === set.size && item.extensions.every(e => set.has(e))
    );
    if (group) {
        return t(`extensionGroup.${group.key}`);
    }
    const list = normalized.slice(0, maxListedExtensions).join(", ");
    const rest = normalized.length - maxListedExtensions;
    return rest > 0
        ? t("describeRule.filesMore", { list, rest })
        : t("describeRule.files", { list });
}

function describePattern(pattern: string): string {
    const { t } = i18n.global;
    const known = knownPatternKeys[pattern];
    if (known) {
        return t(`knownPattern.${known}`);
    }
    const shown =
        pattern.length > maxPatternLength ? `${pattern.slice(0, maxPatternLength)}…` : pattern;
    return t("describeRule.nameLike", { pattern: shown });
}

export function describeRule(rule: ClassificationRule, categories: Category[]): string {
    const { t } = i18n.global;
    const conditions: string[] = [];
    if (rule.labels.length > 0) {
        conditions.push(
            t("describeRule.label", { labels: rule.labels.join(t("describeRule.or")) })
        );
    }
    if (rule.trackerDomain) {
        conditions.push(t("describeRule.tracker", { domain: rule.trackerDomain }));
    }
    if (rule.extensions.length > 0) {
        conditions.push(
            t("describeRule.share", {
                extensions: describeExtensions(rule.extensions),
                percent: rule.minExtensionSharePercent,
            })
        );
        if (rule.maxMatchingFiles != null) {
            conditions.push(t("describeRule.maxFiles", rule.maxMatchingFiles));
        }
    }
    if (rule.namePattern) {
        conditions.push(describePattern(rule.namePattern));
    }
    const category =
        categories.find(item => item.id === rule.categoryId)?.name ??
        t("describeRule.categoryMissing");
    if (conditions.length === 0) {
        return t("describeRule.noConditions", { category });
    }
    return t("describeRule.sentence", {
        conditions: conditions.join(t("describeRule.and")),
        category,
    });
}
