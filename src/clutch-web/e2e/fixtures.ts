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

/**
 * Enters a new configuration for a "Date, Description, Amount" file in the panel, which is enabled
 * once a file is chosen and must have nothing selected. The name must be unique to the user.
 */
export async function enterSignedConfiguration(page: Page, name = `Journey ${crypto.randomUUID()}`) {
  await page.getByLabel('Configuration Name').fill(name)
  await page.getByLabel('Transaction Date Column').selectOption('0')
  await page.getByLabel('Description Column').selectOption('1')
  await page.getByLabel('Date Format').selectOption('yyyy-MM-dd')
  await page.getByLabel('Amount Mapping').selectOption('Signed')
  await page.getByLabel('Signed Amount Column').selectOption('2')
  await page.getByLabel('Incoming Transactions Use').selectOption('Positive')
  await page.getByLabel('Number Format Used in This File').selectOption('dot-decimal-comma-grouping')
}

/** The review button while the panel holds a new or changed configuration. */
export const saveAndReviewButton = (page: Page) =>
  page.getByRole('button', { name: 'Save Configuration & Review Import', exact: true })

export { expect }

/** Dashboard is the landing page (046), so journeys that start on Accounts go there as a user would. */
export async function openAccounts(page: Page) {
  const accounts = page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Accounts', exact: true })
  await accounts.click()
  // Leave the navigation collapsed and unfocused, as it is on arrival.
  await accounts.blur()
  await page.mouse.move(600, 400)
}

export async function gotoAccounts(page: Page) {
  await page.goto('/')
  await openAccounts(page)
}
