import type { Page } from "@playwright/test";
import { detailsDrawer, expect, signIn, test } from "./fixtures";

function entries(page: Page) {
    return page.locator(".q-page .q-table tbody tr, .q-page .q-table__grid-content .q-card");
}

test.describe("журнал", () => {
    test.beforeEach(async ({ page }) => {
        await signIn(page);
        await page.goto("/journal");
        await expect(entries(page)).toHaveCount(50);
    });

    test("фильтр по уровню оставляет только ошибки", async ({ page }) => {
        await page.getByLabel("Уровень").click();
        await page.locator(".q-menu .q-item").filter({ hasText: "Ошибка" }).click();
        await expect(entries(page)).toHaveCount(2);
        for (const entry of await entries(page).all()) {
            await expect(entry).toContainText("Ошибка");
        }
    });

    test("поиск ищет по тексту и раздаче", async ({ page }) => {
        await page.getByLabel("Поиск по тексту и раздаче").fill("Powerslave");
        await expect(entries(page)).toHaveCount(3);
        await expect(entries(page).first()).toContainText("Iron Maiden - Powerslave (1984) [FLAC]");
    });

    test("поиск находит запись по словам вложенного текста на русском", async ({ page }) => {
        await page.getByLabel("Поиск по тексту и раздаче").fill("уже занят");
        await expect(entries(page)).toHaveCount(1);
        await expect(entries(page).first()).toContainText(
            "Раскладка остановлена: Путь уже занят: VIDEO/Movies/Dune Part Two"
        );
    });

    test("ссылка на раздачу открывает её детали", async ({ page }) => {
        await page.getByLabel("Поиск по тексту и раздаче").fill("Dune.Part.Two");
        await page
            .getByRole("link", { name: "Dune.Part.Two.2024.2160p.UHD.BluRay.mkv" })
            .first()
            .click();
        await expect(page).toHaveURL(/\/placements\?id=/);
        await expect(detailsDrawer(page)).toContainText("Путь уже занят");
    });
});
