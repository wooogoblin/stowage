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

test.describe("раздачи", () => {
    test.beforeEach(async ({ page }) => {
        await signIn(page);
        await page.goto("/placements");
        await expect(placementRows(page).first()).toBeVisible();
    });

    test("по умолчанию показывает раздачи, которым нужно внимание", async ({ page }) => {
        await expect(filterChip(page, "Нужно внимание")).toContainText("6");
        await expect(placementRows(page)).toHaveCount(6);
        await expect(
            placementRow(page, "Black Sabbath - Heaven and Hell (1980) [FLAC]")
        ).toContainText("Ошибка");
        await expect(placementRow(page, "Blade.Runner.2049.2017.1080p.BluRay.BDMV")).toContainText(
            "Нужен разбор"
        );
    });

    test("склоняет число файлов", async ({ page }) => {
        await expect(placementRow(page, "Dune.Part.Two.2024.2160p.UHD.BluRay.mkv")).toContainText(
            "1 файл ·"
        );
        await filterChip(page, "Все").click();
        await expect(placementRow(page, "Breaking.Bad.S05.1080p.BluRay")).toContainText(
            "16 файлов ·"
        );
    });

    test("у раздачи без плана вместо числа файлов показана причина", async ({ page }) => {
        const row = placementRow(page, "Blade.Runner.2049.2017.1080p.BluRay.BDMV");
        await expect(row).toContainText("Ни одно правило не подошло");
        await expect(row).not.toContainText("файл");
    });

    test("фильтры и поиск сужают список", async ({ page }) => {
        await filterChip(page, "Все").click();
        await expect(placementRows(page)).toHaveCount(25);
        await filterChip(page, "Ошибки").click();
        await expect(placementRows(page)).toHaveCount(2);
        await filterChip(page, "Все").click();
        await page.getByLabel("Поиск по имени").fill("maiden");
        await expect(placementRows(page)).toHaveCount(1);
        await expect(placementRows(page)).toContainText("Iron Maiden - Powerslave (1984) [FLAC]");
        await page.getByLabel("Поиск по имени").fill("нет такой раздачи");
        await expect(page.getByText("Раздач с такими условиями нет")).toBeVisible();
    });

    test("детали раздачи открываются по клику и закрываются", async ({ page }) => {
        await placementRow(page, "Blade.Runner.2049.2017.1080p.BluRay.BDMV").click();
        const drawer = detailsDrawer(page);
        await expect(page).toHaveURL(/[?&]id=/);
        await expect(drawer.getByText("Blade.Runner.2049.2017.1080p.BluRay.BDMV")).toBeVisible();
        await expect(drawer.getByText("Ни одно правило не подошло")).toHaveCount(1);
        await expect(drawer.getByText("Файлов в плане нет")).toBeVisible();
        await drawer.getByRole("tab", { name: "История" }).click();
        await expect(
            drawer.getByText("Ни одно правило не подошло, нужен ручной выбор категории")
        ).toBeVisible();
        await expectNoHorizontalOverflow(page);
        await drawer.getByRole("button", { name: "Закрыть детали" }).click();
        await expect(page).not.toHaveURL(/[?&]id=/);
        await expect(drawer).toBeHidden();
    });

    test("ручной выбор категории показывает план и ставит раздачу в очередь", async ({ page }) => {
        await placementRow(page, "Foundation.S02.1080p.ATVP.WEB-DL").click();
        const drawer = detailsDrawer(page);
        const choose = drawer.getByRole("button", {
            name: "Выбрать категорию",
        });
        await expect(choose).toBeDisabled();
        await drawer.getByLabel("Категория").click();
        await page.locator(".q-menu .q-item").filter({ hasText: "Сериалы" }).click();
        await expect(
            drawer.getByText(
                "Предпросмотр плана для категории «Сериалы». Пока ничего не применено."
            )
        ).toBeVisible();
        await expect(
            drawer.getByText(/VIDEO\/Series\/Foundation\/Season 02\//).first()
        ).toBeVisible();
        await choose.click();
        await expect(drawer.getByText("В очереди: Выбрать категорию")).toBeVisible();
        await expect(drawer.getByText("План готов")).toBeVisible({
            timeout: 10_000,
        });
        await expect(drawer.getByText("Категория выбрана вручную").first()).toBeVisible();
    });

    test("пропуск раздачи переводит её в «Пропущено»", async ({ page }) => {
        await placementRow(page, "Сборник разного").click();
        const drawer = detailsDrawer(page);
        await drawer.getByRole("button", { name: "Пропустить" }).click();
        await expect(drawer.getByText("Пропущено", { exact: true })).toBeVisible({
            timeout: 10_000,
        });
    });

    test("быстрая кнопка «Повторить» в строке ставит повтор в очередь", async ({ page }) => {
        test.skip(isMobile(page), "на телефоне строки — карточки без быстрых кнопок");
        const row = placementRow(page, "Dune.Part.Two.2024.2160p.UHD.BluRay.mkv");
        await row.getByRole("button", { name: "Повторить" }).click();
        await expect(page).not.toHaveURL(/[?&]id=/);
        await expect(row.getByText("В очереди")).toBeVisible();
    });

    test("в пробном режиме «Разложить все» недоступно", async ({ page }) => {
        await filterChip(page, "Ждут подтверждения").click();
        await expect(page.getByRole("button", { name: /Разложить все/ })).toBeDisabled();
        await placementRows(page).first().click();
        await expect(detailsDrawer(page).getByRole("button", { name: "Разложить" })).toHaveCount(0);
    });

    test("«Разложить все» спрашивает подтверждение и раскладывает", async ({ page }) => {
        await setMode(page, "Approval");
        await page.reload();
        await filterChip(page, "Ждут подтверждения").click();
        const count = await placementRows(page).count();
        expect(count).toBeGreaterThan(1);
        await page.getByRole("button", { name: `Разложить все (${count})` }).click();
        await expect(dialog(page)).toContainText("Откатить можно по одной из деталей раздачи.");
        await expect(dialog(page)).toContainText(
            /Разложить \d+ (раздачу|раздачи|раздач) в библиотеку\?/
        );
        await expectNoHorizontalOverflow(page);
        await dialog(page).getByRole("button", { name: "Отмена" }).click();
        await expect(placementRows(page)).toHaveCount(count);
        await page.getByRole("button", { name: `Разложить все (${count})` }).click();
        await dialog(page).getByRole("button", { name: "Разложить все" }).click();
        await expect(page.getByText("Раздач с такими условиями нет")).toBeVisible({
            timeout: 10_000,
        });
    });

    test("откат спрашивает подтверждение с числом файлов", async ({ page }) => {
        await setMode(page, "Approval");
        await page.reload();
        await filterChip(page, "Разложено").click();
        await placementRow(page, "Andor.S02.1080p.DSNP.WEB-DL").click();
        const drawer = detailsDrawer(page);
        await drawer.getByRole("button", { name: "Откатить" }).click();
        await expect(dialog(page)).toContainText(
            "Убрать 12 файлов из библиотеки? Исходные файлы в загрузках не трогаются."
        );
        await dialog(page).getByRole("button", { name: "Отмена" }).click();
        await expect(drawer.getByText("Разложено", { exact: true })).toBeVisible();
        await drawer.getByRole("button", { name: "Откатить" }).click();
        await dialog(page).getByRole("button", { name: "Откатить" }).click();
        await expect(drawer.getByText("Откат выполнен")).toBeVisible({
            timeout: 10_000,
        });
    });
});
