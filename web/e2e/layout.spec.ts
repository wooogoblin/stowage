import type { Page } from "@playwright/test";
import {
    detailsDrawer,
    dialog,
    expect,
    expectNoHorizontalOverflow,
    expectReadable,
    filterChip,
    isMobile,
    placementRow,
    placementRows,
    saveBar,
    setMode,
    signIn,
    test,
    updateSettings,
} from "./fixtures";

async function expectBadgesReadable(page: Page): Promise<void> {
    for (const badge of await page.locator(".q-page .q-badge, .q-drawer .q-badge").all()) {
        if (await badge.isVisible()) {
            await expectReadable(badge);
        }
    }
}

test.describe("shell and navigation", () => {
    test.beforeEach(async ({ page }) => {
        await signIn(page);
    });

    test("the Stowage version is shown at the bottom of the menu @visual", async ({ page }) => {
        await page.goto("/placements");
        const menu = page.locator(".q-drawer--left");
        if (isMobile(page)) {
            await page.getByRole("button", { name: "Open menu" }).click();
        }
        const version = menu.getByText("Stowage 0.1.0-mock");
        await expect(version).toBeVisible();
        await expectReadable(version);
    });

    test("the phone menu closes after a page is chosen", async ({ page }) => {
        test.skip(!isMobile(page), "the drawer menu exists only on a narrow screen");
        await page.goto("/placements");
        const menu = page.locator(".q-drawer--left");
        await page.getByRole("button", { name: "Open menu" }).click();
        await expect(menu).toBeInViewport();
        await menu.getByText("Rules").click();
        await expect(page).toHaveURL(/\/rules$/);
        await expect(menu).not.toBeInViewport();
        await page.getByRole("button", { name: "Open menu" }).click();
        await menu.getByText("Rules").click();
        await expect(menu).not.toBeInViewport();
    });

    test("unsaved changes are marked in the menu and survive navigation", async ({ page }) => {
        test.skip(isMobile(page), "the menu is hidden on a phone");
        await page.goto("/rules");
        await page.locator(".rule-card").first().getByRole("switch").click();
        const menu = page.locator(".q-drawer--left");
        await expect(menu.getByLabel("Unsaved changes")).toHaveCount(3);
        await menu.getByText("Categories").click();
        await expect(saveBar(page)).toBeVisible();
        await menu.getByText("Rules").click();
        await expect(page.locator(".rule-card").first().getByRole("switch")).toHaveText("Off");
    });

    test("a reload with unsaved changes asks for confirmation", async ({ page }) => {
        await page.goto("/rules");
        await page.locator(".rule-card").first().getByRole("switch").click();
        const asked = page.waitForEvent("dialog");
        const reloading = page.reload().catch(() => undefined);
        const question = await asked;
        expect(question.type()).toBe("beforeunload");
        await question.dismiss();
        await expect(saveBar(page)).toBeVisible();
        void reloading;
    });

    test("a conflict with another tab offers to reload the settings", async ({ page }) => {
        await page.goto("/rules");
        await page.locator(".rule-card").first().getByRole("switch").click();
        await updateSettings(page, settings => {
            settings.retentionDays = 30;
        });
        await saveBar(page).getByRole("button", { name: "Save order and rules" }).click();
        const banner = page.getByText("Settings were changed in another tab. Reload?");
        await expect(banner).toBeVisible();
        await page.getByRole("button", { name: "Reload" }).click();
        await expect(banner).toBeHidden();
        await expect(saveBar(page)).toBeHidden();
        await expect(page.locator(".rule-card").first().getByRole("switch")).toHaveText("On");
    });

    test("a manual torrent check is confirmed by a notification", async ({ page }) => {
        await page.goto("/placements");
        await page.getByRole("button", { name: "Check now" }).first().click();
        await expect(page.getByText("Queued: torrent check")).toBeVisible();
    });
});

test.describe("appearance @visual", () => {
    test.beforeEach(async ({ page }) => {
        await signIn(page);
    });

    test("downloads and details are readable and fit the screen", async ({ page }) => {
        await setMode(page, "Approval");
        await page.goto("/placements");
        await expect(placementRows(page).first()).toBeVisible();
        await expectNoHorizontalOverflow(page);
        await expectBadgesReadable(page);
        if (!isMobile(page)) {
            const failed = placementRow(page, "Black Sabbath - Heaven and Hell (1980) [FLAC]");
            await expectReadable(failed.locator(".error-line"));
            await expectReadable(
                placementRow(page, "Dune.Part.Two.2024.2160p.UHD.BluRay.mkv").getByRole("button", {
                    name: "Retry",
                })
            );
        }
        await filterChip(page, "Placed").click();
        await placementRow(page, "Andor.S02.1080p.DSNP.WEB-DL").click();
        const drawer = detailsDrawer(page);
        await expect(drawer.getByText("VIDEO/Series/Andor/Season 02").first()).toBeVisible();
        await expectNoHorizontalOverflow(page);
        await expectBadgesReadable(page);
        await expectReadable(drawer.getByRole("button", { name: "Roll back" }));
        await drawer.getByRole("button", { name: "Roll back" }).click();
        await expect(dialog(page)).toBeVisible();
        await expectNoHorizontalOverflow(page);
        await expectReadable(dialog(page).getByRole("button", { name: "Cancel" }));
        await expectReadable(
            dialog(page).getByText("Remove 12 files from the library?", { exact: false })
        );
        await dialog(page).getByRole("button", { name: "Cancel" }).click();
    });

    test("rules and the rule dialog are readable and fit the screen", async ({ page }) => {
        await page.goto("/rules");
        const card = page.locator(".rule-card").first();
        await expect(card).toBeVisible();
        await expectNoHorizontalOverflow(page);
        await expectReadable(card.locator(".rule-phrase"));
        await expectReadable(card.getByRole("switch"));
        await page.getByRole("button", { name: "Add rule" }).click();
        await expect(dialog(page)).toBeVisible();
        await expectNoHorizontalOverflow(page);
        await dialog(page).getByRole("button", { name: "Apply" }).click();
        await expectReadable(dialog(page).getByText("Enter a rule name"));
        await expectReadable(dialog(page).getByRole("button", { name: "Cancel" }));
    });

    test("categories, the journal and settings fit the screen", async ({ page }) => {
        await page.goto("/categories");
        await expect(page.getByRole("textbox", { name: "Category name" })).toBeVisible();
        await expectNoHorizontalOverflow(page);
        await page.goto("/journal");
        await expect(
            page.getByText("Requested removal of the torrent from Transmission")
        ).toBeVisible();
        await expectNoHorizontalOverflow(page);
        await expectBadgesReadable(page);
        await page.goto("/settings");
        await expect(page.getByText("Diagnostics")).toBeVisible();
        await expectNoHorizontalOverflow(page);
        await expectReadable(
            page
                .getByText(
                    "Source and destination are on different file systems. Choose Copy in the category or mount them as one file system."
                )
                .first()
        );
    });
});
