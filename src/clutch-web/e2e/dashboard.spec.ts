import AxeBuilder from '@axe-core/playwright'
import { randomUUID } from 'node:crypto'
import type { APIRequestContext, Locator } from '@playwright/test'
import { test, expect, enterSignedConfiguration, saveAndReviewButton, gotoAccounts } from './fixtures.js'
import { testPassword } from './integration-auth.js'

// 045 delta chart and 046 balance chart against the real API.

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

test('shows seeded balances and available amounts as bars and a line, with line hover and scroll', async ({ page }) => {
  const api = page.context().request
  const email = `dashboard-${randomUUID()}@example.test`
  const credentials = { email, password: testPassword }
  expect((await api.post('/api/security/register', { headers: await csrfHeaders(api), data: credentials })).status()).toBe(201)
  expect((await api.post('/api/security/login', { headers: await csrfHeaders(api), data: credentials })).status()).toBe(204)

  async function createAccount(description: string) {
    const response = await api.post('/api/accounts', {
      headers: await csrfHeaders(api), data: { description },
    })
    expect(response.status()).toBe(201)
    return (await response.json() as { id: string }).id
  }
  await createAccount('Everyday')
  // 049: an asset valued at the two latest month ends.
  const asset = await api.post('/api/assets', {
    headers: await csrfHeaders(api),
    data: {
      name: 'House',
      valuations: [{ value: 1000, valuationDate: monthStart(2) }, { value: 1200, valuationDate: monthStart(1) }],
    },
  })
  expect(asset.status()).toBe(201)
  const loan = await createAccount('Home Loan')
  // The loan: 29 months back at $1,000, then $1,500 from last month. 29 ended months give 28 bars.
  for (const [back, amount] of [[29, 1000], [1, 1500]] as const) {
    const response = await api.post(`/api/accounts/${loan}/available-balances`, {
      headers: await csrfHeaders(api), data: { balanceDate: monthStart(back), amount },
    })
    expect(response.status()).toBe(201)
  }

  // The everyday account's balances arrive by import: $100 two months ago, $150 last month, $120 this month.
  await gotoAccounts(page)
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
  await page.getByRole('navigation', { name: 'Dashboard' }).getByRole('button', { name: 'Cash at Bank' }).click()
  await page.mouse.move(600, 40)
  const card = (name: string) =>
    page.locator('section section').filter({ has: page.getByRole('heading', { name, exact: true }) })
  // 068: Cash at Bank shows only its two cards; the Net Position card is on the Balance Sheet.
  await expect(page.getByRole('heading', { level: 2 }).first()).toHaveText('Cash at Bank')
  await expect(page.getByRole('heading', { level: 2, name: /Net Position/ })).toHaveCount(0)
  // 050: Assets counts the accounts once, in Savings: the everyday account's latest $120.
  const list = await (await api.get('/api/assets')).json() as {
    assets: Array<{ name: string; latestValuation: { value: number } }>
    totalValue: string
  }
  expect(list.assets.map((item) => [item.name, item.latestValuation.value])).toEqual([['Savings', 120], ['House', 1200]])
  expect(list.totalValue).toBe('1320.00')
  const delta = card('Cash at Bank Delta')
  const line = card('Cash at Bank')
  await expect(delta).toBeVisible()
  // 072: one set of cards, with no currency code.
  await expect(delta).toHaveCount(1)
  await expect(line).toHaveCount(1)
  await expect(page.locator('body')).not.toContainText(/\b(AUD|USD|JPY)\b/)
  // 051: each card is dated the last day of last month, under its title.
  const today = new Date()
  const lastMonthEnd = new Date(today.getFullYear(), today.getMonth(), 0)
  const asOf = `As of ${lastMonthEnd.getDate()} ${['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'][lastMonthEnd.getMonth()]} ${lastMonthEnd.getFullYear()}`
  for (const each of [line, delta]) {
    await expect(each.locator('h2 + p')).toHaveText(asOf)
  }
  const bars = delta.getByRole('img', { name: /\d{4}:/ })
  await expect(bars).toHaveCount(28)

  // Newest first, from last month (this one has not ended): +$50 and the loan's +$500, then +$100.
  await expect(bars.nth(0)).toHaveAccessibleName(/: \+\$550\.00$/)
  await expect(bars.nth(1)).toHaveAccessibleName(/: \+\$100\.00$/)
  await expect(page.getByTestId('last-month-total')).toContainText('$1,650.00')
  await expect(page.getByTestId('prior-month-total')).toContainText('$1,100.00')

  // Opens on the latest month at the left, with 12 months in view and the rest reached by scrolling.
  await bars.nth(0).scrollIntoViewIfNeeded()
  await expect(bars.nth(0)).toBeInViewport()
  await expect(bars.nth(11)).toBeInViewport()
  await expect(bars.nth(12)).not.toBeInViewport({ ratio: 0.5 })
  const scroller = delta.locator('[data-part="scroller"]')
  expect(await scroller.evaluate((element) => element.scrollLeft)).toBe(0)
  expect(await scroller.evaluate((element) => element.scrollWidth > element.clientWidth)).toBe(true)

  // The delta chart has no hover panel (046 FR-012).
  await bars.nth(0).hover()
  const panel = page.getByRole('tooltip')
  await expect(panel).toHaveCount(0)
  const accessibility = await new AxeBuilder({ page })
    .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'])
    .analyze()
  expect(accessibility.violations).toEqual([])

  await scroller.evaluate((element) => { element.scrollLeft = element.scrollWidth })
  await expect(bars.nth(27)).toBeInViewport()

  // The line card below: the month-end totals themselves, over the same 28 months.
  const points = line.getByRole('img', { name: /\d{4}:/ })
  await expect(points).toHaveCount(28)
  await expect(points.nth(0)).toHaveAccessibleName(/: \$1,650\.00$/)
  await expect(points.nth(1)).toHaveAccessibleName(/: \$1,100\.00$/)
  await expect(points.nth(2)).toHaveAccessibleName(/: \$1,000\.00$/)
  await expect(points.nth(27)).toHaveAccessibleName(/: \$1,000\.00$/)
  await points.nth(0).scrollIntoViewIfNeeded()
  await expect(points.nth(11)).toBeInViewport()
  await expect(points.nth(12)).not.toBeInViewport({ ratio: 0.5 })

  await points.nth(0).hover()
  await expect(panel).toHaveText(/^[A-Z][a-z]{2} \d{4}\$1,650\.00$/)
  await page.keyboard.press('Escape')
  await expect(panel).toHaveCount(0)

  // 048: the panel covers its month's point and stays inside the chart.
  async function expectPanelOverPoint(month: Locator) {
    const label = (await month.getAttribute('aria-label'))!
    await expect(panel).toContainText(label.slice(0, label.indexOf(':')))
    // Half a pixel of slack for sub-pixel layout.
    type Box = { x: number, y: number, width: number, height: number }
    const expectInside = (inner: Box, outer: Box) => {
      expect(inner.x, label).toBeGreaterThanOrEqual(outer.x - 0.5)
      expect(inner.y, label).toBeGreaterThanOrEqual(outer.y - 0.5)
      expect(inner.x + inner.width, label).toBeLessThanOrEqual(outer.x + outer.width + 0.5)
      expect(inner.y + inner.height, label).toBeLessThanOrEqual(outer.y + outer.height + 0.5)
    }
    // The boxes are read one at a time, so read them again while the layout is still moving.
    await expect(async () => {
      const point = (await month.locator('[data-part="point"]').boundingBox())!
      const box = (await panel.boundingBox())!
      const frame = (await panel.locator('..').boundingBox())!
      expectInside(point, box)
      expectInside(box, frame)
    }).toPass({ timeout: 5000 })
  }

  // Leaving the chart first, so the last panel is not in the way of the next month.
  async function hoverEach(indexes: number[]) {
    for (const index of indexes) {
      await page.mouse.move(0, 0)
      await expect(panel).toHaveCount(0)
      await points.nth(index).hover()
      await expectPanelOverPoint(points.nth(index))
    }
  }
  const visible = Array.from({ length: 12 }, (_, index) => index)
  await hoverEach(visible)

  await page.mouse.move(0, 0)
  for (const index of visible) {
    await points.nth(index).focus()
    await expectPanelOverPoint(points.nth(index))
  }
  await points.nth(11).blur()

  const lineScroller = line.locator('[data-part="scroller"]')
  await lineScroller.evaluate((element) => { element.scrollLeft = element.scrollWidth })
  await expect(points.nth(27)).toBeInViewport()
  await hoverEach([27, 20])
})

// 058 quickstart.md "Browser" scenarios 1, 2, 5 and 6 against the real API.
test('shows each qualifying asset\'s running net position and latest valuation, with a hover panel', async ({ page }) => {
  const api = page.context().request
  const credentials = { email: `dashboard-assets-${randomUUID()}@example.test`, password: testPassword }
  expect((await api.post('/api/security/register', { headers: await csrfHeaders(api), data: credentials })).status()).toBe(201)
  expect((await api.post('/api/security/login', { headers: await csrfHeaders(api), data: credentials })).status()).toBe(204)

  async function createAccount(description: string) {
    const response = await api.post('/api/accounts', {
      headers: await csrfHeaders(api), data: { description },
    })
    expect(response.status()).toBe(201)
    return (await response.json() as { id: string }).id
  }
  const rent = await createAccount('Rent In')
  const bills = await createAccount('Bills Out')

  async function importRows(account: string, rows: string[], withBalance = false) {
    await gotoAccounts(page)
    await page.getByRole('button', { name: account }).click()
    await page.getByRole('button', { name: 'Import Transactions' }).click()
    const header = withBalance ? 'Date,Description,Amount,Balance' : 'Date,Description,Amount'
    await page.locator('#csv-file').setInputFiles({
      name: 'rows.csv', mimeType: 'text/csv', buffer: Buffer.from([header, ...rows].join('\n')),
    })
    await enterSignedConfiguration(page)
    if (withBalance) {
      await page.getByLabel('Balance Column (Optional)').selectOption('3')
    }
    await saveAndReviewButton(page).click()
    const confirmed = page.waitForResponse((response) =>
      response.request().method() === 'POST' && response.url().includes('/confirm'))
    await page.getByRole('button', { name: 'Confirm Import' }).click()
    expect((await confirmed).ok()).toBe(true)
  }
  // Bills Out has no descriptions, so it is a loan account: payments in are expense, and its latest
  // balance (-$925,815.00) is the asset's debt (FR-014). With the rent, $136,356 is invested (061 US1).
  await importRows('Bills Out', [`${monthStart(2)},Plumber,130000.00,-934171.00`, `${monthStart(1)},Rates,8356.00,-925815.00`], true)
  await importRows('Rent In', [`${monthStart(1)},Weekly rent,2000.00`])

  // The asset links both accounts; its rules are saved under an edit, as the UI does.
  const created = await api.post('/api/assets', {
    headers: await csrfHeaders(api),
    data: {
      name: 'Rental Unit',
      valuations: [{ value: 1500000, valuationDate: monthStart(2) }, { value: 1594000, valuationDate: monthStart(1) }],
    },
  })
  expect(created.status()).toBe(201)
  const asset = await created.json() as { id: string; valuations: Array<{ id: string; value: number; valuationDate: string }> }
  const lease = await api.post(`/api/assets/${asset.id}/edits`, { headers: await csrfHeaders(api) })
  expect(lease.status()).toBe(201)
  const { editId } = await lease.json() as { editId: string }
  const saved = await api.put(`/api/assets/${asset.id}`, {
    headers: await csrfHeaders(api),
    data: {
      name: 'Rental Unit',
      valuations: asset.valuations,
      editId,
      incomeAccounts: [{ accountId: rent, descriptions: ['Rent'] }],
      expenseAccounts: [{ accountId: bills, descriptions: [] }],
    },
  })
  expect(saved.status()).toBe(200)

  await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Dashboard' }).click()
  // 068: the asset cards are on the Properties tab, not Cash at Bank.
  await expect(page.getByRole('heading', { name: 'Rental Unit', exact: true })).toHaveCount(0)
  await page.getByRole('navigation', { name: 'Dashboard' }).getByRole('button', { name: 'Properties' }).click()
  const card = page.locator('section section').filter({ has: page.getByRole('heading', { name: 'Rental Unit', exact: true }) })
  await expect(card).toBeVisible()
  // The same card shows the badge, the three sections and the chart's total (061 US1–US3).
  await expect(card.getByTestId('asset-badge')).toHaveText('You Are Better Off')
  await expect(card.getByTestId('asset-cash-invested')).toContainText('$136,356')
  await expect(card.getByTestId('asset-better-off')).toContainText('+$531,829')
  await expect(card.getByTestId('asset-better-off')).toContainText('$531,829 ahead of your total cash invested.')
  await expect(card.getByRole('img', { name: 'Debt 58%, Your Equity 42%' })).toBeVisible()
  await expect(card.getByTestId('asset-ownership')).toContainText('$925,815')
  await expect(card.getByTestId('asset-ownership')).toContainText('$668,185')
  await expect(card.getByTestId('asset-chart-total')).toContainText(/Total As At \w{3} \d{4}:\s*\$136,356/)
  await expect(page.getByRole('main')).not.toContainText(/outlay/i)
  const months = card.getByRole('img', { name: /\d{4}: cash invested/ })
  await expect(months).toHaveCount(2)
  await expect(months.nth(0)).toHaveAccessibleName(/: cash invested \+\$136,356\.00$/)
  await expect(months.nth(1)).toHaveAccessibleName(/: cash invested \+\$130,000\.00$/)

  // Wide screens put the three sections side by side.
  const box = async (testId: string) => (await card.getByTestId(testId).boundingBox())!
  expect((await box('asset-better-off')).y).toBe((await box('asset-cash-invested')).y)
  expect((await box('asset-ownership')).y).toBe((await box('asset-cash-invested')).y)

  // An information icon explains its figure to the keyboard, and Escape closes it (US4).
  const tip = page.locator('[data-slot="tooltip-popup"]')
  await card.getByRole('button', { name: 'About Total Cash Invested' }).focus()
  await page.keyboard.press('Tab')
  await expect(card.getByRole('button', { name: 'About Better Off By' })).toBeFocused()
  await expect(tip).toHaveText('The valuation less the debt less the total cash invested.')
  await page.keyboard.press('Escape')
  await expect(tip).toHaveCount(0)

  // Hover and focus show month, cash invested, income and expense; leaving closes it.
  const panel = page.getByRole('tooltip')
  await months.nth(1).hover()
  await expect(panel).toBeVisible()
  await page.mouse.move(0, 0)
  await expect(panel).toHaveCount(0)
  // Focus is steadier than a pointer while the plot height settles, so it reads the panel's rows.
  await months.nth(0).focus()
  await expect(panel).toContainText('Cash Invested+$136,356.00')
  await expect(panel).toContainText('Income+$2,000.00')
  await expect(panel).toContainText('Expense+$8,356.00')
  await months.nth(0).blur()
  await expect(panel).toHaveCount(0)

  // Narrow screens move the badge under the title and stack the sections, in order, above the chart.
  await page.setViewportSize({ width: 390, height: 800 })
  // Retried as one: the page is still reflowing just after the resize.
  await expect(async () => {
    const stacked = [
      (await card.getByRole('heading', { name: 'Rental Unit' }).boundingBox())!,
      await box('asset-badge'),
      await box('asset-cash-invested'),
      await box('asset-better-off'),
      await box('asset-ownership'),
      await box('asset-chart-total'),
      (await months.nth(0).boundingBox())!,
    ]
    for (let index = 1; index < stacked.length; index += 1) {
      expect(stacked[index - 1]!.y + stacked[index - 1]!.height).toBeLessThanOrEqual(stacked[index]!.y + 0.5)
    }
  }).toPass()
  await months.nth(0).focus()
  await expect(panel).toBeVisible()

  // A newer valuation saved on Edit Asset shows on the card when the user returns to Dashboard (US4/AC4).
  const rules = {
    incomeAccounts: [{ accountId: rent, descriptions: ['Rent'] }],
    expenseAccounts: [{ accountId: bills, descriptions: [] }],
  }
  // A save ends its edit, so the new valuation is saved under a new one.
  const relet = await api.post(`/api/assets/${asset.id}/edits`, { headers: await csrfHeaders(api) })
  expect(relet.status()).toBe(201)
  const revalued = await api.put(`/api/assets/${asset.id}`, {
    headers: await csrfHeaders(api),
    data: {
      name: 'Rental Unit',
      valuations: [...asset.valuations, { value: 1500000, valuationDate: monthStart(0) }],
      editId: (await relet.json() as { editId: string }).editId,
      ...rules,
    },
  })
  expect(revalued.status()).toBe(200)
  await page.setViewportSize({ width: 1280, height: 800 })
  await gotoAccounts(page)
  await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Dashboard' }).click()
  await page.getByRole('navigation', { name: 'Dashboard' }).getByRole('button', { name: 'Properties' }).click()
  await expect(card.getByTestId('asset-better-off')).toContainText('+$437,829')
  await expect(card.getByRole('img', { name: 'Debt 62%, Your Equity 38%' })).toBeVisible()
})

// 058 quickstart.md "Browser" scenario 3, Dashboard half: an asset missing a side has no card (US3/AC1, AC5).
test('an asset gets a card only once it has both an income and an expense account', async ({ page }) => {
  const api = page.context().request
  const credentials = { email: `dashboard-sides-${randomUUID()}@example.test`, password: testPassword }
  expect((await api.post('/api/security/register', { headers: await csrfHeaders(api), data: credentials })).status()).toBe(201)
  expect((await api.post('/api/security/login', { headers: await csrfHeaders(api), data: credentials })).status()).toBe(204)

  async function createAccount(description: string) {
    const response = await api.post('/api/accounts', {
      headers: await csrfHeaders(api), data: { description },
    })
    expect(response.status()).toBe(201)
    return (await response.json() as { id: string }).id
  }
  const rent = await createAccount('Rent In')
  const loan = await createAccount('Loan')

  const created = await api.post('/api/assets', {
    headers: await csrfHeaders(api),
    data: { name: 'Half Set Unit', valuations: [{ value: 1000, valuationDate: monthStart(1) }] },
  })
  expect(created.status()).toBe(201)
  const asset = await created.json() as { id: string; valuations: Array<{ id: string; value: number; valuationDate: string }> }

  async function saveRules(
    incomeAccounts: Array<{ accountId: string; descriptions: string[] }>,
    expenseAccounts: Array<{ accountId: string; descriptions: string[] }>,
  ) {
    const lease = await api.post(`/api/assets/${asset.id}/edits`, { headers: await csrfHeaders(api) })
    expect(lease.status()).toBe(201)
    const { editId } = await lease.json() as { editId: string }
    const saved = await api.put(`/api/assets/${asset.id}`, {
      headers: await csrfHeaders(api),
      data: { name: 'Half Set Unit', valuations: asset.valuations, editId, incomeAccounts, expenseAccounts },
    })
    expect(saved.status()).toBe(200)
  }

  const heading = page.getByRole('heading', { name: 'Half Set Unit', exact: true })
  async function openDashboard() {
    await gotoAccounts(page)
    await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Dashboard' }).click()
    await page.getByRole('navigation', { name: 'Dashboard' }).getByRole('button', { name: 'Properties' }).click()
    // The properties show once their read has arrived: a card, or the empty message.
    await expect(heading.or(page.getByText('There are no properties to show yet.'))).toBeVisible()
  }

  // Income only, then expense only: no card.
  await saveRules([{ accountId: rent, descriptions: ['Rent'] }], [])
  await openDashboard()
  await expect(heading).toHaveCount(0)

  await saveRules([], [{ accountId: loan, descriptions: [] }])
  await openDashboard()
  await expect(heading).toHaveCount(0)

  // Both sides: the card appears, with the empty state as nothing matches yet.
  await saveRules([{ accountId: rent, descriptions: ['Rent'] }], [{ accountId: loan, descriptions: [] }])
  await openDashboard()
  await expect(heading).toBeVisible()
  await expect(page.getByText("No transactions match this asset's income or expense accounts yet.")).toBeVisible()

  // Losing a side again removes it.
  await saveRules([{ accountId: rent, descriptions: ['Rent'] }], [])
  await openDashboard()
  await expect(heading).toHaveCount(0)
})

test('opens on the Balance Sheet tab of the Dashboard tab strip (070)', async ({ page }) => {
  const api = page.context().request
  const credentials = { email: `dashboard-tabs-${randomUUID()}@example.test`, password: testPassword }
  expect((await api.post('/api/security/register', { headers: await csrfHeaders(api), data: credentials })).status()).toBe(201)
  expect((await api.post('/api/security/login', { headers: await csrfHeaders(api), data: credentials })).status()).toBe(204)

  await page.goto('/')

  const tabs = page.getByRole('navigation', { name: 'Dashboard' })
  await expect(tabs.getByRole('button')).toHaveText(['Balance Sheet', 'Cash at Bank', 'Properties', 'Mortgages'])
  await expect(tabs.getByRole('button', { name: 'Balance Sheet' })).toHaveAttribute('aria-current', 'true')
  await expect(page.getByRole('region', { name: 'Balance Sheet' })).toBeVisible()
  await expect(tabs.getByRole('button', { name: 'Properties' })).toBeVisible()
})
