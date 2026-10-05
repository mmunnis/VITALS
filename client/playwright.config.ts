import { defineConfig, devices } from '@playwright/test';

/**
 * End-to-end tests (sub-project 2 spec 7): `npm run e2e`. Playwright starts VITALS with `dotnet run` on data of its own
 * (e2e/start-vitals.mjs), drives Chromium through http://localhost:4200 and stops VITALS afterwards. The tests share one
 * sample database, so they run one at a time. Install the browser once with `npm run e2e:install`.
 */
export default defineConfig({
  testDir: './e2e',
  outputDir: './e2e-results',
  fullyParallel: false,
  workers: 1,
  retries: 0,
  timeout: 90_000,
  expect: { timeout: 15_000 },
  reporter: [['list']],
  use: {
    baseURL: 'http://localhost:4200',
    trace: 'retain-on-failure',
    viewport: { width: 1440, height: 900 },
    colorScheme: 'light',
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'], viewport: { width: 1440, height: 900 } } }],
  webServer: {
    command: 'node e2e/start-vitals.mjs',
    // The Angular dev server listens once its first build is done, on 127.0.0.1 or ::1 depending on the machine.
    port: 4200,
    reuseExistingServer: false,
    // SIGTERM lets the script stop dotnet run, the API and the dev server, and remove its temporary folder.
    gracefulShutdown: { signal: 'SIGTERM', timeout: 20_000 },
    timeout: 600_000,
    stdout: 'ignore',
    stderr: 'pipe',
  },
});
