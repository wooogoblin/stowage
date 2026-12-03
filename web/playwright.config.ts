import { defineConfig } from "@playwright/test";

const port = 5174;

export default defineConfig({
    testDir: "e2e",
    fullyParallel: false,
    workers: 1,
    forbidOnly: !!process.env.CI,
    retries: 0,
    reporter: [
        ["list"],
        ["html", { open: "never", outputFolder: "playwright-report" }],
        ...(process.env.CI
            ? ([["github"], ["json", { outputFile: "reports/e2e.json" }]] as const)
            : []),
    ],
    timeout: 30_000,
    expect: { timeout: 5_000 },
    use: {
        baseURL: `http://127.0.0.1:${port}`,
        channel: process.env.CI ? undefined : "chrome",
        locale: "ru-RU",
        timezoneId: "UTC",
        trace: "retain-on-failure",
        screenshot: "only-on-failure",
    },
    projects: [
        {
            name: "desktop",
            use: { viewport: { width: 1280, height: 800 }, colorScheme: "light" },
        },
        {
            name: "mobile",
            use: { viewport: { width: 390, height: 844 }, colorScheme: "light" },
        },
        {
            name: "dark",
            grep: /@visual/,
            use: { viewport: { width: 1280, height: 800 }, colorScheme: "dark" },
        },
    ],
    webServer: {
        command: `npm run dev:mock -- --port ${port} --strictPort`,
        url: `http://127.0.0.1:${port}`,
        reuseExistingServer: !process.env.CI,
        timeout: 60_000,
    },
});
