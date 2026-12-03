import AxeBuilder from '@axe-core/playwright'
import type { Page } from '@playwright/test'
import { test, expect, gotoAccounts, openAccounts } from './fixtures.js'

// 033: record, list, reload and delete an available balance against the real API.

const form = (page: Page) => page.getByRole('form', { name: 'Account and Available Balance' })
const dateField = (page: Page) => form(page).getByLabel('Available Balance Date')
const amountField = (page: Page) => form(page).getByRole('textbox', { name: 'Available Balance', exact: true })
const saveButton = (page: Page) => form(page).getByRole('button', { name: 'Save', exact: true })
const table = (page: Page) => page.getByRole('table', { name: 'Available balances for this account' })
const emptyMessage = (page: Page) => page.getByText('Save an available balance to see it here.')

async function createAccount(page: Page, description: string) {
  await page.getByLabel('Account Description').fill(description)
  await page.getByLabel('Currency').selectOption('AUD')
  await page.getByRole('button', { name: 'Add Account' }).click()
  await expect(page.getByRole('heading', { name: 'Account Details' })).toBeVisible()
}

async function save(page: Page, date: string, amount: string) {
  await dateField(page).fill(date)
  await amountField(page).fill(amount)
  const response = page.waitForResponse((candidate) =>
    candidate.request().method() === 'POST' && candidate.url().endsWith('/available-balances'))
  await saveButton(page).click()
  expect((await response).status()).toBe(201)
}

/** The date and amount of each row, as the browser formats them. */
async function rows(page: Page) {
  return table(page).locator('tbody tr').evaluateAll((elements) => elements.map((element) =>
    Array.from(element.querySelectorAll('td')).slice(0, 2).map((cell) => cell.textContent ?? '')))
}

async function formatted(page: Page, date: string, amount: number) {
  return page.evaluate(([day, value]) => [
    new Intl.DateTimeFormat(undefined, { dateStyle: 'medium' }).format(new Date(`${day}T00:00:00`)),
    new Intl.NumberFormat(undefined, { style: 'currency', currency: 'AUD', currencyDisplay: 'narrowSymbol' })
      .format(Number(value)),
  ], [date, String(amount)] as const)
}

async function expectNoAxeViolations(page: Page) {
  const accessibility = await new AxeBuilder({ page })
    .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'])
    .analyze()
  expect(accessibility.violations).toEqual([])
}

test('records, lists, reloads and deletes an available balance', async ({ page }) => {
  const description = `Available balance journey ${Date.now()}`
  await gotoAccounts(page)
  await expect(page.getByRole('heading', { name: 'Your Accounts' })).toBeVisible()
  const opened = Date.now()
  await createAccount(page, description)
  await expect(emptyMessage(page)).toBeVisible()

  // Nothing to save yet; then nothing is saved without both fields.
  await expect(saveButton(page)).toBeDisabled()
  await dateField(page).fill('2025-01-15')
  await saveButton(page).click()
  await expect(form(page).getByText('Enter an amount', { exact: true })).toBeVisible()
  await expect(emptyMessage(page)).toBeVisible()

  await save(page, '2025-01-15', '1250.50')
  await expect(table(page).locator('tbody tr')).toHaveCount(1)
  // SC-001: well under 30 seconds from opening the account.
  expect(Date.now() - opened).toBeLessThan(30_000)
  await expect(dateField(page)).toHaveValue('')
  await expect(amountField(page)).toHaveValue('')
  await save(page, '2025-02-15', '-12.50')

  const expected = [
    await formatted(page, '2025-02-15', -12.5),
    await formatted(page, '2025-01-15', 1250.5),
  ]
  await expect.poll(() => rows(page)).toEqual(expected)
  await expectNoAxeViolations(page)

  // A second entry for a listed date is refused on the date field.
  await dateField(page).fill('2025-01-15')
  await amountField(page).fill('1')
  await saveButton(page).click()
  await expect(form(page).getByText('An available balance already exists for this date')).toBeVisible()

  // SC-002: both entries are still there after a reload.
  await page.reload()
  await openAccounts(page)
  await page.getByRole('button', { name: description }).click()
  await expect.poll(() => rows(page)).toEqual(expected)

  const [newestDate] = expected[0]!
  await page.getByRole('button', { name: `Delete available balance ${newestDate}` }).click()
  const dialog = page.getByRole('alertdialog', { name: 'Delete Available Balance' })
  await expect(dialog.getByRole('button', { name: 'Cancel' })).toBeFocused()
  await expectNoAxeViolations(page)
  await dialog.getByRole('button', { name: 'Cancel' }).click()
  await expect.poll(() => rows(page)).toEqual(expected)

  await page.getByRole('button', { name: `Delete available balance ${newestDate}` }).click()
  const response = page.waitForResponse((candidate) => candidate.request().method() === 'DELETE')
  await dialog.getByRole('button', { name: 'Delete', exact: true }).click()
  expect((await response).status()).toBe(204)
  await expect(dialog).toHaveCount(0)
  await expect(page.getByText(`Available balance for ${newestDate} deleted`)).toBeVisible()
  await expect.poll(() => rows(page)).toEqual([expected[1]])

  await page.reload()
  await openAccounts(page)
  await page.getByRole('button', { name: description }).click()
  await expect.poll(() => rows(page)).toEqual([expected[1]])
})

test('shows progress within 500 ms while a save and a delete are pending', async ({ page }) => {
  await gotoAccounts(page)
  await expect(page.getByRole('heading', { name: 'Your Accounts' })).toBeVisible()
  await createAccount(page, `Available balance progress ${Date.now()}`)
  await page.route('**/api/accounts/*/available-balances**', async (route) => {
    if (route.request().method() !== 'GET') {
      await new Promise((resolve) => setTimeout(resolve, 1500))
    }
    await route.continue()
  })

  await dateField(page).fill('2025-01-15')
  await amountField(page).fill('10')
  await saveButton(page).click()
  await expect(form(page).getByRole('button', { name: 'Saving…' })).toBeDisabled({ timeout: 500 })
  await expect(table(page).locator('tbody tr')).toHaveCount(1)

  await page.getByRole('button', { name: /^Delete available balance / }).click()
  const dialog = page.getByRole('alertdialog')
  await dialog.getByRole('button', { name: 'Delete', exact: true }).click()
  await expect(dialog.getByRole('button', { name: 'Deleting…' })).toBeDisabled({ timeout: 500 })
  await expect(emptyMessage(page)).toBeVisible()
})
