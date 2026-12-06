import type { Page } from "@playwright/test";
import { dialog, expect, expectNoHorizontalOverflow, saveBar, signIn, test } from "./fixtures";

function ruleCards(page: Page) {
    return page.locator(".rule-card");
}

function ruleCard(page: Page, name: string) {
    return ruleCards(page).filter({ has: page.getByText(name, { exact: true }) });
}

async function openRuleMenu(page: Page, name: string, item: "Edit" | "Delete") {
    await ruleCard(page, name).getByRole("button", { name: "Rule actions" }).click();
    await page.locator(".q-menu .q-item").filter({ hasText: item }).click();
}

test.describe("rules", () => {
    test.beforeEach(async ({ page }) => {
        await signIn(page);
        await page.goto("/rules");
        await expect(ruleCards(page)).toHaveCount(13);
    });

    test("a disabled rule turns back on", async ({ page }) => {
        const card = ruleCard(page, "Label movies");
        const toggle = card.getByRole("switch");
        await toggle.click();
        await expect(toggle).toHaveAttribute("aria-checked", "false");
        await expect(toggle).toHaveText("Off");
        await expect(saveBar(page)).toBeVisible();
        await toggle.click();
        await expect(toggle).toHaveAttribute("aria-checked", "true");
        await expect(toggle).toHaveText("On");
        await expect(saveBar(page)).toBeHidden();
    });

    test("the menu and the arrows work on a disabled rule", async ({ page }) => {
        const card = ruleCard(page, "Label movies");
        await card.getByRole("switch").click();
        await card.getByRole("button", { name: "Move rule down" }).click();
        await expect(ruleCards(page).nth(2)).toContainText("Label movies");
        await openRuleMenu(page, "Label movies", "Edit");
        await expect(dialog(page)).toContainText("Edit rule");
    });

    test("the new rule dialog shows every field", async ({ page }) => {
        await page.getByRole("button", { name: "Add rule" }).click();
        const form = dialog(page);
        await expect(form).toContainText("New rule");
        for (const label of [
            "Name",
            "Tracker domain",
            "Name pattern (regular expression)",
            "Transmission labels",
            "File extensions",
        ]) {
            await expect(form.getByRole("textbox", { name: label, exact: true })).toBeVisible();
        }
        for (const label of ["Size share, %", "At most files"]) {
            const field = form.getByRole("spinbutton", { name: label });
            await field.scrollIntoViewIfNeeded();
            await expect(field).toBeInViewport();
        }
        await expect(form.getByRole("button", { name: "Apply" })).toBeInViewport();
        await expectNoHorizontalOverflow(page);
    });

    test("a new rule without a name is not applied", async ({ page }) => {
        await page.getByRole("button", { name: "Add rule" }).click();
        await dialog(page).getByRole("button", { name: "Apply" }).click();
        await expect(dialog(page)).toContainText("Enter a rule name");
        await expect(ruleCards(page)).toHaveCount(13);
    });

    test("a new rule is added to the end and saved", async ({ page }) => {
        await page.getByRole("button", { name: "Add rule" }).click();
        const form = dialog(page);
        await form.getByRole("textbox", { name: "Name", exact: true }).fill("Anime");
        await form.getByRole("textbox", { name: "Transmission labels" }).fill("anime");
        await form.getByRole("textbox", { name: "Transmission labels" }).press("Enter");
        await form.getByRole("textbox", { name: "File extensions" }).fill("mkv");
        await form.getByRole("textbox", { name: "File extensions" }).press("Enter");
        await form.getByRole("spinbutton", { name: "At most files" }).fill("3");
        await form.getByRole("button", { name: "Apply" }).click();
        await expect(form).toBeHidden();
        await expect(ruleCards(page)).toHaveCount(14);
        await expect(ruleCards(page).last()).toContainText(
            "If label anime and files mkv ≥ 80% and at most 3 such files → TV Shows"
        );
        await saveBar(page).getByRole("button", { name: "Save order and rules" }).click();
        await expect(page.getByText("Settings saved")).toBeVisible();
        await page.reload();
        await expect(ruleCards(page)).toHaveCount(14);
        await expect(ruleCards(page).last()).toContainText("Anime");
    });

    test("a category change highlights the changed torrents and discard reverts it", async ({
        page,
    }) => {
        await openRuleMenu(page, "Label series", "Edit");
        await dialog(page).getByLabel("Category").click();
        await page.locator(".q-menu .q-item").filter({ hasText: "Movies" }).click();
        await dialog(page).getByRole("button", { name: "Apply" }).click();
        await expect(ruleCard(page, "Label series")).toContainText("If label series → Movies");
        const preview = page.locator(".changed").filter({ hasText: "Severance.S02.1080p.WEB-DL" });
        await expect(preview).toContainText("(was: TV Shows)");
        await saveBar(page).getByRole("button", { name: "Discard" }).click();
        await expect(ruleCard(page, "Label series")).toContainText("If label series → TV Shows");
        await expect(page.locator(".changed")).toHaveCount(0);
    });

    test("a deletion asks for confirmation", async ({ page }) => {
        await openRuleMenu(page, "Label movies", "Delete");
        await expect(dialog(page)).toContainText(
            'Delete rule "Label movies"? The change applies after saving.'
        );
        await dialog(page).getByRole("button", { name: "Cancel" }).click();
        await expect(ruleCards(page)).toHaveCount(13);
        await openRuleMenu(page, "Label movies", "Delete");
        await dialog(page).getByRole("button", { name: "Delete" }).click();
        await expect(ruleCards(page)).toHaveCount(12);
        await expect(ruleCard(page, "Label movies")).toHaveCount(0);
    });

    test("the arrows change the order and the outer arrows are disabled", async ({ page }) => {
        const first = ruleCards(page).first();
        await expect(first.getByRole("button", { name: "Move rule up" })).toBeDisabled();
        await expect(
            ruleCards(page).last().getByRole("button", { name: "Move rule down" })
        ).toBeDisabled();
        await first.getByRole("button", { name: "Move rule down" }).click();
        await expect(ruleCards(page).nth(0)).toContainText("Label movies");
        await expect(ruleCards(page).nth(1)).toContainText("Label series");
    });
});
