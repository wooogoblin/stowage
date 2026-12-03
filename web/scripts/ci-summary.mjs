import { existsSync, readFileSync } from "node:fs";

function readJson(path) {
    return existsSync(path) ? JSON.parse(readFileSync(path, "utf8")) : null;
}

const vitest = readJson("reports/vitest.json");
const e2e = readJson("reports/e2e.json");
const rows = ["| Suite | Passed | Failed | Skipped | Flaky |", "|---|---|---|---|---|"];

if (vitest) {
    const skipped = vitest.numPendingTests + vitest.numTodoTests;
    rows.push(`| Vitest | ${vitest.numPassedTests} | ${vitest.numFailedTests} | ${skipped} | – |`);
} else {
    rows.push("| Vitest | did not run | | | |");
}

if (e2e) {
    const { expected, unexpected, skipped, flaky } = e2e.stats;
    rows.push(`| Playwright | ${expected} | ${unexpected} | ${skipped} | ${flaky} |`);
} else {
    rows.push("| Playwright | did not run | | | |");
}

console.log(["### Web tests", "", ...rows, ""].join("\n"));
