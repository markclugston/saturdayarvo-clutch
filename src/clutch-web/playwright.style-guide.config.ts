import { defineConfig, devices } from '@playwright/test'

const webPort = process.env.CLUTCH_E2E_WEB_PORT ?? '5174'

export default defineConfig({
  testDir: './e2e',
  testMatch: 'style-guide.spec.ts',
  fullyParallel: true,
  // Layout and scroll checks measure the page; with a worker per core, one in a full run fails by
  // timing alone, and a different one each run. Six passed all of them.
  workers: process.env.CI ? undefined : 6,
  forbidOnly: Boolean(process.env.CI),
  retries: process.env.CI ? 2 : 0,
  reporter: 'list',
  use: {
    baseURL: process.env.PLAYWRIGHT_BASE_URL ?? `http://127.0.0.1:${webPort}`,
    trace: 'retain-on-failure',
    reducedMotion: 'reduce',
  },
  expect: {
    toHaveScreenshot: { animations: 'disabled', maxDiffPixelRatio: 0.02 },
  },
  projects: [
    {
      name: 'desktop-1024',
      use: { ...devices['Desktop Chrome'], viewport: { width: 1024, height: 768 } },
    },
    {
      name: 'desktop-1440',
      use: { ...devices['Desktop Chrome'], viewport: { width: 1440, height: 900 } },
    },
  ],
  webServer: {
    command: `npx vite build --logLevel error && npx vite preview --host 127.0.0.1 --port ${webPort} --strictPort`,
    url: `http://127.0.0.1:${webPort}`,
    reuseExistingServer: false,
  },
})
