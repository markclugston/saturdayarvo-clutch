import { defineConfig, devices } from '@playwright/test'

const webPort = process.env.CLUTCH_E2E_WEB_PORT ?? '5174'
// These need the development server: error-boundary.spec.ts injects faults into source modules, and
// startup.spec.ts counts session requests, which differ in a built app.
const devPort = '5175'
const sourceSpecs = ['error-boundary.spec.ts', 'startup.spec.ts']

// The style guide has its own config. The live-backend journeys run in playwright.integration.config.ts.
const ignored = [
  'style-guide.spec.ts',
  'accounts-available-balance.spec.ts',
  'accounts-delete.spec.ts',
  'accounts-import.spec.ts',
  'accounts-transaction-delete.spec.ts',
  'active-import.spec.ts',
  'admin-import-limits.spec.ts',
  'asset-edit-lease.spec.ts',
  'categories-groups.spec.ts',
  'csv-file-configurations.spec.ts',
  'dashboard.spec.ts',
  'mortgages.spec.ts',
  'theme-selector.spec.ts',
]

export default defineConfig({
  testDir: './e2e',
  fullyParallel: true,
  // Several journeys are animation- and layout-heavy; more workers starve them and break the wall-clock assertions.
  workers: 2,
  forbidOnly: Boolean(process.env.CI),
  retries: process.env.CI ? 2 : 0,
  reporter: 'list',
  use: {
    baseURL: process.env.PLAYWRIGHT_BASE_URL ?? `http://127.0.0.1:${webPort}`,
    storageState: process.env.PLAYWRIGHT_STORAGE_STATE,
    trace: 'retain-on-failure',
    // Journeys must not depend on animation timing (FR-012 transitions are checked in style-guide.spec.ts).
    reducedMotion: 'reduce',
  },
  projects: [
    {
      name: 'chromium',
      testIgnore: [...ignored, ...sourceSpecs],
      use: { ...devices['Desktop Chrome'] },
    },
    {
      name: 'chromium-source',
      testMatch: sourceSpecs,
      use: { ...devices['Desktop Chrome'], baseURL: process.env.PLAYWRIGHT_BASE_URL ?? `http://127.0.0.1:${devPort}` },
    },
  ],
  webServer: [
    {
      command: `npx vite build --logLevel error && npx vite preview --host 127.0.0.1 --port ${webPort} --strictPort`,
      url: `http://127.0.0.1:${webPort}`,
      reuseExistingServer: false,
    },
    {
      // --bypass-lock lets it start while the app's own development server is running.
      command: `npm run dev -- --host 127.0.0.1 --port ${devPort} --strictPort --bypass-lock`,
      url: `http://127.0.0.1:${devPort}`,
      reuseExistingServer: false,
    },
  ],
})
