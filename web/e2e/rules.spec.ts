import type { Page } from "@playwright/test";
import { dialog, expect, expectNoHorizontalOverflow, saveBar, signIn, test } from "./fixtures";

function ruleCards(page: Page) {
    return page.locator(".rule-card");
}

function ruleCard(page: Page, name: string) {
    return ruleCards(page).filter({ has: page.getByText(name, { exact: true }) });
}

async function openRuleMenu(page: Page, name: string, item: "Изменить" | "Удалить") {
    await ruleCard(page, name).getByRole("button", { name: "Действия с правилом" }).click();
    await page.locator(".q-menu .q-item").filter({ hasText: item }).click();
}

test.describe("правила", () => {
    test.beforeEach(async ({ page }) => {
        await signIn(page);
        await page.goto("/rules");
        await expect(ruleCards(page)).toHaveCount(13);
    });

    test("выключенное правило снова включается", async ({ page }) => {
        const card = ruleCard(page, "Метка movies");
        const toggle = card.getByRole("switch");
        await toggle.click();
        await expect(toggle).toHaveAttribute("aria-checked", "false");
        await expect(toggle).toHaveText("Выключено");
        await expect(saveBar(page)).toBeVisible();
        await toggle.click();
        await expect(toggle).toHaveAttribute("aria-checked", "true");
        await expect(toggle).toHaveText("Включено");
        await expect(saveBar(page)).toBeHidden();
    });

    test("у выключенного правила работают меню и стрелки", async ({ page }) => {
        const card = ruleCard(page, "Метка movies");
        await card.getByRole("switch").click();
        await card.getByRole("button", { name: "Опустить правило" }).click();
        await expect(ruleCards(page).nth(2)).toContainText("Метка movies");
        await openRuleMenu(page, "Метка movies", "Изменить");
        await expect(dialog(page)).toContainText("Изменить правило");
    });

    test("в диалоге нового правила видны все поля", async ({ page }) => {
        await page.getByRole("button", { name: "Добавить правило" }).click();
        const form = dialog(page);
        await expect(form).toContainText("Новое правило");
        for (const label of [
            "Название",
            "Домен трекера",
            "Шаблон имени (регулярное выражение)",
            "Метки Transmission",
            "Расширения файлов",
        ]) {
            await expect(form.getByRole("textbox", { name: label })).toBeVisible();
        }
        for (const label of ["Доля размера, %", "Не больше файлов"]) {
            const field = form.getByRole("spinbutton", { name: label });
            await field.scrollIntoViewIfNeeded();
            await expect(field).toBeInViewport();
        }
        await expect(form.getByRole("button", { name: "Применить" })).toBeInViewport();
        await expectNoHorizontalOverflow(page);
    });

    test("новое правило без названия не применяется", async ({ page }) => {
        await page.getByRole("button", { name: "Добавить правило" }).click();
        await dialog(page).getByRole("button", { name: "Применить" }).click();
        await expect(dialog(page)).toContainText("Укажите название правила");
        await expect(ruleCards(page)).toHaveCount(13);
    });

    test("новое правило добавляется в конец и сохраняется", async ({ page }) => {
        await page.getByRole("button", { name: "Добавить правило" }).click();
        const form = dialog(page);
        await form.getByRole("textbox", { name: "Название" }).fill("Аниме");
        await form.getByRole("textbox", { name: "Метки Transmission" }).fill("anime");
        await form.getByRole("textbox", { name: "Метки Transmission" }).press("Enter");
        await form.getByRole("textbox", { name: "Расширения файлов" }).fill("mkv");
        await form.getByRole("textbox", { name: "Расширения файлов" }).press("Enter");
        await form.getByRole("spinbutton", { name: "Не больше файлов" }).fill("3");
        await form.getByRole("button", { name: "Применить" }).click();
        await expect(form).toBeHidden();
        await expect(ruleCards(page)).toHaveCount(14);
        await expect(ruleCards(page).last()).toContainText(
            "Если метка anime и файлы mkv ≥ 80% и не больше 3 таких файлов → Сериалы"
        );
        await saveBar(page).getByRole("button", { name: "Сохранить порядок и правила" }).click();
        await expect(page.getByText("Настройки сохранены")).toBeVisible();
        await page.reload();
        await expect(ruleCards(page)).toHaveCount(14);
        await expect(ruleCards(page).last()).toContainText("Аниме");
    });

    test("смена категории подсвечивает изменившиеся раздачи, отмена возвращает", async ({
        page,
    }) => {
        await openRuleMenu(page, "Метка series", "Изменить");
        await dialog(page).getByLabel("Категория").click();
        await page.locator(".q-menu .q-item").filter({ hasText: "Фильмы" }).click();
        await dialog(page).getByRole("button", { name: "Применить" }).click();
        await expect(ruleCard(page, "Метка series")).toContainText("Если метка series → Фильмы");
        const preview = page.locator(".changed").filter({ hasText: "Severance.S02.1080p.WEB-DL" });
        await expect(preview).toContainText("(было: Сериалы)");
        await saveBar(page).getByRole("button", { name: "Отменить" }).click();
        await expect(ruleCard(page, "Метка series")).toContainText("Если метка series → Сериалы");
        await expect(page.locator(".changed")).toHaveCount(0);
    });

    test("удаление спрашивает подтверждение", async ({ page }) => {
        await openRuleMenu(page, "Метка movies", "Удалить");
        await expect(dialog(page)).toContainText(
            "Удалить правило «Метка movies»? Изменение применится после сохранения."
        );
        await dialog(page).getByRole("button", { name: "Отмена" }).click();
        await expect(ruleCards(page)).toHaveCount(13);
        await openRuleMenu(page, "Метка movies", "Удалить");
        await dialog(page).getByRole("button", { name: "Удалить" }).click();
        await expect(ruleCards(page)).toHaveCount(12);
        await expect(ruleCard(page, "Метка movies")).toHaveCount(0);
    });

    test("стрелки меняют порядок, крайние стрелки неактивны", async ({ page }) => {
        const first = ruleCards(page).first();
        await expect(first.getByRole("button", { name: "Поднять правило" })).toBeDisabled();
        await expect(
            ruleCards(page).last().getByRole("button", { name: "Опустить правило" })
        ).toBeDisabled();
        await first.getByRole("button", { name: "Опустить правило" }).click();
        await expect(ruleCards(page).nth(0)).toContainText("Метка movies");
        await expect(ruleCards(page).nth(1)).toContainText("Метка series");
    });
});
