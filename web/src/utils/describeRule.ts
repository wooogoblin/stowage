import type { Category, ClassificationRule } from "@/api/types";
import { extensionGroups } from "@/texts/extensionGroups";
import { knownPatternTexts } from "@/texts/knownPatterns";
import { plural, type PluralForms } from "@/utils/plural";

const maxListedExtensions = 4;
const maxPatternLength = 40;

function normalize(extensions: string[]): string[] {
    return extensions.map(extension => extension.replace(/^\./, "").toLowerCase());
}

function describeExtensions(extensions: string[]): string {
    const normalized = normalize(extensions);
    const set = new Set(normalized);
    const group = extensionGroups.find(
        item => item.extensions.length === set.size && item.extensions.every(e => set.has(e))
    );
    if (group) {
        return group.name;
    }
    const listed = normalized.slice(0, maxListedExtensions).join(", ");
    const rest = normalized.length - maxListedExtensions;
    return rest > 0 ? `файлы ${listed} и ещё ${rest}` : `файлы ${listed}`;
}

const sameFilesGenitive: PluralForms = ["такого файла", "таких файлов", "таких файлов"];

function describeMaxFiles(max: number): string {
    return `не больше ${plural(max, sameFilesGenitive)}`;
}

function describePattern(pattern: string): string {
    const known = knownPatternTexts[pattern];
    if (known) {
        return known;
    }
    const shown =
        pattern.length > maxPatternLength ? `${pattern.slice(0, maxPatternLength)}…` : pattern;
    return `имя похоже на «${shown}»`;
}

export function describeRule(rule: ClassificationRule, categories: Category[]): string {
    const conditions: string[] = [];
    if (rule.labels.length > 0) {
        conditions.push(`метка ${rule.labels.join(" или ")}`);
    }
    if (rule.trackerDomain) {
        conditions.push(`трекер ${rule.trackerDomain}`);
    }
    if (rule.extensions.length > 0) {
        conditions.push(
            `${describeExtensions(rule.extensions)} ≥ ${rule.minExtensionSharePercent}%`
        );
        if (rule.maxMatchingFiles != null) {
            conditions.push(describeMaxFiles(rule.maxMatchingFiles));
        }
    }
    if (rule.namePattern) {
        conditions.push(describePattern(rule.namePattern));
    }
    const categoryName =
        categories.find(category => category.id === rule.categoryId)?.name ??
        "категория не найдена";
    if (conditions.length === 0) {
        return `Условий нет, правило не сработает → ${categoryName}`;
    }
    return `Если ${conditions.join(" и ")} → ${categoryName}`;
}
