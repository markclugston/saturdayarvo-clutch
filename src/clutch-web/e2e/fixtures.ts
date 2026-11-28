import { test as base, expect } from '@playwright/test'
import type { Page } from '@playwright/test'

type AuthenticatedFixtures = {
  authenticatedPage: Page
}

export const test = base.extend<AuthenticatedFixtures>({
  authenticatedPage: async ({ page }, use) => {
    if (!process.env.PLAYWRIGHT_STORAGE_STATE) {
      throw new Error('Set PLAYWRIGHT_STORAGE_STATE to a secured authenticated browser state file.')
    }

    await use(page)
  },
})

/** Opens the settings entry form and names the new settings, which must be unique to the user. */
export async function enterNewImportSettings(page: Page, name = `Journey ${crypto.randomUUID()}`) {
  await page.getByRole('button', { name: 'Enter New Settings' }).click()
  await page.getByLabel('Setting Name').fill(name)
}

export { expect }
