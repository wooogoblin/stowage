import { writeFile } from "node:fs/promises";
import type { Page } from "@playwright/test";
import {
    expect,
    expectNoHorizontalOverflow,
    expectReadable,
    saveBar,
    signIn,
    test,
} from "./fixtures";

function field(page: Page, label: string) {
    return page.getByLabel(label, { exact: true });
}

function checkResult(page: Page) {
    return page.locator(".transmission-card").getByRole("status");
}

test.describe("settings", () => {
    test.beforeEach(async ({ page }) => {
        await signIn(page);
        await page.goto("/settings");
        await expect(page.getByText("Mode", { exact: true })).toBeVisible();
    });

    test("a mode change removes the dry run banner", async ({ page }) => {
        await expect(page.getByText("Dry run: Stowage only builds plans")).toBeVisible();
        await page.getByRole("radio", { name: /Approval/ }).click();
        await saveBar(page).getByRole("button", { name: "Save" }).click();
        await expect(page.getByText("Settings saved")).toBeVisible();
        await expect(page.getByText("Dry run: Stowage only builds plans")).toBeHidden();
    });

    test("a poll interval error is shown at the field", async ({ page }) => {
        await field(page, "Poll interval, seconds").fill("5");
        await saveBar(page).getByRole("button", { name: "Save" }).click();
        await expect(
            page.getByText("Poll interval must be between 10 and 3600 seconds.")
        ).toBeVisible();
        await saveBar(page).getByRole("button", { name: "Discard" }).click();
        await expect(field(page, "Poll interval, seconds")).toHaveValue("60");
        await expect(
            page.getByText("Poll interval must be between 10 and 3600 seconds.")
        ).toBeHidden();
    });

    test("the After a threshold cleanup shows default thresholds", async ({ page }) => {
        await page.getByRole("radio", { name: "After a threshold" }).click();
        await expect(field(page, "Seeding days")).toHaveValue("14");
        await expect(field(page, "Ratio")).toHaveValue("1");
    });

    test("diagnostics show a hardlink problem", async ({ page }) => {
        await expect(
            page.getByText(
                "Source and destination are on different file systems. Choose Copy in the category or mount them as one file system."
            )
        ).toBeVisible();
        await page.getByRole("button", { name: "Check again" }).click();
        await expect(page.getByText("Connected, Transmission 4.1.0 (mock)")).toBeVisible();
    });

    test("a file that is not JSON is not loaded", async ({ page }, testInfo) => {
        const path = testInfo.outputPath("broken.json");
        await writeFile(path, "this is not json");
        await page.getByLabel("Settings file").setInputFiles(path);
        await expect(
            page.getByText("The file does not look like Stowage settings: it is not JSON")
        ).toBeVisible();
    });

    test("the server rejects JSON without categories", async ({ page }, testInfo) => {
        const path = testInfo.outputPath("empty.json");
        await writeFile(path, JSON.stringify({ mode: "DryRun" }));
        await page.getByLabel("Settings file").setInputFiles(path);
        await expect(page.getByText("The file is not a Stowage settings file:")).toBeVisible();
    });

    test("a backup downloads and loads back", async ({ page }, testInfo) => {
        const downloading = page.waitForEvent("download");
        await page.getByRole("link", { name: "Download", exact: true }).click();
        const download = await downloading;
        expect(download.suggestedFilename()).toBe("stowage-settings.json");
        const path = testInfo.outputPath("stowage-settings.json");
        await download.saveAs(path);
        await page.getByLabel("Settings file").setInputFiles(path);
        await expect(page.getByText("Settings loaded from the file")).toBeVisible();
    });
});

test.describe("Transmission connection", () => {
    test.beforeEach(async ({ page }) => {
        await signIn(page);
        await page.goto("/settings");
        await expect(
            page.locator(".transmission-card").getByText("Transmission", { exact: true })
        ).toBeVisible();
    });

    test("an address without a scheme and a path is saved normalized", async ({ page }) => {
        await field(page, "URL").fill("192.168.1.47:9091");
        await saveBar(page).getByRole("button", { name: "Save" }).click();
        await expect(page.getByText("Settings saved")).toBeVisible();
        await expect(field(page, "URL")).toHaveValue("http://192.168.1.47:9091/transmission/rpc");
    });

    test("a check with a wrong password shows error 401", async ({ page }) => {
        await field(page, "User name").fill("media");
        await field(page, "Password").fill("wrong");
        await page.getByRole("button", { name: "Test connection" }).click();
        await expect(checkResult(page)).toHaveText(
            "Transmission returned HTTP 401. Check the RPC user name and password."
        );
        await expect(saveBar(page)).toBeVisible();
    });

    test("a check of an unreachable address reports that Transmission is unavailable", async ({
        page,
    }) => {
        await field(page, "URL").fill("http://unreachable:9091");
        await page.getByRole("button", { name: "Test connection" }).click();
        await expect(checkResult(page)).toContainText("Transmission is unavailable");
    });

    test("a successful check shows the version", async ({ page }) => {
        await page.getByRole("button", { name: "Test connection" }).click();
        await expect(checkResult(page)).toHaveText("Connected, Transmission 4.1.4");
    });

    test("an invalid address is reported at the field during a check", async ({ page }) => {
        await field(page, "URL").fill("ftp://nas.local");
        await page.getByRole("button", { name: "Test connection" }).click();
        await expect(
            page.getByText(
                "Transmission URL must look like http://192.168.1.10:9091/transmission/rpc: http or https, a host name or IP, no ? or #."
            )
        ).toBeVisible();
    });

    test("the password is not shown after saving and reloading", async ({ page }) => {
        await field(page, "User name").fill("media");
        await field(page, "Password").fill("s3cret-rpc");
        await saveBar(page).getByRole("button", { name: "Save" }).click();
        await expect(page.getByText("Settings saved")).toBeVisible();
        await page.reload();
        await expect(field(page, "Password")).toHaveValue("");
        await expect(page.getByText("Password saved. Leave empty to keep it")).toBeVisible();
        const settings = await (await page.request.get("/api/settings")).text();
        expect(settings).not.toContain("s3cret-rpc");
        await field(page, "User name").fill("media2");
        await saveBar(page).getByRole("button", { name: "Save" }).click();
        await expect(page.getByText("Settings saved")).toBeVisible();
        await page.reload();
        await expect(field(page, "User name")).toHaveValue("media2");
        await expect(page.getByText("Password saved. Leave empty to keep it")).toBeVisible();
    });

    test("the card has no horizontal scrolling and check results are readable @visual", async ({
        page,
    }, testInfo) => {
        const card = page.locator(".transmission-card");
        await page.getByRole("button", { name: "Test connection" }).click();
        await expect(checkResult(page)).toHaveText("Connected, Transmission 4.1.4");
        await expectReadable(checkResult(page));
        await expectNoHorizontalOverflow(page);
        await card.screenshot({
            path: `test-results/transmission-card-ok-${testInfo.project.name}.png`,
        });
        await field(page, "URL").fill("http://unreachable:9091");
        await page.getByRole("button", { name: "Test connection" }).click();
        await expect(checkResult(page)).toContainText("Transmission is unavailable");
        await expectReadable(checkResult(page));
        await expectNoHorizontalOverflow(page);
        await card.screenshot({
            path: `test-results/transmission-card-error-${testInfo.project.name}.png`,
        });
    });
});
