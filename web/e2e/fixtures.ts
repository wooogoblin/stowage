import { expect, test as base, type Locator, type Page } from "@playwright/test";
import type {
    LocalizedTextDto,
    PlacementSummaryDto,
    ProcessingMode,
    StatusDto,
    StowageSettings,
} from "../src/api/types";

export const adminPassword = "stowage";

const csrfHeaders = { "X-Stowage-Request": "1" };

export async function signIn(page: Page): Promise<void> {
    const response = await page.request.post("/api/auth/login", {
        data: { password: adminPassword },
        headers: csrfHeaders,
    });
    expect(response.status()).toBe(204);
}

export async function updateSettings(
    page: Page,
    change: (settings: StowageSettings) => void
): Promise<void> {
    const settings = (await (await page.request.get("/api/settings")).json()) as StowageSettings;
    change(settings);
    const response = await page.request.put("/api/settings", {
        data: settings,
        headers: csrfHeaders,
    });
    expect(response.status()).toBe(200);
}

export function setMode(page: Page, mode: ProcessingMode): Promise<void> {
    return updateSettings(page, settings => {
        settings.mode = mode;
    });
}

export async function postponeRemoval(page: Page, torrentName: string): Promise<void> {
    await page.route("**/api/placements", async route => {
        const response = await route.fetch();
        const items = (await response.json()) as PlacementSummaryDto[];
        for (const item of items.filter(item => item.torrentName === torrentName)) {
            item.error = {
                code: "cleanupSnapshotIncomplete",
                args: {},
                message: "some torrents could not be read",
            };
        }
        await route.fulfill({ response, json: items });
    });
}

export const connectionRefused: LocalizedTextDto = {
    code: "transmissionUnavailable",
    args: { error: "Connection refused" },
    message: "Transmission is unavailable: Connection refused",
};

export async function breakTransmission(page: Page, error: LocalizedTextDto | null): Promise<void> {
    await page.route("**/api/status", async route => {
        const response = await route.fetch();
        const status = (await response.json()) as StatusDto;
        status.transmission = { connected: false, version: null, error };
        await route.fulfill({ response, json: status });
    });
}

export async function horizontalOverflows(page: Page): Promise<string[]> {
    return page.evaluate(() => {
        const found: string[] = [];
        const root = document.documentElement;
        if (root.scrollWidth > root.clientWidth + 1) {
            found.push(`page: ${root.scrollWidth} > ${root.clientWidth}`);
        }
        for (const element of document.querySelectorAll<HTMLElement>(
            ".q-page *, .q-dialog *, .q-drawer *"
        )) {
            const overflowX = getComputedStyle(element).overflowX;
            const scrollable = overflowX === "auto" || overflowX === "scroll";
            if (
                scrollable &&
                element.scrollWidth > element.clientWidth + 1 &&
                !element.classList.contains("chips-row")
            ) {
                found.push(
                    `${element.tagName.toLowerCase()}.${element.className}: ${element.scrollWidth} > ${element.clientWidth}`
                );
            }
        }
        return found;
    });
}

export async function expectNoHorizontalOverflow(page: Page): Promise<void> {
    await expect.poll(() => horizontalOverflows(page)).toEqual([]);
}

export async function contrastRatio(locator: Locator): Promise<number> {
    return locator.evaluate(element => {
        const channels = (color: string): number[] => (color.match(/[\d.]+/g) ?? []).map(Number);
        const luminance = ([r, g, b]: number[]): number => {
            const linear = (value: number): number => {
                const scaled = value / 255;
                return scaled <= 0.03928 ? scaled / 12.92 : ((scaled + 0.055) / 1.055) ** 2.4;
            };
            return 0.2126 * linear(r) + 0.7152 * linear(g) + 0.0722 * linear(b);
        };
        const foreground = channels(getComputedStyle(element).color);
        let node: Element | null = element;
        let background = channels(getComputedStyle(document.body).backgroundColor);
        while (node) {
            const color = channels(getComputedStyle(node).backgroundColor);
            if (color.length === 3 || (color.length === 4 && color[3] >= 0.9)) {
                background = color;
                break;
            }
            node = node.parentElement;
        }
        const light = Math.max(luminance(foreground), luminance(background));
        const dark = Math.min(luminance(foreground), luminance(background));
        return (light + 0.05) / (dark + 0.05);
    });
}

export async function expectReadable(locator: Locator, minimum = 4.5): Promise<void> {
    const text = (await locator.textContent())?.trim();
    expect(await contrastRatio(locator), `contrast "${text}"`).toBeGreaterThanOrEqual(minimum);
}

export type UiLocale = "en" | "ru";

interface Fixtures {
    uiLocale: UiLocale | null;
    guard: void;
}

export const localeStorageKey = "stowage.locale";

export const test = base.extend<Fixtures>({
    uiLocale: ["en", { option: true }],
    guard: [
        async ({ page, uiLocale }, use) => {
            if (uiLocale) {
                await page.addInitScript(([key, locale]) => localStorage.setItem(key, locale), [
                    localeStorageKey,
                    uiLocale,
                ] as const);
            }
            const problems: string[] = [];
            page.on("pageerror", error => problems.push(`page error: ${error.message}`));
            page.on("console", message => {
                if (
                    message.type() === "error" &&
                    !message.text().startsWith("Failed to load resource")
                ) {
                    problems.push(`console: ${message.text()}`);
                }
            });
            page.on("response", response => {
                if (response.status() >= 500) {
                    problems.push(`response ${response.status()}: ${response.url()}`);
                }
            });
            const reset = await page.request.post("/api/__mock/reset", { headers: csrfHeaders });
            expect(reset.status()).toBe(204);
            await use();
            expect(problems).toEqual([]);
            await expectNoHorizontalOverflow(page);
        },
        { auto: true },
    ],
});

export { expect };

export function isMobile(page: Page): boolean {
    return (page.viewportSize()?.width ?? 0) < 600;
}

export function placementRows(page: Page): Locator {
    return page.locator(".q-page .q-table tbody tr, .q-page .q-table__grid-content .q-card");
}

export const journalEntries: (page: Page) => Locator = placementRows;

export function placementRow(page: Page, torrentName: string): Locator {
    return placementRows(page).filter({ hasText: torrentName });
}

export function detailsDrawer(page: Page): Locator {
    return page.locator(".q-drawer--right");
}

export function dialog(page: Page): Locator {
    return page.locator(".q-dialog");
}

export function filterChip(page: Page, label: string): Locator {
    return page.locator(".chips-row .q-chip").filter({ hasText: label });
}

export function saveBar(page: Page): Locator {
    return page.locator(".save-bar");
}
