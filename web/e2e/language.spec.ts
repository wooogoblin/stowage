import type { Page } from "@playwright/test";
import {
    adminPassword,
    detailsDrawer,
    dialog,
    expect,
    expectNoHorizontalOverflow,
    expectReadable,
    isMobile,
    journalEntries,
    localeStorageKey,
    placementRow,
    placementRows,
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
        const row = placementRow(page, "Misc collection");
        await expect(row).toContainText("No rule matched");

        await chooseLanguage(page, "Русский");
        await expect(row).toContainText("Ни одно правило не подошло");

        await chooseLanguage(page, "English");
        await expect(row).toContainText("No rule matched");
    });

    test("the journal search finds an entry by Russian words of a nested text", async ({
        page,
    }) => {
        await signIn(page);
        await page.goto("/journal");
        await chooseLanguage(page, "Русский");
        await page.getByLabel("Поиск по тексту и раздаче").fill("уже занят");
        await expect(journalEntries(page)).toHaveCount(1);
        await expect(journalEntries(page).first()).toContainText(
            "Раскладка остановлена: Путь уже занят: VIDEO/Movies/Dune Part Two"
        );
    });

    test("every page fits the screen in Russian", async ({ page }) => {
        await signIn(page);
        await page.goto("/placements");
        await chooseLanguage(page, "Русский");
        await expect(page.locator("html")).toHaveAttribute("lang", "ru");
        await expect(placementRows(page).first()).toBeVisible();
        await expectNoHorizontalOverflow(page);

        await placementRow(page, "Black Sabbath - Heaven and Hell (1980) [FLAC]").click();
        await expect(detailsDrawer(page).locator(".q-tab-panel .mono").first()).toBeVisible();
        await expectNoHorizontalOverflow(page);

        await page.goto("/categories");
        await expect(page.locator(".template-block")).toBeVisible();
        await expectNoHorizontalOverflow(page);

        await page.goto("/rules");
        await expect(page.locator(".rule-card").first()).toBeVisible();
        await expect(page.locator(".q-page").getByText("Severance.S02.1080p.WEB-DL")).toBeVisible();
        await expectNoHorizontalOverflow(page);

        await page.locator(".q-page button.bg-primary").filter({ visible: true }).click();
        await expect(dialog(page).locator("input").first()).toBeVisible();
        await expectNoHorizontalOverflow(page);

        await page.goto("/journal");
        await expect(journalEntries(page)).toHaveCount(50);
        await expectNoHorizontalOverflow(page);

        await page.goto("/settings");
        await expect(page.locator(".transmission-card")).toBeVisible();
        await expect(page.getByText("VIDEO/Series", { exact: true })).toBeVisible();
        await expectNoHorizontalOverflow(page);
        await expect(page.locator("html")).toHaveAttribute("lang", "ru");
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
