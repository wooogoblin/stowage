import type { Page } from "@playwright/test";
import {
    dialog,
    expect,
    expectNoHorizontalOverflow,
    expectReadable,
    saveBar,
    signIn,
    test,
} from "./fixtures";

function categoryList(page: Page) {
    return page.locator(".q-page .q-list").first().locator(".q-item");
}

function categoryItem(page: Page, name: string) {
    return categoryList(page).filter({ hasText: name });
}

function field(page: Page, label: string) {
    return page.getByRole("textbox", { name: label });
}

test.describe("категории", () => {
    test.beforeEach(async ({ page }) => {
        await signIn(page);
        await page.goto("/categories");
        await expect(categoryList(page)).toHaveCount(6);
    });

    test("выбор категории открывает её в редакторе и в адресе", async ({ page }) => {
        await categoryItem(page, "Фильмы").click();
        await expect(page).toHaveURL(/\/categories\/[0-9a-f-]{36}$/);
        await expect(field(page, "Название категории")).toHaveValue("Фильмы");
        await expect(field(page, "Папка в библиотеке")).toHaveValue("VIDEO/Movies");
    });

    test("новая категория появляется в списке, отмена убирает её", async ({ page }) => {
        await page.getByRole("button", { name: "Добавить категорию" }).click();
        await expect(categoryList(page)).toHaveCount(7);
        await expect(categoryItem(page, "Новая категория")).toContainText("Папка не указана");
        await expect(field(page, "Название категории")).toHaveValue("Новая категория");
        await saveBar(page).getByRole("button", { name: "Отменить" }).click();
        await expect(categoryList(page)).toHaveCount(6);
    });

    test("категорию с правилами удалить нельзя", async ({ page }) => {
        await categoryItem(page, "Сериалы").click();
        await page.getByRole("button", { name: "Удалить категорию" }).click();
        await expect(dialog(page)).toContainText("Категорию нельзя удалить");
        await expect(dialog(page)).toContainText(
            "На категорию «Сериалы» ссылаются правила: «Метка series», «Сериал по номеру сезона». Сначала измените или удалите их."
        );
        await dialog(page).getByRole("button", { name: "Понятно" }).click();
        await expect(categoryList(page)).toHaveCount(6);
    });

    test("неиспользуемая категория удаляется после подтверждения", async ({ page }) => {
        await page.getByRole("button", { name: "Добавить категорию" }).click();
        await page.getByRole("button", { name: "Удалить категорию" }).click();
        await expect(dialog(page)).toContainText(
            "Удалить категорию «Новая категория»? Уже разложенные файлы останутся на месте."
        );
        await dialog(page).getByRole("button", { name: "Удалить" }).click();
        await expect(categoryList(page)).toHaveCount(6);
        await expect(categoryItem(page, "Новая категория")).toHaveCount(0);
    });

    test("ошибка сервера показывается у поля и в списке", async ({ page }) => {
        await categoryItem(page, "Музыка").click();
        await field(page, "Папка в библиотеке").fill("/Music");
        await saveBar(page).getByRole("button", { name: "Сохранить" }).click();
        await expect(
            page.getByText("Папка должна быть относительной, без начального «/»")
        ).toBeVisible();
        await expect(categoryItem(page, "Музыка").getByLabel("Есть проблема")).toBeVisible();
    });

    test("шаблон пути дополняется кнопками-подсказками", async ({ page }) => {
        await categoryItem(page, "Сериалы").click();
        const template = field(page, "Шаблон пути");
        await template.fill("{title}/");
        await page.getByRole("button", { name: "Вставить {season}" }).click();
        await expect(template).toHaveValue("{title}/{season}");
    });

    test("«Переместить» предупреждает и отключает очистку", async ({ page }) => {
        await categoryItem(page, "Программы").click();
        await page.getByRole("radio", { name: "Переместить" }).click();
        await expect(
            page.getByText("После раскладки раздача удаляется из Transmission вместе с файлами.")
        ).toBeVisible();
        await expect(
            page.getByText("Для «Переместить» очистка не используется: раздача удаляется сразу.")
        ).toBeVisible();
        await expect(page.getByRole("radio", { name: "Никогда" })).toHaveAttribute(
            "aria-disabled",
            "true"
        );
    });

    test("предпросмотр по имени файла строит путь по шаблону", async ({ page }) => {
        await categoryItem(page, "Сериалы").click();
        await page.getByRole("button", { name: "Имя файла" }).click();
        await field(page, "Имя файла").fill("Severance.S02E03.1080p.WEB-DL.mkv");
        await expect(
            page.getByText("VIDEO/Series/Severance/Season 02/Severance.S02E03.1080p.WEB-DL.mkv")
        ).toBeVisible();
    });

    test("переименование сохраняется", async ({ page }) => {
        await categoryItem(page, "Книги").click();
        await field(page, "Название категории").fill("Книги и журналы");
        await expect(categoryItem(page, "Книги и журналы")).toBeVisible();
        await saveBar(page).getByRole("button", { name: "Сохранить" }).click();
        await expect(page.getByText("Настройки сохранены")).toBeVisible();
        await page.reload();
        await expect(categoryItem(page, "Книги и журналы")).toBeVisible();
    });

    test.describe("шаблон с разбором имени", () => {
        const mismatchedName = "Исполнитель – 1984 – Альбом";
        const skipPolicy = "Не раскладывать — раздача попадёт в «Нужно внимание»";
        const preservePolicy = "Разложить как в раздаче";

        async function openMusicTemplate(page: Page): Promise<void> {
            await categoryItem(page, "Музыка").click();
            await page.getByRole("button", { name: "Сериал", exact: true }).click();
            await page.getByRole("button", { name: "Музыка", exact: true }).click();
            await expect(field(page, "Разбор имени (необязательно)")).toHaveValue(
                "^(?<artist>.+?) - (?<album>.+?) \\((?<year>[0-9]{4})\\)"
            );
            await expect(field(page, "Шаблон пути")).toHaveValue("{artist}/{year} - {album}");
            await expect(page.getByRole("radio", { name: preservePolicy })).toHaveAttribute(
                "aria-checked",
                "true"
            );
        }

        async function previewByName(page: Page, name: string): Promise<void> {
            await page.getByRole("button", { name: "Имя файла" }).click();
            await field(page, "Имя файла").fill(name);
        }

        test("пресет «Музыка» и предпросмотр по имени строят путь с папками из разбора", async ({
            page,
        }) => {
            await openMusicTemplate(page);
            await previewByName(page, "Исполнитель - Альбом (1984) [FLAC]");
            await expect(
                page.getByText("Music/Исполнитель/1984 - Альбом/Исполнитель - Альбом (1984) [FLAC]")
            ).toBeVisible();
            await expect(page.locator(".plan-warning")).toHaveCount(0);
        });

        test("чипы токенов дополняются группами из разбора имени", async ({ page }) => {
            await openMusicTemplate(page);
            await expect(page.getByRole("button", { name: "Вставить {artist}" })).toBeVisible();
            await expect(page.getByRole("button", { name: "Вставить {album}" })).toBeVisible();
            await expect(page.getByRole("button", { name: "Вставить {year}" })).toBeVisible();
            await expect(page.getByRole("button", { name: "Вставить {season}" })).toBeVisible();
        });

        test("не подошедшее имя при «Не раскладывать» показывает причину пропуска", async ({
            page,
        }) => {
            await openMusicTemplate(page);
            await page.getByRole("radio", { name: skipPolicy }).click();
            await previewByName(page, mismatchedName);
            await expect(page.locator(".q-banner.bg-negative")).toHaveText(
                "Имя «Исполнитель – 1984 – Альбом» не подошло под разбор имени категории «Музыка»"
            );
            await page.getByText("Пропущено: 1").click();
            await expect(
                page.getByText(
                    "Шаблон не подошёл: Имя «Исполнитель – 1984 – Альбом» не подошло под разбор имени категории «Музыка»"
                )
            ).toBeVisible();
            await expect(page.locator(".plan-warning")).toHaveCount(0);
        });

        test("не подошедшее имя при «Разложить как в раздаче» даёт путь как в раздаче и предупреждение", async ({
            page,
        }) => {
            await openMusicTemplate(page);
            await page.getByRole("radio", { name: skipPolicy }).click();
            await page.getByRole("radio", { name: preservePolicy }).click();
            await previewByName(page, mismatchedName);
            await expect(page.getByText("Music/Исполнитель – 1984 – Альбом")).toBeVisible();
            await expect(page.locator(".plan-warning")).toHaveText(
                "Имя не подошло под разбор категории «Музыка»: 1 файл разложено как в раздаче."
            );
        });

        test("нерабочая регулярка при сохранении даёт ошибку у поля разбора", async ({ page }) => {
            await categoryItem(page, "Музыка").click();
            await field(page, "Разбор имени (необязательно)").fill("(?<artist>");
            await saveBar(page).getByRole("button", { name: "Сохранить" }).click();
            await expect(
                page
                    .locator(".q-field")
                    .filter({ hasText: "Разбор имени (необязательно)" })
                    .getByText(/^Регулярное выражение не компилируется: /)
            ).toBeVisible();
        });

        test("неизвестный токен в шаблоне при сохранении даёт ошибку у шаблона", async ({
            page,
        }) => {
            await categoryItem(page, "Музыка").click();
            await field(page, "Шаблон пути").fill("{band}/{year}");
            await saveBar(page).getByRole("button", { name: "Сохранить" }).click();
            await expect(
                page
                    .locator(".q-field")
                    .filter({ hasText: "Шаблон пути" })
                    .getByText(
                        "Неизвестный токен {band}. Допустимы: {name}, {title}, {season}, {artist}, {album}, {year}."
                    )
            ).toBeVisible();
        });
    });

    test.describe("блок шаблона @visual", () => {
        test("блок шаблона без горизонтальной прокрутки, плашка предупреждения читаема", async ({
            page,
        }, testInfo) => {
            await categoryItem(page, "Музыка").click();
            await page.getByRole("button", { name: "Сериал", exact: true }).click();
            await page.getByRole("button", { name: "Музыка", exact: true }).click();
            await page.getByRole("button", { name: "Имя файла" }).click();
            await field(page, "Имя файла").fill("Исполнитель – 1984 – Альбом");
            const banner = page.locator(".plan-warning");
            await expect(banner).toBeVisible();
            await expectReadable(banner);
            await expectNoHorizontalOverflow(page);
            const block = page.locator(".template-block");
            await block.scrollIntoViewIfNeeded();
            await block.screenshot({
                path: `test-results/template-block-music-${testInfo.project.name}.png`,
            });
        });
    });
});
