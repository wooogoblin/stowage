import { readFileSync } from "node:fs";
import { resolve } from "node:path";
import { describe, expect, it } from "vitest";
import { resolveLinks } from "@/i18n";
import en, { type MessageSchema } from "@/i18n/en";
import ru from "@/i18n/ru";

const repositoryRoot = resolve(import.meta.dirname, "../../../..");

function readBackendSource(path: string): string {
    return readFileSync(resolve(repositoryRoot, path), "utf8");
}

function placeholderNames(template: string): string[] {
    return [
        ...new Set([...template.matchAll(/\{([A-Za-z][A-Za-z0-9]*)\}/g)].map(match => match[1])),
    ].sort();
}

function literalBraceNames(template: string): string[] {
    return [...template.matchAll(/\{'\{'\}(\w+)/g)].map(match => match[1]);
}

const codeByConstant = new Map(
    [
        ...readBackendSource("src/Stowage.Core/Texts/TextCodes.cs").matchAll(
            /public const string (\w+) = "(\w+)";/g
        ),
    ].map(match => [match[1], match[2]] as const)
);

const englishTemplates = new Map(
    [
        ...readBackendSource("src/Stowage.Core/Texts/EnglishTexts.cs").matchAll(
            /\[TextCodes\.(\w+)\] =\s*"((?:[^"\\]|\\.)*)"/g
        ),
    ].map(match => [codeByConstant.get(match[1]) ?? match[1], match[2]] as const)
);

const backendCodes = [...codeByConstant.values()].sort();

function backendArguments(): Record<string, string[]> {
    return Object.fromEntries(
        backendCodes.map(code => {
            const literal = literalBraceNames(
                en.backend[code as keyof MessageSchema["backend"]] ?? ""
            );
            return [
                code,
                placeholderNames(englishTemplates.get(code) ?? "").filter(
                    name => !literal.includes(name)
                ),
            ];
        })
    );
}

function dictionaryArguments(dictionary: MessageSchema): Record<string, string[]> {
    return Object.fromEntries(
        Object.entries(dictionary.backend).map(([code, template]) => [
            code,
            placeholderNames(resolveLinks(template, dictionary).replace(/\{'[^']*'\}/g, "")),
        ])
    );
}

describe("backend texts", () => {
    it("reads an English template for every backend code", () => {
        expect([...englishTemplates.keys()].sort()).toEqual(backendCodes);
    });

    it.each([
        ["en", en],
        ["ru", ru],
    ])("%s has a text for every backend code and no other", (_, dictionary) => {
        expect(Object.keys(dictionary.backend).sort()).toEqual(backendCodes);
    });

    it.each([
        ["en", en],
        ["ru", ru],
    ])("%s uses the same arguments as the backend templates", (_, dictionary) => {
        expect(dictionaryArguments(dictionary)).toEqual(backendArguments());
    });
});
