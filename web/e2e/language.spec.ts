import type { Page } from "@playwright/test";
import {
    adminPassword,
    expect,
    expectNoHorizontalOverflow,
    expectReadable,
    isMobile,
    localeStorageKey,
    placementRow,
    signIn,
    test,
} from "./fixtures";

test.use({ uiLocale: null });

function languageButton(page: Page) {
    return page.getByRole("button", { name: /^(Language|Язык)$/ });
}

async function chooseLanguage(page: Page, name: "English" | "Русский"): Promise<void> {
    await languageButton(page).first().click();
    await page.locator(".q-menu .q-item").filter({ hasText: name }).click();
}

async function openMenu(page: Page): Promise<void> {
    if (isMobile(page)) {
        await page.getByRole("button", { name: /^(Open menu|Открыть меню)$/ }).click();
    }
}

test.describe("language", () => {
    test("a clean browser opens the login page in English", async ({ page }) => {
        await page.goto("/login");
        await expect(page.getByText("Enter the admin password")).toBeVisible();
        await expect(page.getByRole("button", { name: "Log in" })).toBeVisible();
        await expect(page.locator("html")).toHaveAttribute("lang", "en");
        expect(await page.evaluate(key => localStorage.getItem(key), localeStorageKey)).toBeNull();
    });

    test("the login page switches the language", async ({ page }) => {
        await page.goto("/login");
        await chooseLanguage(page, "Русский");
        await expect(page.getByText("Введите пароль администратора")).toBeVisible();
        await expect(page.locator("html")).toHaveAttribute("lang", "ru");
        await page.getByLabel("Пароль").fill(adminPassword);
        await page.getByRole("button", { name: "Войти" }).click();
        await expect(page).toHaveURL(/\/placements$/);
        await expect(page.getByText("Начало работы")).toBeVisible();
    });

    test("the header switch changes the interface without a reload and keeps it after one", async ({
        page,
    }) => {
        await signIn(page);
        await page.goto("/placements");
        await openMenu(page);
        await expect(page.getByRole("link", { name: "Downloads" })).toBeVisible();
        await expect(page.getByRole("link", { name: "Journal" })).toBeVisible();
        await page.evaluate(() => {
            (window as unknown as { notReloaded: boolean }).notReloaded = true;
        });
        if (isMobile(page)) {
            await page.keyboard.press("Escape");
        }

        await chooseLanguage(page, "Русский");

        await openMenu(page);
        await expect(page.getByRole("link", { name: "Раздачи" })).toBeVisible();
        await expect(page.getByRole("link", { name: "Журнал" })).toBeVisible();
        await expect(page.getByText("Начало работы")).toBeVisible();
        await expect(page.locator("html")).toHaveAttribute("lang", "ru");
        expect(
            await page.evaluate(
                () => (window as unknown as { notReloaded?: boolean }).notReloaded === true
            )
        ).toBe(true);

        await page.reload();
        await openMenu(page);
        await expect(page.getByRole("link", { name: "Раздачи" })).toBeVisible();
        await expect(page.getByText("Начало работы")).toBeVisible();
    });

    test("a backend text is shown in the chosen language", async ({ page }) => {
        await signIn(page);
        await page.goto("/placements");
        const row = placementRow(page, "Сборник разного");
        await expect(row).toContainText("No rule matched");

        await chooseLanguage(page, "Русский");
        await expect(row).toContainText("Ни одно правило не подошло");

        await chooseLanguage(page, "English");
        await expect(row).toContainText("No rule matched");
    });

    test("the language menu is readable @visual", async ({ page }) => {
        await signIn(page);
        await page.goto("/placements");
        await languageButton(page).click();
        const items = page.locator(".q-menu .q-item");
        await expect(items).toHaveCount(2);
        await expectReadable(items.filter({ hasText: "English" }));
        await expectReadable(items.filter({ hasText: "Русский" }));
        await expectNoHorizontalOverflow(page);
    });
});
