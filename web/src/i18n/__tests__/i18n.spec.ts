import { beforeEach, describe, expect, it } from "vitest";
import { mount } from "@vue/test-utils";
import { Lang, Quasar } from "quasar";
import { i18n, localize, russianPluralRule, searchCodes, setLocale } from "@/i18n";
import StatusBadge from "@/components/StatusBadge.vue";
import ru from "@/i18n/ru";
import { withI18n } from "@/test/i18n";

beforeEach(() => {
    withI18n("ru");
});

describe("language switch", () => {
    it("changes mounted texts, html lang and the Quasar language", async () => {
        const wrapper = mount(StatusBadge, {
            props: { status: "Failed" },
            global: { plugins: [Quasar, withI18n("ru")] },
        });
        expect(wrapper.text()).toBe("Ошибка");

        setLocale("en");
        await wrapper.vm.$nextTick();

        expect(wrapper.text()).toBe("Failed");
        expect(document.documentElement.lang).toBe("en");
        expect(Lang.props.isoName).toBe("en-US");

        setLocale("ru");
        await wrapper.vm.$nextTick();

        expect(wrapper.text()).toBe("Ошибка");
        expect(document.documentElement.lang).toBe("ru");
        expect(Lang.props.isoName).toBe("ru");
    });
});

describe("plural forms", () => {
    it.each([
        [1, "1 файл"],
        [2, "2 файла"],
        [5, "5 файлов"],
        [11, "11 файлов"],
        [21, "21 файл"],
        [22, "22 файла"],
        [0, "0 файлов"],
    ])("ru: %i → %s", (count, expected) => {
        expect(i18n.global.t("common.files", count)).toBe(expected);
    });

    it.each([
        [1, "1 file"],
        [2, "2 files"],
        [5, "5 files"],
        [21, "21 files"],
        [0, "0 files"],
    ])("en: %i → %s", (count, expected) => {
        withI18n();
        expect(i18n.global.t("common.files", count)).toBe(expected);
    });

    it("uses the count argument of a backend text", () => {
        const text = {
            code: "nameMismatch",
            args: { category: "Music", count: "21" },
            message:
                'The path template of category "Music" did not fully match: 21 file(s) kept the original folders.',
        };
        expect(localize(text)).toBe(
            "Шаблон категории «Music» подошёл не полностью: 21 файл сохранил исходную папку."
        );
        withI18n();
        expect(localize(text)).toBe(
            'The path template of category "Music" did not fully match: 21 files kept their original folders.'
        );
    });

    it("falls back to the many form for two choices", () => {
        expect(russianPluralRule(1, 2)).toBe(0);
        expect(russianPluralRule(3, 2)).toBe(1);
    });
});

describe("backend texts", () => {
    it("translates a known code with its arguments", () => {
        expect(localize({ code: "noRuleMatched", args: {}, message: "No rule matched" })).toBe(
            "Ни одно правило не подошло"
        );
    });

    it("shows the message of an unknown code", () => {
        expect(
            localize({
                code: "addedInVersion030",
                args: { path: "Movies" },
                message: "Something new happened to Movies",
            })
        ).toBe("Something new happened to Movies");
    });

    it("translates nested texts in arguments", () => {
        expect(
            localize({
                code: "actionUnavailable",
                args: {},
                nested: {
                    action: { code: "commandRollback", args: {}, message: "Roll back" },
                    status: { code: "statusPlanned", args: {}, message: "Awaiting approval" },
                },
                message:
                    'Action "Roll back" is not available for a torrent in status "Awaiting approval"',
            })
        ).toBe("Действие «Откатить» недоступно для раздачи в статусе «Ждёт подтверждения»");
    });

    it("shows the message when a nested code is unknown", () => {
        expect(
            localize({
                code: "applyStopped",
                args: {},
                nested: { error: { code: "addedLater", args: {}, message: "something new" } },
                message: "Placing stopped: something new",
            })
        ).toBe("Placing stopped: something new");
    });

    it("keeps an argument that looks like a text as it is", () => {
        expect(
            localize({
                code: "transmissionRejected",
                args: { error: '{"code":"statusPlanned","args":{}}' },
                message: 'Transmission rejected the request: {"code":"statusPlanned","args":{}}',
            })
        ).toBe('Transmission отклонил запрос: {"code":"statusPlanned","args":{}}');
    });

    it("keeps plain text from version 0.1.0 as it is", () => {
        expect(
            localize({
                code: "text",
                args: { text: 'Rule "TV episode by season number"' },
                message: 'Rule "TV episode by season number"',
            })
        ).toBe('Rule "TV episode by season number"');
    });

    it("keeps literal braces in a template", () => {
        withI18n();
        expect(localize({ code: "malformedToken", args: {}, message: "" })).toBe(
            "Template has an unclosed or extra curly brace. Write tokens as {name} or {name:00}."
        );
    });
});

describe("journal search codes", () => {
    it("finds codes by words of the current language", () => {
        const codes = searchCodes("Занят");
        expect(codes).toContain("destinationBusy");
        expect(codes).not.toContain("torrentFound");
    });

    it("follows linked messages", () => {
        expect(searchCodes("разложено")).toContain("statusDone");
    });

    it("follows links inside a text", () => {
        i18n.global.setLocaleMessage("ru", {
            ...ru,
            backend: { ...ru.backend, torrentFound: "Найдена раздача, статус @:status.Done." },
        });
        try {
            expect(searchCodes("статус разложено")).toEqual(["torrentFound"]);
        } finally {
            i18n.global.setLocaleMessage("ru", ru);
        }
    });

    it("ignores argument names in templates", () => {
        expect(searchCodes("path")).toEqual([]);
    });

    it("finds literal braces as text", () => {
        expect(searchCodes("{имя:00}")).toEqual(["malformedToken"]);
    });

    it("uses the English dictionary in English", () => {
        withI18n();
        expect(searchCodes("already taken")).toEqual(["destinationBusy"]);
        expect(searchCodes("занят")).toEqual([]);
    });

    it("returns nothing for an empty search", () => {
        expect(searchCodes("  ")).toEqual([]);
    });
});
