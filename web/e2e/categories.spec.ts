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

test.describe("categories", () => {
    test.beforeEach(async ({ page }) => {
        await signIn(page);
        await page.goto("/categories");
        await expect(categoryList(page)).toHaveCount(6);
    });

    test("a chosen category opens in the editor and in the address", async ({ page }) => {
        await categoryItem(page, "Movies").click();
        await expect(page).toHaveURL(/\/categories\/[0-9a-f-]{36}$/);
        await expect(field(page, "Category name")).toHaveValue("Movies");
        await expect(field(page, "Library folder")).toHaveValue("VIDEO/Movies");
    });

    test("a new category appears in the list and discard removes it", async ({ page }) => {
        await page.getByRole("button", { name: "Add category" }).click();
        await expect(categoryList(page)).toHaveCount(7);
        await expect(categoryItem(page, "New category")).toContainText("No folder set");
        await expect(field(page, "Category name")).toHaveValue("New category");
        await saveBar(page).getByRole("button", { name: "Discard" }).click();
        await expect(categoryList(page)).toHaveCount(6);
    });

    test("a category used by rules cannot be deleted", async ({ page }) => {
        await categoryItem(page, "TV Shows").click();
        await page.getByRole("button", { name: "Delete category" }).click();
        await expect(dialog(page)).toContainText("Cannot delete the category");
        await expect(dialog(page)).toContainText(
            'Rules use category "TV Shows": "Label series", "TV episode by season number". Change or delete them first.'
        );
        await dialog(page).getByRole("button", { name: "Got it" }).click();
        await expect(categoryList(page)).toHaveCount(6);
    });

    test("an unused category is deleted after confirmation", async ({ page }) => {
        await page.getByRole("button", { name: "Add category" }).click();
        await page.getByRole("button", { name: "Delete category" }).click();
        await expect(dialog(page)).toContainText(
            'Delete category "New category"? Files already placed stay where they are.'
        );
        await dialog(page).getByRole("button", { name: "Delete" }).click();
        await expect(categoryList(page)).toHaveCount(6);
        await expect(categoryItem(page, "New category")).toHaveCount(0);
    });

    test("a server error is shown at the field and in the list", async ({ page }) => {
        await categoryItem(page, "Music").click();
        await field(page, "Library folder").fill("/Music");
        await saveBar(page).getByRole("button", { name: "Save" }).click();
        await expect(page.getByText('Path "/Music" contains an empty segment.')).toBeVisible();
        await expect(categoryItem(page, "Music").getByLabel("Has a problem")).toBeVisible();
    });

    test("the folder status follows the path in the field and is checked again after saving", async ({
        page,
    }) => {
        await categoryItem(page, "TV Shows").click();
        const working = page.getByText("The folder exists, is writable and hardlinks work");
        await expect(working).toBeVisible();
        await field(page, "Library folder").fill("VIDEO/Seires");
        await expect(working).toBeHidden();
        await expect(page.getByText("The folder has not been checked yet")).toBeVisible();
        await saveBar(page).getByRole("button", { name: "Save" }).click();
        await expect(
            page.locator(".q-card").getByText("Destination folder not found: VIDEO/Seires")
        ).toBeVisible();
        await expect(categoryItem(page, "TV Shows").getByLabel("Has a problem")).toBeVisible();
    });

    test("token buttons extend the path template", async ({ page }) => {
        await categoryItem(page, "TV Shows").click();
        const template = field(page, "Path template");
        await template.fill("{title}/");
        await page.getByRole("button", { name: "Insert {season}" }).click();
        await expect(template).toHaveValue("{title}/{season}");
    });

    test("Move shows a warning and disables cleanup", async ({ page }) => {
        await categoryItem(page, "Programs").click();
        await page.getByRole("radio", { name: /^Move/ }).click();
        await expect(
            page.getByText(
                "After placing, the torrent is removed from Transmission with its files. Make sure this is what you want."
            )
        ).toBeVisible();
        await expect(
            page.getByText("Cleanup does not apply to Move: the torrent is removed right away.")
        ).toBeVisible();
        await expect(page.getByRole("radio", { name: "Never" })).toHaveAttribute(
            "aria-disabled",
            "true"
        );
    });

    test("a preview by file name builds the path from the template", async ({ page }) => {
        await categoryItem(page, "TV Shows").click();
        await page.getByRole("button", { name: "File name" }).click();
        await field(page, "File name").fill("Severance.S02E03.1080p.WEB-DL.mkv");
        await expect(
            page.getByText("VIDEO/Series/Severance/Season 02/Severance.S02E03.1080p.WEB-DL.mkv")
        ).toBeVisible();
    });

    test("a rename is saved", async ({ page }) => {
        await categoryItem(page, "Books").click();
        await field(page, "Category name").fill("Books and magazines");
        await expect(categoryItem(page, "Books and magazines")).toBeVisible();
        await saveBar(page).getByRole("button", { name: "Save" }).click();
        await expect(page.getByText("Settings saved")).toBeVisible();
        await page.reload();
        await expect(categoryItem(page, "Books and magazines")).toBeVisible();
    });

    test.describe("template with a name pattern", () => {
        const mismatchedName = "Artist – 1984 – Album";
        const skipPolicy = "Do not place: the torrent goes to Needs attention";
        const preservePolicy = "Place, keeping the original folders";

        async function openMusicTemplate(page: Page): Promise<void> {
            await categoryItem(page, "Music").click();
            await page.getByRole("button", { name: "TV show", exact: true }).click();
            await page.getByRole("button", { name: "Music", exact: true }).click();
            await expect(field(page, "Name pattern (optional)")).toHaveValue(
                "^(?<artist>.+?) - (?<album>.+?) \\((?<year>[0-9]{4})\\)"
            );
            await expect(field(page, "Path template")).toHaveValue("{artist}/{year} - {album}");
            await expect(page.getByRole("radio", { name: preservePolicy })).toHaveAttribute(
                "aria-checked",
                "true"
            );
        }

        async function previewByName(page: Page, name: string): Promise<void> {
            await page.getByRole("button", { name: "File name" }).click();
            await field(page, "File name").fill(name);
        }

        test("the Music preset and a preview by name build a path with folders from the pattern", async ({
            page,
        }) => {
            await openMusicTemplate(page);
            await previewByName(page, "Artist - Album (1984) [FLAC]");
            await expect(
                page.getByText("Music/Artist/1984 - Album/Artist - Album (1984) [FLAC]")
            ).toBeVisible();
            await expect(page.locator(".plan-warning")).toHaveCount(0);
        });

        test("name pattern groups add token chips", async ({ page }) => {
            await openMusicTemplate(page);
            await expect(page.getByRole("button", { name: "Insert {artist}" })).toBeVisible();
            await expect(page.getByRole("button", { name: "Insert {album}" })).toBeVisible();
            await expect(page.getByRole("button", { name: "Insert {year}" })).toBeVisible();
            await expect(page.getByRole("button", { name: "Insert {season}" })).toBeVisible();
        });

        test("a mismatched name with Do not place shows the skip reason", async ({ page }) => {
            await openMusicTemplate(page);
            await page.getByRole("radio", { name: skipPolicy }).click();
            await previewByName(page, mismatchedName);
            await expect(page.locator(".q-banner.bg-negative")).toHaveText(
                'Name "Artist – 1984 – Album" does not match the name pattern of category "Music"'
            );
            await page.getByText("Skipped: 1").click();
            await expect(
                page.getByText(
                    'Template did not match: Name "Artist – 1984 – Album" does not match the name pattern of category "Music"'
                )
            ).toBeVisible();
            await expect(page.locator(".plan-warning")).toHaveCount(0);
        });

        test("a mismatched name with Place, keeping the original folders keeps the torrent path and warns", async ({
            page,
        }) => {
            await openMusicTemplate(page);
            await page.getByRole("radio", { name: skipPolicy }).click();
            await page.getByRole("radio", { name: preservePolicy }).click();
            await previewByName(page, mismatchedName);
            await expect(page.getByText("Music/Artist – 1984 – Album")).toBeVisible();
            await expect(page.locator(".plan-warning")).toHaveText(
                'The path template of category "Music" did not fully match: 1 file kept its original folder.'
            );
        });

        test("a broken regular expression gives an error at the name pattern field on save", async ({
            page,
        }) => {
            await categoryItem(page, "Music").click();
            await field(page, "Name pattern (optional)").fill("(?<artist>");
            await saveBar(page).getByRole("button", { name: "Save" }).click();
            await expect(
                page
                    .locator(".q-field")
                    .filter({ hasText: "Name pattern (optional)" })
                    .getByText(/^Regular expression does not compile: /)
            ).toBeVisible();
        });

        test("an unknown token gives an error at the template on save", async ({ page }) => {
            await categoryItem(page, "Music").click();
            await field(page, "Path template").fill("{band}/{year}");
            await saveBar(page).getByRole("button", { name: "Save" }).click();
            await expect(
                page
                    .locator(".q-field")
                    .filter({ hasText: "Path template" })
                    .getByText(
                        "Unknown token {band}. Allowed: {name}, {title}, {season}, {artist}, {album}, {year}."
                    )
            ).toBeVisible();
        });
    });

    test.describe("missing folder @visual", () => {
        test("the problem of a folder that does not exist is readable", async ({
            page,
        }, testInfo) => {
            await categoryItem(page, "TV Shows").click();
            await field(page, "Library folder").fill("VIDEO/Seires");
            await saveBar(page).getByRole("button", { name: "Save" }).click();
            const problem = page
                .locator(".q-card")
                .getByText("Destination folder not found: VIDEO/Seires");
            await expect(problem).toBeVisible();
            await expectReadable(problem);
            await expectNoHorizontalOverflow(page);
            await expect(page.getByText("Settings saved")).toBeHidden({ timeout: 10_000 });
            await problem.scrollIntoViewIfNeeded();
            await page.screenshot({
                path: `test-results/missing-folder-${testInfo.project.name}.png`,
            });
        });
    });

    test.describe("template block @visual", () => {
        test("the template block does not scroll sideways and the warning banner is readable", async ({
            page,
        }, testInfo) => {
            await categoryItem(page, "Music").click();
            await page.getByRole("button", { name: "TV show", exact: true }).click();
            await page.getByRole("button", { name: "Music", exact: true }).click();
            await page.getByRole("button", { name: "File name" }).click();
            await field(page, "File name").fill("Artist – 1984 – Album");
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
