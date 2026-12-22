import { detailsDrawer, expect, journalEntries, signIn, test } from "./fixtures";

test.describe("journal", () => {
    test.beforeEach(async ({ page }) => {
        await signIn(page);
        await page.goto("/journal");
        await expect(journalEntries(page)).toHaveCount(50);
    });

    test("the level filter keeps only errors", async ({ page }) => {
        await page.getByLabel("Level").click();
        await page.locator(".q-menu .q-item").filter({ hasText: "Error" }).click();
        await expect(journalEntries(page)).toHaveCount(2);
        for (const entry of await journalEntries(page).all()) {
            await expect(entry).toContainText("Error");
        }
    });

    test("search covers the text and the torrent", async ({ page }) => {
        await page.getByLabel("Search text and torrent").fill("Powerslave");
        await expect(journalEntries(page)).toHaveCount(3);
        await expect(journalEntries(page).first()).toContainText(
            "Iron Maiden - Powerslave (1984) [FLAC]"
        );
    });

    test("a series of failed requests is reported once", async ({ page }) => {
        let failures = 0;
        await page.route("**/api/journal**", route => {
            failures += 1;
            return route.abort();
        });
        const search = page.getByLabel("Search text and torrent");
        await search.fill("Powerslave");
        await expect.poll(() => failures).toBe(1);
        await search.fill("Andor");
        await expect.poll(() => failures).toBe(2);
        await expect(page.locator(".q-notification")).toHaveCount(1);
        await expect(page.locator(".q-notification__badge")).toHaveCount(0);
    });

    test("a torrent link opens its details", async ({ page }) => {
        await page.getByLabel("Search text and torrent").fill("Dune.Part.Two");
        await page
            .getByRole("link", { name: "Dune.Part.Two.2024.2160p.UHD.BluRay.mkv" })
            .first()
            .click();
        await expect(page).toHaveURL(/\/placements\?id=/);
        await expect(detailsDrawer(page)).toContainText("Path is already taken");
    });
});
