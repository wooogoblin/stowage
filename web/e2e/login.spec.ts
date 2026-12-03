import { adminPassword, expect, signIn, test } from "./fixtures";

test.describe("вход", () => {
    test("неверный пароль показывает ошибку и оставляет на странице входа", async ({ page }) => {
        await page.goto("/login");
        await page.getByLabel("Пароль").fill("change-me");
        await page.getByRole("button", { name: "Войти" }).click();
        await expect(page.getByText("Неверный пароль")).toBeVisible();
        await expect(page).toHaveURL(/\/login$/);
    });

    test("кнопка входа неактивна без пароля", async ({ page }) => {
        await page.goto("/login");
        await expect(page.getByRole("button", { name: "Войти" })).toBeDisabled();
    });

    test("верный пароль открывает раздачи, выход возвращает ко входу", async ({ page }) => {
        await page.goto("/login");
        await page.getByLabel("Пароль").fill(adminPassword);
        await page.getByLabel("Пароль").press("Enter");
        await expect(page).toHaveURL(/\/placements$/);
        await expect(page.getByText("Начало работы")).toBeVisible();
        await page.getByRole("button", { name: "Выйти" }).click();
        await expect(page).toHaveURL(/\/login$/);
        await page.goto("/rules");
        await expect(page).toHaveURL(/\/login/);
    });

    test("без входа любая страница ведёт на вход", async ({ page }) => {
        await page.goto("/settings");
        await expect(page).toHaveURL(/\/login/);
        await expect(page.getByLabel("Пароль")).toBeVisible();
    });

    test("неизвестный адрес ведёт к раздачам", async ({ page }) => {
        await signIn(page);
        await page.goto("/placements/no-such-page");
        await expect(page).toHaveURL(/\/placements$/);
        await expect(page.getByRole("button", { name: "Выйти" })).toBeVisible();
    });

    test("обрыв проверки входа не оставляет пустую страницу", async ({ page }) => {
        await signIn(page);
        await page.route("**/api/auth/me", route => route.abort(), {
            times: 1,
        });
        await page.goto("/settings");
        await expect(page).toHaveURL(/\/settings$/);
        await expect(page.getByRole("button", { name: "Выйти" })).toBeVisible();
    });
});
