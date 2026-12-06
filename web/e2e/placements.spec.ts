import {
    detailsDrawer,
    dialog,
    expect,
    expectNoHorizontalOverflow,
    filterChip,
    isMobile,
    placementRow,
    placementRows,
    setMode,
    signIn,
    test,
} from "./fixtures";

test.describe("downloads", () => {
    test.beforeEach(async ({ page }) => {
        await signIn(page);
        await page.goto("/placements");
        await expect(placementRows(page).first()).toBeVisible();
    });

    test("shows torrents that need attention by default", async ({ page }) => {
        await expect(filterChip(page, "Needs attention")).toContainText("6");
        await expect(placementRows(page)).toHaveCount(6);
        await expect(
            placementRow(page, "Black Sabbath - Heaven and Hell (1980) [FLAC]")
        ).toContainText("Failed");
        await expect(placementRow(page, "Blade.Runner.2049.2017.1080p.BluRay.BDMV")).toContainText(
            "Needs review"
        );
    });

    test("pluralizes the number of files", async ({ page }) => {
        await expect(placementRow(page, "Dune.Part.Two.2024.2160p.UHD.BluRay.mkv")).toContainText(
            "1 file ·"
        );
        await filterChip(page, "All").click();
        await expect(placementRow(page, "Breaking.Bad.S05.1080p.BluRay")).toContainText(
            "16 files ·"
        );
    });

    test("a torrent without a plan shows the reason instead of the file count", async ({
        page,
    }) => {
        const row = placementRow(page, "Blade.Runner.2049.2017.1080p.BluRay.BDMV");
        await expect(row).toContainText("No rule matched");
        await expect(row).not.toContainText("file");
    });

    test("filters and search narrow the list", async ({ page }) => {
        await filterChip(page, "All").click();
        await expect(placementRows(page)).toHaveCount(25);
        await filterChip(page, "Errors").click();
        await expect(placementRows(page)).toHaveCount(2);
        await filterChip(page, "All").click();
        await page.getByLabel("Search by name").fill("maiden");
        await expect(placementRows(page)).toHaveCount(1);
        await expect(placementRows(page)).toContainText("Iron Maiden - Powerslave (1984) [FLAC]");
        await page.getByLabel("Search by name").fill("no such torrent");
        await expect(page.getByText("No torrents match")).toBeVisible();
    });

    test("torrent details open on click and close", async ({ page }) => {
        await placementRow(page, "Blade.Runner.2049.2017.1080p.BluRay.BDMV").click();
        const drawer = detailsDrawer(page);
        await expect(page).toHaveURL(/[?&]id=/);
        await expect(drawer.getByText("Blade.Runner.2049.2017.1080p.BluRay.BDMV")).toBeVisible();
        await expect(drawer.getByText("No rule matched")).toHaveCount(1);
        await expect(drawer.getByText("No files in the plan")).toBeVisible();
        await drawer.getByRole("tab", { name: "History" }).click();
        await expect(drawer.locator(".q-tab-panel").getByText("No rule matched")).toBeVisible();
        await expectNoHorizontalOverflow(page);
        await drawer.getByRole("button", { name: "Close details" }).click();
        await expect(page).not.toHaveURL(/[?&]id=/);
        await expect(drawer).toBeHidden();
    });

    test("a removed plan stops polling and leaves a closable message", async ({ page }) => {
        await page.clock.install();
        await page.reload();
        let removed = false;
        let missingRequests = 0;
        await page.route(/\/api\/placements\/[^/]+$/, async route => {
            if (removed) {
                missingRequests++;
                await route.fulfill({ status: 404 });
            } else {
                await route.continue();
            }
        });
        const drawer = detailsDrawer(page);
        await placementRow(page, "Blade.Runner.2049.2017.1080p.BluRay.BDMV").click();
        await expect(drawer.getByText("Blade.Runner.2049.2017.1080p.BluRay.BDMV")).toBeVisible();
        removed = true;

        await page.clock.runFor(5_000);
        await expect(drawer.getByRole("status")).toHaveText(
            "This placement plan is no longer available."
        );
        await page.clock.runFor(10_000);
        expect(missingRequests).toBe(1);
        await drawer.getByRole("button", { name: "Close details" }).click();
        await expect(drawer).toBeHidden();
    });

    test("a manual category choice shows the plan and queues the torrent", async ({ page }) => {
        await placementRow(page, "Foundation.S02.1080p.ATVP.WEB-DL").click();
        const drawer = detailsDrawer(page);
        const choose = drawer.getByRole("button", {
            name: "Choose category",
        });
        await expect(choose).toBeDisabled();
        await drawer.getByLabel("Category").click();
        await page.locator(".q-menu .q-item").filter({ hasText: "TV Shows" }).click();
        await expect(
            drawer.getByText('Plan preview for category "TV Shows". Nothing is applied yet.')
        ).toBeVisible();
        await expect(
            drawer.getByText(/VIDEO\/Series\/Foundation\/Season 02\//).first()
        ).toBeVisible();
        await choose.click();
        await expect(drawer.getByText("Queued: Choose category")).toBeVisible();
        await expect(drawer.getByText("Awaiting approval")).toBeVisible({
            timeout: 10_000,
        });
        await expect(drawer.getByText("Category chosen manually").first()).toBeVisible();
    });

    test("an ignored torrent moves to Ignored", async ({ page }) => {
        await placementRow(page, "Misc collection").click();
        const drawer = detailsDrawer(page);
        await drawer.getByRole("button", { name: "Ignore" }).click();
        await expect(drawer.getByText("Ignored", { exact: true })).toBeVisible({
            timeout: 10_000,
        });
    });

    test("the quick Retry button in a row queues a retry", async ({ page }) => {
        test.skip(isMobile(page), "on a phone rows are cards without quick buttons");
        const row = placementRow(page, "Dune.Part.Two.2024.2160p.UHD.BluRay.mkv");
        await row.getByRole("button", { name: "Retry" }).click();
        await expect(page).not.toHaveURL(/[?&]id=/);
        await expect(row.getByText("Queued")).toBeVisible();
    });

    test("Approve all is disabled in dry run", async ({ page }) => {
        await filterChip(page, "Awaiting approval").click();
        await expect(page.getByRole("button", { name: /Approve all/ })).toBeDisabled();
        await placementRows(page).first().click();
        await expect(detailsDrawer(page).getByRole("button", { name: "Approve" })).toHaveCount(0);
    });

    test("Approve all asks for confirmation and places the torrents", async ({ page }) => {
        await setMode(page, "Approval");
        await page.reload();
        await filterChip(page, "Awaiting approval").click();
        const count = await placementRows(page).count();
        expect(count).toBeGreaterThan(1);
        await page.getByRole("button", { name: `Approve all (${count})` }).click();
        await expect(dialog(page)).toContainText("You can roll back each one from its details.");
        await expect(dialog(page)).toContainText(/Place \d+ torrents into the library\?/);
        await expectNoHorizontalOverflow(page);
        await dialog(page).getByRole("button", { name: "Cancel" }).click();
        await expect(placementRows(page)).toHaveCount(count);
        await page.getByRole("button", { name: `Approve all (${count})` }).click();
        await dialog(page).getByRole("button", { name: "Approve all" }).click();
        await expect(page.getByText("No torrents match")).toBeVisible({
            timeout: 10_000,
        });
    });

    test("a rollback asks for confirmation with the file count", async ({ page }) => {
        await setMode(page, "Approval");
        await page.reload();
        await filterChip(page, "Placed").click();
        await placementRow(page, "Andor.S02.1080p.DSNP.WEB-DL").click();
        const drawer = detailsDrawer(page);
        await drawer.getByRole("button", { name: "Roll back" }).click();
        await expect(dialog(page)).toContainText(
            "Remove 12 files from the library? Source files in the download folder stay untouched."
        );
        await dialog(page).getByRole("button", { name: "Cancel" }).click();
        await expect(drawer.locator(".q-badge").getByText("Placed", { exact: true })).toBeVisible();
        await drawer.getByRole("button", { name: "Roll back" }).click();
        await dialog(page).getByRole("button", { name: "Roll back" }).click();
        await expect(drawer.locator(".q-badge").getByText("Rolled back")).toBeVisible({
            timeout: 10_000,
        });
    });
});
