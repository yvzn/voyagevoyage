import { defineConfig, devices } from '@playwright/test';

/**
 * E2E tests run against an already running stack (Aspire AppHost):
 *   front  -> http://localhost:4200
 *   batch  -> http://localhost:7137 (debug endpoints, used for holidays import and anomaly detection)
 *   ocr    -> http://localhost:7138 (optional: ocr.spec.ts is skipped when it is not running)
 *
 * Start the stack first (`aspire run` from /apphost), then `npm test` from /e2e.
 */
export const FRONT_URL = process.env.E2E_FRONT_URL ?? 'http://localhost:4200';
export const BATCH_URL = process.env.E2E_BATCH_URL ?? 'http://localhost:7137';
export const OCR_URL = process.env.E2E_OCR_URL ?? 'http://localhost:7138';

export default defineConfig({
  testDir: './tests',
  // Single scenario sharing state between steps: no parallelism.
  fullyParallel: false,
  workers: 1,
  retries: 0,
  timeout: 5 * 60 * 1000,
  expect: { timeout: 10_000 },
  reporter: [['list'], ['html', { open: 'never' }]],
  use: {
    baseURL: FRONT_URL,
    locale: 'en-US',
    timezoneId: 'Europe/Paris',
    actionTimeout: 15_000,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'], channel: process.env.E2E_CHANNEL } }],
});
