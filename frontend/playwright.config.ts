import { defineConfig } from '@playwright/test';

/**
 * End-to-end tests run against a real, already running stack:
 *   API  -> http://localhost:5103 (Development environment, seeded)
 *   App  -> http://localhost:4203 (npm start)
 * They create their own patient account, so they can run against the demo database repeatedly.
 */
export default defineConfig({
  testDir: './e2e',
  timeout: 60_000,
  expect: { timeout: 10_000 },
  fullyParallel: false,
  retries: process.env['CI'] ? 1 : 0,
  reporter: [['list'], ['html', { open: 'never', outputFolder: 'playwright-report' }]],
  outputDir: 'test-results',
  use: {
    baseURL: process.env['E2E_BASE_URL'] ?? 'http://localhost:4203',
    // Uses the locally installed Google Chrome; run `npx playwright install chromium` and drop this line to use the bundled one.
    channel: 'chrome',
    headless: true,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
});
