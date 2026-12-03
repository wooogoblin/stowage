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
        expect(formatBytes(44.3 * 1024 ** 3)).toBe(`44,3${nbsp}ГБ`);
    });

    it("formats small values in bytes", () => {
        expect(formatBytes(512)).toBe(`512${nbsp}Б`);
    });

    it("formats megabytes and kilobytes", () => {
        expect(formatBytes(6.1 * 1024 ** 2)).toBe(`6,1${nbsp}МБ`);
        expect(formatBytes(2048)).toBe(`2${nbsp}КБ`);
    });

    it("formats terabytes and does not go further", () => {
        expect(formatBytes(3 * 1024 ** 4)).toBe(`3${nbsp}ТБ`);
        expect(formatBytes(2048 * 1024 ** 4)).toBe(`2${nbsp}048${nbsp}ТБ`);
    });

    it("formats zero", () => {
        expect(formatBytes(0)).toBe(`0${nbsp}Б`);
    });
});

describe("formatRelativeTime", () => {
    const now = new Date("2026-12-01T12:00:00Z");

    it("formats minutes ago", () => {
        expect(formatRelativeTime("2026-12-01T11:58:00Z", now)).toBe("2 мин назад");
    });

    it("formats hours ago", () => {
        expect(formatRelativeTime("2026-12-01T09:00:00Z", now)).toBe("3 ч назад");
    });

    it("formats days ago", () => {
        expect(formatRelativeTime("2026-11-26T12:00:00Z", now)).toBe("5 дн назад");
    });

    it("formats the future", () => {
        expect(formatRelativeTime("2026-12-01T12:03:00Z", now)).toBe("через 3 мин");
    });

    it("says just now for recent moments", () => {
        expect(formatRelativeTime("2026-12-01T11:59:30Z", now)).toBe("только что");
    });

    it("returns a dash for a missing value", () => {
        expect(formatRelativeTime(null, now)).toBe("—");
    });
});

describe("formatDateTime", () => {
    it("formats a date in the russian short form", () => {
        expect(formatDateTime("2026-12-01T14:03:22Z")).toBe("01.12.2026, 14:03:22");
    });

    it("returns a dash for a missing value", () => {
        expect(formatDateTime(null)).toBe("—");
    });
});
