import { beforeEach, describe, expect, it } from "vitest";
import { formatBytes } from "../formatBytes";
import { formatDateTime } from "../formatDateTime";
import { formatRelativeTime } from "../formatRelativeTime";
import { withI18n } from "@/test/i18n";

beforeEach(() => {
    withI18n();
});

const nbsp = String.fromCharCode(160);

describe("formatBytes", () => {
    it("formats bytes in gigabytes", () => {
        expect(formatBytes(44.3 * 1024 ** 3)).toBe(`44.3${nbsp}GB`);
    });

    it("formats small values in bytes", () => {
        expect(formatBytes(512)).toBe(`512${nbsp}B`);
    });

    it("formats megabytes and kilobytes", () => {
        expect(formatBytes(6.1 * 1024 ** 2)).toBe(`6.1${nbsp}MB`);
        expect(formatBytes(2048)).toBe(`2${nbsp}KB`);
    });

    it("formats terabytes and does not go further", () => {
        expect(formatBytes(3 * 1024 ** 4)).toBe(`3${nbsp}TB`);
        expect(formatBytes(2048 * 1024 ** 4)).toBe(`2,048${nbsp}TB`);
    });

    it("formats zero", () => {
        expect(formatBytes(0)).toBe(`0${nbsp}B`);
    });

    it("formats bytes with Russian units and separators", () => {
        withI18n("ru");

        expect(formatBytes(44.3 * 1024 ** 3)).toBe(`44,3${nbsp}ГБ`);
    });
});

describe("formatRelativeTime", () => {
    const now = new Date("2026-12-01T12:00:00Z");

    it("formats minutes ago", () => {
        expect(formatRelativeTime("2026-12-01T11:58:00Z", now)).toBe("2 min ago");
    });

    it("formats hours ago", () => {
        expect(formatRelativeTime("2026-12-01T09:00:00Z", now)).toBe("3 hr ago");
    });

    it("formats days ago", () => {
        expect(formatRelativeTime("2026-11-26T12:00:00Z", now)).toBe("5 days ago");
    });

    it("formats the future", () => {
        expect(formatRelativeTime("2026-12-01T12:03:00Z", now)).toBe("in 3 min");
    });

    it("says just now for recent moments", () => {
        expect(formatRelativeTime("2026-12-01T11:59:30Z", now)).toBe("just now");
    });

    it("returns a dash for a missing value", () => {
        expect(formatRelativeTime(null, now)).toBe("—");
    });

    it("formats minutes ago in Russian", () => {
        withI18n("ru");

        expect(formatRelativeTime("2026-12-01T11:58:00Z", now)).toBe("2 мин назад");
    });
});

describe("formatDateTime", () => {
    it("formats a date in the English short form", () => {
        expect(formatDateTime("2026-12-01T14:03:22Z")).toBe("12/1/26, 2:03:22 PM");
    });

    it("returns a dash for a missing value", () => {
        expect(formatDateTime(null)).toBe("—");
    });

    it("formats a date in the Russian short form", () => {
        withI18n("ru");

        expect(formatDateTime("2026-12-01T14:03:22Z")).toBe("01.12.2026, 14:03:22");
    });
});
