import AxeBuilder from '@axe-core/playwright'
import { randomUUID } from 'node:crypto'
import type { APIRequestContext } from '@playwright/test'
import { test, expect, enterSignedConfiguration, saveAndReviewButton } from './fixtures.js'
import { testPassword } from './integration-auth.js'

// 044: the Cash at Bank (End of Month) chart against the real API.

// A user of its own: the chart sums every account, so other journeys' accounts must not be in it.
test.use({ storageState: { cookies: [], origins: [] } })

async function csrfHeaders(api: APIRequestContext) {
  const response = await api.get('/api/security/csrf-token')
  const { requestToken } = await response.json() as { requestToken: string }
  return { 'X-CSRF-TOKEN': requestToken }
}

/** Day 1 of the month `back` months ago, as yyyy-MM-dd. */
function monthStart(back: number): string {
  const now = new Date()
  const date = new Date(Date.UTC(now.getFullYear(), now.getMonth() - back, 1))
  return date.toISOString().slice(0, 10)
}

test('shows seeded balances and available amounts as bars, with hover and scroll', async ({ page }) => {
  const api = page.context().request
  const email = `dashboard-${randomUUID()}@example.test`
  const credentials = { email, password: testPassword }
  expect((await api.post('/api/security/register', { headers: await csrfHeaders(api), data: credentials })).status()).toBe(201)
  expect((await api.post('/api/security/login', { headers: await csrfHeaders(api), data: credentials })).status()).toBe(204)

  async function createAccount(description: string) {
    const response = await api.post('/api/accounts', {
      headers: await csrfHeaders(api), data: { description, currencyCode: 'AUD' },
    })
    expect(response.status()).toBe(201)
    return (await response.json() as { id: string }).id
  }
  await createAccount('Everyday')
  const loan = await createAccount('Home Loan')
  // The loan: 29 months back at $1,000, then $1,500 from last month. 29 ended months give 28 bars.
  for (const [back, amount] of [[29, 1000], [1, 1500]] as const) {
    const response = await api.post(`/api/accounts/${loan}/available-balances`, {
      headers: await csrfHeaders(api), data: { balanceDate: monthStart(back), amount },
    })
    expect(response.status()).toBe(201)
  }

  // The everyday account's balances arrive by import: $100 two months ago, $150 last month, $120 this month.
  await page.goto('/')
  await page.getByRole('button', { name: 'Everyday' }).click()
  await page.getByRole('button', { name: 'Import Transactions' }).click()
  await page.locator('#csv-file').setInputFiles({
    name: 'balances.csv',
    mimeType: 'text/csv',
    buffer: Buffer.from([
      'Date,Description,Amount,Balance',
      `${monthStart(2)},Opening,100.00,100.00`,
      `${monthStart(1)},Deposit,50.00,150.00`,
      `${monthStart(0)},Groceries,-30.00,120.00`,
    ].join('\n')),
  })
  await enterSignedConfiguration(page)
  await page.getByLabel('Balance Column (Optional)').selectOption('3')
  await saveAndReviewButton(page).click()
  const confirmed = page.waitForResponse((response) =>
    response.request().method() === 'POST' && response.url().includes('/confirm'))
  await page.getByRole('button', { name: 'Confirm Import' }).click()
  expect((await confirmed).ok()).toBe(true)

  await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Dashboard' }).click()
  await page.mouse.move(600, 40)
  await expect(page.getByRole('heading', { name: 'Cash at Bank (End of Month)' })).toBeVisible()
  const bars = page.getByRole('img', { name: /\d{4}:/ })
  await expect(bars).toHaveCount(28)

  // Newest first, from last month (this one has not ended): +$50 and the loan's +$500, then +$100.
  await expect(bars.nth(0)).toHaveAccessibleName(/: \+\$550\.00$/)
  await expect(bars.nth(1)).toHaveAccessibleName(/: \+\$100\.00$/)
  await expect(page.getByTestId('last-month-total')).toContainText('$1,650.00')
  await expect(page.getByTestId('prior-month-total')).toContainText('$1,100.00')

  // Opens on the latest month at the left, with 12 months in view and the rest reached by scrolling.
  await expect(bars.nth(0)).toBeInViewport()
  await expect(bars.nth(11)).toBeInViewport()
  await expect(bars.nth(12)).not.toBeInViewport({ ratio: 0.5 })
  const scroller = page.locator('[data-part="scroller"]')
  expect(await scroller.evaluate((element) => element.scrollLeft)).toBe(0)
  expect(await scroller.evaluate((element) => element.scrollWidth > element.clientWidth)).toBe(true)

  await bars.nth(0).hover()
  const panel = page.getByRole('tooltip')
  await expect(panel.getByRole('group', { name: 'Everyday' })).toHaveText('Everyday Available Balance - Balance $150.00')
  await expect(panel.getByRole('group', { name: 'Home Loan' })).toHaveText('Home Loan Available Balance $1,500.00 Balance -')
  const accessibility = await new AxeBuilder({ page })
    .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'])
    .analyze()
  expect(accessibility.violations).toEqual([])
  await page.keyboard.press('Escape')
  await expect(panel).toHaveCount(0)

  await scroller.evaluate((element) => { element.scrollLeft = element.scrollWidth })
  await expect(bars.nth(27)).toBeInViewport()
})
