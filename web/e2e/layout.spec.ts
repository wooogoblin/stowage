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

test.describe("каркас и навигация", () => {
    test.beforeEach(async ({ page }) => {
        await signIn(page);
    });

    test("версия Stowage видна внизу меню @visual", async ({ page }) => {
        await page.goto("/placements");
        const menu = page.locator(".q-drawer--left");
        if (isMobile(page)) {
            await page.getByRole("button", { name: "Открыть меню" }).click();
        }
        const version = menu.getByText("Stowage 0.1.0-mock");
        await expect(version).toBeVisible();
        await expectReadable(version);
    });

    test("меню на телефоне закрывается после выбора страницы", async ({ page }) => {
        test.skip(!isMobile(page), "меню-шторка есть только на узком экране");
        await page.goto("/placements");
        const menu = page.locator(".q-drawer--left");
        await page.getByRole("button", { name: "Открыть меню" }).click();
        await expect(menu).toBeInViewport();
        await menu.getByText("Правила").click();
        await expect(page).toHaveURL(/\/rules$/);
        await expect(menu).not.toBeInViewport();
        await page.getByRole("button", { name: "Открыть меню" }).click();
        await menu.getByText("Правила").click();
        await expect(menu).not.toBeInViewport();
    });

    test("несохранённые изменения отмечены в меню и переживают переход", async ({ page }) => {
        test.skip(isMobile(page), "на телефоне меню скрыто");
        await page.goto("/rules");
        await page.locator(".rule-card").first().getByRole("switch").click();
        const menu = page.locator(".q-drawer--left");
        await expect(menu.getByLabel("Есть несохранённые изменения")).toHaveCount(3);
        await menu.getByText("Категории").click();
        await expect(saveBar(page)).toBeVisible();
        await menu.getByText("Правила").click();
        await expect(page.locator(".rule-card").first().getByRole("switch")).toHaveText(
            "Выключено"
        );
    });

    test("перезагрузка с несохранёнными изменениями спрашивает подтверждение", async ({ page }) => {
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

    test("конфликт с другой вкладкой предлагает обновить настройки", async ({ page }) => {
        await page.goto("/rules");
        await page.locator(".rule-card").first().getByRole("switch").click();
        await updateSettings(page, settings => {
            settings.retentionDays = 30;
        });
        await saveBar(page).getByRole("button", { name: "Сохранить порядок и правила" }).click();
        const banner = page.getByText("Настройки изменились в другой вкладке. Обновить?");
        await expect(banner).toBeVisible();
        await page.getByRole("button", { name: "Обновить" }).click();
        await expect(banner).toBeHidden();
        await expect(saveBar(page)).toBeHidden();
        await expect(page.locator(".rule-card").first().getByRole("switch")).toHaveText("Включено");
    });

    test("ручная проверка раздач подтверждается уведомлением", async ({ page }) => {
        await page.goto("/placements");
        await page.getByRole("button", { name: "Проверить сейчас" }).first().click();
        await expect(page.getByText("Поставлено в очередь: проверка раздач")).toBeVisible();
    });
});

test.describe("внешний вид @visual", () => {
    test.beforeEach(async ({ page }) => {
        await signIn(page);
    });

    test("раздачи и детали читаемы и не выходят за экран", async ({ page }) => {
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
                    name: "Повторить",
                })
            );
        }
        await filterChip(page, "Разложено").click();
        await placementRow(page, "Andor.S02.1080p.DSNP.WEB-DL").click();
        const drawer = detailsDrawer(page);
        await expect(drawer.getByText("VIDEO/Series/Andor/Season 02").first()).toBeVisible();
        await expectNoHorizontalOverflow(page);
        await expectBadgesReadable(page);
        await expectReadable(drawer.getByRole("button", { name: "Откатить" }));
        await drawer.getByRole("button", { name: "Откатить" }).click();
        await expect(dialog(page)).toBeVisible();
        await expectNoHorizontalOverflow(page);
        await expectReadable(dialog(page).getByRole("button", { name: "Отмена" }));
        await expectReadable(
            dialog(page).getByText("Убрать 12 файлов из библиотеки?", { exact: false })
        );
        await dialog(page).getByRole("button", { name: "Отмена" }).click();
    });

    test("правила и диалог правила читаемы и не выходят за экран", async ({ page }) => {
        await page.goto("/rules");
        const card = page.locator(".rule-card").first();
        await expect(card).toBeVisible();
        await expectNoHorizontalOverflow(page);
        await expectReadable(card.locator(".rule-phrase"));
        await expectReadable(card.getByRole("switch"));
        await page.getByRole("button", { name: "Добавить правило" }).click();
        await expect(dialog(page)).toBeVisible();
        await expectNoHorizontalOverflow(page);
        await dialog(page).getByRole("button", { name: "Применить" }).click();
        await expectReadable(dialog(page).getByText("Укажите название правила"));
        await expectReadable(dialog(page).getByRole("button", { name: "Отмена" }));
    });

    test("категории, журнал и настройки не выходят за экран", async ({ page }) => {
        await page.goto("/categories");
        await expect(page.getByRole("textbox", { name: "Название категории" })).toBeVisible();
        await expectNoHorizontalOverflow(page);
        await page.goto("/journal");
        await expect(page.getByText("Запрошено удаление раздачи из Transmission")).toBeVisible();
        await expectNoHorizontalOverflow(page);
        await expectBadgesReadable(page);
        await page.goto("/settings");
        await expect(page.getByText("Диагностика")).toBeVisible();
        await expectNoHorizontalOverflow(page);
        await expectReadable(
            page
                .getByText(
                    "Источник и назначение на разных файловых системах. Выберите в категории «Копия» или смонтируйте их в одну ФС."
                )
                .first()
        );
    });
});
