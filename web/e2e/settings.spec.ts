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

test.describe("настройки", () => {
    test.beforeEach(async ({ page }) => {
        await signIn(page);
        await page.goto("/settings");
        await expect(page.getByText("Режим", { exact: true })).toBeVisible();
    });

    test("смена режима убирает плашку пробного режима", async ({ page }) => {
        await expect(page.getByText("Пробный режим: Stowage только строит планы")).toBeVisible();
        await page.getByRole("radio", { name: /С подтверждением/ }).click();
        await saveBar(page).getByRole("button", { name: "Сохранить" }).click();
        await expect(page.getByText("Настройки сохранены")).toBeVisible();
        await expect(page.getByText("Пробный режим: Stowage только строит планы")).toBeHidden();
    });

    test("ошибка интервала опроса показывается у поля", async ({ page }) => {
        await field(page, "Интервал опроса, секунд").fill("5");
        await saveBar(page).getByRole("button", { name: "Сохранить" }).click();
        await expect(
            page.getByText("Интервал опроса должен быть от 10 до 3600 секунд.")
        ).toBeVisible();
        await saveBar(page).getByRole("button", { name: "Отменить" }).click();
        await expect(field(page, "Интервал опроса, секунд")).toHaveValue("60");
        await expect(
            page.getByText("Интервал опроса должен быть от 10 до 3600 секунд.")
        ).toBeHidden();
    });

    test("очистка «После порога» показывает пороги со значениями по умолчанию", async ({
        page,
    }) => {
        await page.getByRole("radio", { name: "После порога" }).click();
        await expect(field(page, "Дней раздачи")).toHaveValue("14");
        await expect(field(page, "Ратио")).toHaveValue("1");
    });

    test("диагностика показывает проблему хардлинка", async ({ page }) => {
        await expect(
            page.getByText(
                "Источник и назначение на разных файловых системах. Выберите в категории «Копия» или смонтируйте их в одну ФС."
            )
        ).toBeVisible();
        await page.getByRole("button", { name: "Проверить снова" }).click();
        await expect(page.getByText("Подключено, Transmission 4.1.0 (mock)")).toBeVisible();
    });

    test("файл не в JSON не загружается", async ({ page }, testInfo) => {
        const path = testInfo.outputPath("broken.json");
        await writeFile(path, "это не json");
        await page.getByLabel("Файл настроек").setInputFiles(path);
        await expect(
            page.getByText("Файл не похож на настройки Stowage: это не JSON")
        ).toBeVisible();
    });

    test("JSON без категорий отклоняется сервером", async ({ page }, testInfo) => {
        const path = testInfo.outputPath("empty.json");
        await writeFile(path, JSON.stringify({ mode: "DryRun" }));
        await page.getByLabel("Файл настроек").setInputFiles(path);
        await expect(page.getByText("Файл не является настройками Stowage:")).toBeVisible();
    });

    test("резервная копия скачивается и загружается обратно", async ({ page }, testInfo) => {
        const downloading = page.waitForEvent("download");
        await page.getByRole("link", { name: "Скачать" }).click();
        const download = await downloading;
        expect(download.suggestedFilename()).toBe("stowage-settings.json");
        const path = testInfo.outputPath("stowage-settings.json");
        await download.saveAs(path);
        await page.getByLabel("Файл настроек").setInputFiles(path);
        await expect(page.getByText("Настройки загружены из файла")).toBeVisible();
    });
});

test.describe("подключение к Transmission", () => {
    test.beforeEach(async ({ page }) => {
        await signIn(page);
        await page.goto("/settings");
        await expect(
            page.locator(".transmission-card").getByText("Transmission", { exact: true })
        ).toBeVisible();
    });

    test("адрес без схемы и пути сохраняется нормализованным", async ({ page }) => {
        await field(page, "Адрес").fill("192.168.1.47:9091");
        await saveBar(page).getByRole("button", { name: "Сохранить" }).click();
        await expect(page.getByText("Настройки сохранены")).toBeVisible();
        await expect(field(page, "Адрес")).toHaveValue("http://192.168.1.47:9091/transmission/rpc");
    });

    test("проверка с неверным паролем показывает ошибку 401", async ({ page }) => {
        await field(page, "Логин").fill("media");
        await field(page, "Пароль").fill("wrong");
        await page.getByRole("button", { name: "Проверить подключение" }).click();
        await expect(checkResult(page)).toHaveText(
            "Transmission вернул HTTP 401. Проверьте логин и пароль RPC."
        );
        await expect(saveBar(page)).toBeVisible();
    });

    test("проверка недоступного адреса показывает «Transmission недоступен»", async ({ page }) => {
        await field(page, "Адрес").fill("http://unreachable:9091");
        await page.getByRole("button", { name: "Проверить подключение" }).click();
        await expect(checkResult(page)).toContainText("Transmission недоступен");
    });

    test("успешная проверка показывает версию", async ({ page }) => {
        await page.getByRole("button", { name: "Проверить подключение" }).click();
        await expect(checkResult(page)).toHaveText("Подключено, Transmission 4.1.4");
    });

    test("неверный адрес при проверке показывается у поля", async ({ page }) => {
        await field(page, "Адрес").fill("ftp://nas.local");
        await page.getByRole("button", { name: "Проверить подключение" }).click();
        await expect(
            page.getByText(
                "Адрес Transmission должен быть вида http://192.168.1.10:9091/transmission/rpc: схема http или https, имя или IP сервера, без ? и #."
            )
        ).toBeVisible();
    });

    test("пароль после сохранения и перезагрузки не виден", async ({ page }) => {
        await field(page, "Логин").fill("media");
        await field(page, "Пароль").fill("s3cret-rpc");
        await saveBar(page).getByRole("button", { name: "Сохранить" }).click();
        await expect(page.getByText("Настройки сохранены")).toBeVisible();
        await page.reload();
        await expect(field(page, "Пароль")).toHaveValue("");
        await expect(
            page.getByText("Пароль сохранён. Оставьте пустым, чтобы не менять")
        ).toBeVisible();
        const settings = await (await page.request.get("/api/settings")).text();
        expect(settings).not.toContain("s3cret-rpc");
        await field(page, "Логин").fill("media2");
        await saveBar(page).getByRole("button", { name: "Сохранить" }).click();
        await expect(page.getByText("Настройки сохранены")).toBeVisible();
        await page.reload();
        await expect(field(page, "Логин")).toHaveValue("media2");
        await expect(
            page.getByText("Пароль сохранён. Оставьте пустым, чтобы не менять")
        ).toBeVisible();
    });

    test("карточка без горизонтальной прокрутки, результаты проверки читаемы @visual", async ({
        page,
    }, testInfo) => {
        const card = page.locator(".transmission-card");
        await page.getByRole("button", { name: "Проверить подключение" }).click();
        await expect(checkResult(page)).toHaveText("Подключено, Transmission 4.1.4");
        await expectReadable(checkResult(page));
        await expectNoHorizontalOverflow(page);
        await card.screenshot({
            path: `test-results/transmission-card-ok-${testInfo.project.name}.png`,
        });
        await field(page, "Адрес").fill("http://unreachable:9091");
        await page.getByRole("button", { name: "Проверить подключение" }).click();
        await expect(checkResult(page)).toContainText("Transmission недоступен");
        await expectReadable(checkResult(page));
        await expectNoHorizontalOverflow(page);
        await card.screenshot({
            path: `test-results/transmission-card-error-${testInfo.project.name}.png`,
        });
    });
});
