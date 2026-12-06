import { adminPassword, expect, signIn, test } from "./fixtures";

test.describe("sign-in", () => {
    test("a wrong password shows an error and stays on the login page", async ({ page }) => {
        await page.goto("/login");
        await page.getByLabel("Password").fill("change-me");
        await page.getByRole("button", { name: "Log in" }).click();
        await expect(page.getByText("Wrong password")).toBeVisible();
        await expect(page).toHaveURL(/\/login$/);
    });

    test("the log in button is disabled without a password", async ({ page }) => {
        await page.goto("/login");
        await expect(page.getByRole("button", { name: "Log in" })).toBeDisabled();
    });

    test("the right password opens downloads and logout returns to the login page", async ({
        page,
    }) => {
        await page.goto("/login");
        await page.getByLabel("Password").fill(adminPassword);
        await page.getByLabel("Password").press("Enter");
        await expect(page).toHaveURL(/\/placements$/);
        await expect(page.getByText("Getting started")).toBeVisible();
        await page.getByRole("button", { name: "Log out" }).click();
        await expect(page).toHaveURL(/\/login$/);
        await page.goto("/rules");
        await expect(page).toHaveURL(/\/login/);
    });

    test("any page leads to the login page without a session", async ({ page }) => {
        await page.goto("/settings");
        await expect(page).toHaveURL(/\/login/);
        await expect(page.getByLabel("Password")).toBeVisible();
    });

    test("an unknown address leads to downloads", async ({ page }) => {
        await signIn(page);
        await page.goto("/placements/no-such-page");
        await expect(page).toHaveURL(/\/placements$/);
        await expect(page.getByRole("button", { name: "Log out" })).toBeVisible();
    });

    test("an aborted session check does not leave an empty page", async ({ page }) => {
        await signIn(page);
        await page.route("**/api/auth/me", route => route.abort(), {
            times: 1,
        });
        await page.goto("/settings");
        await expect(page).toHaveURL(/\/settings$/);
        await expect(page.getByRole("button", { name: "Log out" })).toBeVisible();
    });
});
