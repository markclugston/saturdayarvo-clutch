import { randomUUID } from 'node:crypto'
import AxeBuilder from '@axe-core/playwright'
import type { BrowserContext, Locator, Page } from '@playwright/test'
import { test, expect, enterSignedConfiguration, saveAndReviewButton, gotoAccounts } from './fixtures.js'

const testPassword = 'Clutch-E2e!Password-2026'

async function registerAndSignIn(context: BrowserContext, email: string) {
  const csrfResponse = await context.request.get('/api/security/csrf-token')
  expect(csrfResponse.ok()).toBeTruthy()
  const { requestToken } = await csrfResponse.json() as { requestToken: string }
  const headers = { 'X-CSRF-TOKEN': requestToken }
  const registration = await context.request.post('/api/security/register', {
    headers,
    data: { email, password: testPassword },
  })
  expect(registration.status(), await registration.text()).toBe(201)
  const signIn = await context.request.post('/api/security/login', {
    headers,
    data: { email, password: testPassword },
  })
  expect(signIn.status(), await signIn.text()).toBe(204)
}

type Headers = { 'X-CSRF-TOKEN': string }

async function csrf(context: BrowserContext): Promise<Headers> {
  const response = await context.request.get('/api/security/csrf-token')
  expect(response.ok()).toBeTruthy()
  return { 'X-CSRF-TOKEN': (await response.json() as { requestToken: string }).requestToken }
}

type Details = {
  openingBalance: number
  duration: number
  disbursalDate: string
  paymentFrequency: 'Weekly' | 'Fortnightly' | 'Monthly'
  interestRateChanges: Array<{ newInterestRate: number; effectiveDate: string }>
}

const homeDetails: Details = {
  openingBalance: 1000,
  duration: 12,
  disbursalDate: '2000-01-01',
  paymentFrequency: 'Monthly',
  interestRateChanges: [{ newInterestRate: 4, effectiveDate: '2000-01-01' }],
}

/** Creates an account through the API; returns its id. */
async function createAccount(context: BrowserContext, description: string): Promise<string> {
  const response = await context.request.post('/api/accounts', {
    headers: await csrf(context),
    data: { description, currencyCode: 'AUD' },
  })
  expect(response.status(), await response.text()).toBe(201)
  return (await response.json() as { id: string }).id
}

/** Saves mortgage details on an account through the API (the first save sends version 0). */
async function saveDetails(context: BrowserContext, accountId: string, details: Details, version = 0) {
  const response = await context.request.put(`/api/accounts/${accountId}/mortgage`, {
    headers: await csrf(context),
    data: { ...details, version },
  })
  expect(response.status(), await response.text()).toBe(200)
}

/** An account with complete mortgage details, made through the API. */
async function createMortgageAccount(context: BrowserContext, description: string, details: Details = homeDetails) {
  const accountId = await createAccount(context, description)
  await saveDetails(context, accountId, details)
  return accountId
}

/** The Mortgages tab, with `ready` waited for (a card, or the empty state). */
async function openMortgages(page: Page) {
  // 067: Mortgages is a Dashboard tab, so the Dashboard is opened first.
  await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Dashboard' }).click()
  await page.getByRole('navigation', { name: 'Dashboard' }).getByRole('button', { name: 'Mortgages' }).click()
  await page.mouse.move(700, 500)
  await expect(page.getByRole('region', { name: /Amortization Schedule$/ }).or(page.getByText(emptyMortgages)).first())
    .toBeVisible()
}

const emptyMortgages = /Set up a mortgage on an account/

/** Opens an account's screen from the Accounts list. */
async function openAccount(page: Page, description: string) {
  await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Accounts', exact: true }).click()
  await page.getByRole('button', { name: description }).click()
  await expect(page.getByRole('heading', { name: 'Account Details' })).toBeVisible()
  await expect(mortgageForm(page)).toBeVisible()
}

/** The Mortgage Details group on the account screen. */
const mortgageForm = (page: Page) => page.getByRole('form', { name: 'Mortgage Details' })
const saveMortgage = (page: Page) => mortgageForm(page).getByRole('button', { name: 'Save', exact: true })

async function fillHeader(page: Page, balance: string, periods: string) {
  await page.getByLabel('Opening Balance').fill(balance)
  await page.getByLabel('Duration').fill(periods)
  await page.getByLabel('Disbursal Date').fill('2000-01-01')
  await page.getByLabel('Payment Frequency').selectOption('Monthly')
}

const rateDialog = (page: Page) => page.getByRole('dialog', { name: 'Interest Rates' })

/** Opens "Interest Rates", adds each [rate, date] pair, then closes it. */
async function addRates(page: Page, rates: Array<[string, string]>) {
  await page.getByRole('button', { name: 'Interest Rates' }).click()
  const dialog = rateDialog(page)
  for (const [rate, date] of rates) {
    await dialog.getByLabel('New Interest Rate').fill(rate)
    // The opening rate's date is the Disbursal Date, prefilled and disabled.
    if (await dialog.getByLabel('Effective Date').isEnabled()) {
      await dialog.getByLabel('Effective Date').fill(date)
    }
    await dialog.getByRole('button', { name: 'Add', exact: true }).click()
  }
  await dialog.getByRole('button', { name: 'Close' }).click()
  await expect(dialog).toHaveCount(0)
}

/** The listed changes in the dialog, read from their remove buttons ("5.25% 1 Jan 2000"). */
async function listedRates(page: Page): Promise<string[]> {
  await page.getByRole('button', { name: 'Interest Rates' }).click()
  const labels = await rateDialog(page).getByRole('button', { name: /^Remove / }).evaluateAll(
    (buttons) => buttons.map((button) => button.getAttribute('aria-label') ?? ''),
  )
  await rateDialog(page).getByRole('button', { name: 'Close' }).click()
  await expect(rateDialog(page)).toHaveCount(0)
  return labels.map((label) => label.replace(/^Remove /, '').replace(' from ', ' '))
}

const PREFERENCE_PATH = '/api/preferences/loan-payoff-timeline'

/** The Amortization Schedule card of an account on the Mortgages tab. */
const timeline = (page: Page, account = 'Home') =>
  page.getByRole('region', { name: `${account} Amortization Schedule` })

/** Clicks the switch and waits for that switch's save to be answered. */
async function switchView(
  page: Page,
  name: 'Show Amortization Schedule' | 'Show Burndown Chart',
  account = 'Home',
) {
  const saved = page.waitForResponse((response) =>
    new URL(response.url()).pathname === PREFERENCE_PATH && response.request().method() === 'PUT')
  await timeline(page, account).getByRole('button', { name }).click()
  expect((await saved).status()).toBe(200)
}

/** Asserts the group shows only `view`, and that the other view never appeared since the last load. */
async function expectView(page: Page, view: 'Burndown' | 'Schedule') {
  const chart = timeline(page).getByRole('img', { name: /balance over time/i })
  const schedule = timeline(page).getByRole('table')
  if (view === 'Burndown') {
    await expect(timeline(page).getByRole('button', { name: 'Show Amortization Schedule' })).toBeVisible()
    await expect(chart).toBeVisible()
    await expect(schedule).toHaveCount(0)
    expect(await page.evaluate(() => (window as unknown as { scheduleSeen?: boolean }).scheduleSeen ?? false)).toBe(false)
  } else {
    await expect(timeline(page).getByRole('button', { name: 'Show Burndown Chart' })).toBeVisible()
    await expect(schedule).toBeVisible()
    await expect(chart).toHaveCount(0)
    expect(await page.evaluate(() => (window as unknown as { chartSeen?: boolean }).chartSeen ?? false)).toBe(false)
  }
}

/** Records, per page load, whether the chart or schedule was ever on the page (to catch a swap). */
async function watchForSwap(context: BrowserContext) {
  await context.addInitScript(() => {
    new MutationObserver(() => {
      const state = window as unknown as { chartSeen?: boolean; scheduleSeen?: boolean }
      if (document.querySelector('svg[aria-label^="Line chart of the mortgage balance"]')) state.chartSeen = true
      // The schedule's own table: the Dashboard opens on Balance Sheet, whose lines are tables too (070).
      if (document.querySelector('[data-slot="amortization-card"] table')) state.scheduleSeen = true
    }).observe(document, { childList: true, subtree: true })
  })
}

async function signOut(page: Page) {
  await page.getByRole('button', { name: 'Sign Out' }).click()
  await expect(page.getByRole('heading', { name: 'Sign In' })).toBeVisible()
}

async function signInThroughUi(page: Page, email: string) {
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Password').fill(testPassword)
  await page.getByRole('button', { name: 'Sign In' }).click()
}

test('Amortization Schedule view is saved per user and shown on every load without a swap', async ({ browser }) => {
  const baseURL = process.env.PLAYWRIGHT_BASE_URL ?? 'http://localhost:5173'
  const context = await browser.newContext({ baseURL })
  const otherContext = await browser.newContext({ baseURL })

  try {
    const email = `timeline-${randomUUID()}@example.test`
    const otherEmail = `timeline-other-${randomUUID()}@example.test`
    await registerAndSignIn(otherContext, otherEmail)
    await createMortgageAccount(otherContext, 'Home')
    await registerAndSignIn(context, email)
    // A saved mortgage, so the chart and the schedule table both render and a swap would show.
    await createMortgageAccount(context, 'Home', { ...homeDetails })
    await watchForSwap(context)

    const page = await context.newPage()
    await gotoAccounts(page)
    await openMortgages(page)
    await expectView(page, 'Burndown')

    // US2-1: switch to the schedule, reload → schedule, with no chart first (US2-3).
    await switchView(page, 'Show Amortization Schedule')
    await page.reload()
    await openMortgages(page)
    await expectView(page, 'Schedule')

    // Sign out and in → schedule.
    await signOut(page)
    await signInThroughUi(page, email)
    await openMortgages(page)
    await expectView(page, 'Schedule')

    // SC-004: a second user in the same tab, without a reload, never sees the first user's view.
    await signOut(page)
    await signInThroughUi(page, otherEmail)
    await openMortgages(page)
    await expect(timeline(page).getByRole('button', { name: 'Show Amortization Schedule' })).toBeVisible()
    await expect(timeline(page).getByRole('table')).toHaveCount(0)

    // US2-4: each user sees their own view.
    await signOut(page)
    await signInThroughUi(page, email)
    await openMortgages(page)
    await expect(timeline(page).getByRole('button', { name: 'Show Burndown Chart' })).toBeVisible()

    // US2-2: switch back, reload → chart.
    await switchView(page, 'Show Burndown Chart')
    await page.reload()
    await openMortgages(page)
    await expectView(page, 'Burndown')

    // US2-6, SC-007: three quick switches, then reload without waiting for any answer → the last view.
    await timeline(page).getByRole('button', { name: 'Show Amortization Schedule' }).click()
    await timeline(page).getByRole('button', { name: 'Show Burndown Chart' }).click()
    await timeline(page).getByRole('button', { name: 'Show Amortization Schedule' }).click()
    await page.reload()
    await openMortgages(page)
    await expectView(page, 'Schedule')

    // SC-003: leaving Mortgages and returning shows the view last chosen; a switch then persists.
    await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Accounts' }).click()
    await expect(timeline(page)).toHaveCount(0)
    await openMortgages(page)
    await expectView(page, 'Schedule')
    await switchView(page, 'Show Burndown Chart')
    await page.reload()
    await openMortgages(page)
    await expectView(page, 'Burndown')
  } finally {
    await context.close()
    await otherContext.close()
  }
})

test('mortgage details on an account: add, reload, sign out and in, guard and Mortgages tab', async ({ browser }) => {
  const baseURL = process.env.PLAYWRIGHT_BASE_URL ?? 'http://localhost:5173'
  const context = await browser.newContext({ baseURL })

  try {
    const email = `mortgages-${randomUUID()}@example.test`
    await registerAndSignIn(context, email)
    await createAccount(context, 'Home loan')

    const page = await context.newPage()
    await gotoAccounts(page)
    await openMortgages(page)
    await expect(page.getByText(emptyMortgages)).toBeVisible()
    await expect(page.getByRole('navigation', { name: 'Mortgages' })).toHaveCount(0)
    await expect(page.getByLabel('Opening Balance')).toHaveCount(0)
    // The schedule's row count is checked below; the view is saved, so it stays after reloads.
    await openAccount(page, 'Home loan')

    // The group sits between the description group and the transactions row, with no Name or Mortgage Account.
    const form = mortgageForm(page)
    const descriptionGroup = page.getByRole('form', { name: 'Account and Available Balance' })
    const lists = page.getByTestId('account-lists-row')
    const top = async (locator: Locator) => (await locator.boundingBox())?.y ?? Number.NaN
    expect(await top(descriptionGroup)).toBeLessThan(await top(form))
    expect(await top(form)).toBeLessThan(await top(lists))
    await expect(form.getByLabel('Name', { exact: true })).toHaveCount(0)
    await expect(form.getByLabel('Mortgage Account')).toHaveCount(0)

    // Add details with two rate changes. The first one added is the opening rate, dated on the Disbursal Date.
    await fillHeader(page, '500000.50', '360')
    await addRates(page, [['5.25', '2000-01-01'], ['6', '2005-06-01']])
    await saveMortgage(page).click()
    await expect(page.getByRole('status').filter({ hasText: 'Mortgage saved' })).toBeVisible()

    // Reload: persisted, and the rate changes come back in effective-date order.
    await page.reload()
    await openAccount(page, 'Home loan')
    await expect(page.getByLabel('Opening Balance')).toHaveValue('$500,000.50')
    expect(await listedRates(page)).toEqual(['5.25% 1 Jan 2000', '6.00% 1 Jun 2005'])

    // Sign out and back in: the values are unchanged.
    await signOut(page)
    await signInThroughUi(page, email)
    await openAccount(page, 'Home loan')
    await expect(page.getByLabel('Opening Balance')).toHaveValue('$500,000.50')
    await expect(page.getByLabel('Duration')).toHaveValue('360')

    // The Mortgages tab has one titled card for it; the schedule has Duration rows (022 FR-001, FR-002).
    await openMortgages(page)
    await expect(timeline(page, 'Home loan')).toBeVisible()
    await switchView(page, 'Show Amortization Schedule', 'Home loan')
    await expect(page.getByRole('table')).toHaveAttribute('aria-rowcount', '361')
    // 023: Bank Schedule is calculated ($500,000.50 at 5.25% for 360 months, first repayment on 1 Feb 2000).
    await expect(page.getByRole('row').nth(1).getByRole('cell')).toHaveText(['1', '1 Feb 2000', '$499,426.98', '', ''])

    // Interest Rates: add one change and remove another, Save, reload, reopen.
    await openAccount(page, 'Home loan')
    await page.getByRole('button', { name: 'Interest Rates' }).click()
    await rateDialog(page).getByLabel('New Interest Rate').fill('6.5')
    // The range ends on the final repayment: 1 Jan 2000 plus 360 months (022 FR-007).
    await rateDialog(page).getByLabel('Effective Date').fill('2030-01-02')
    await rateDialog(page).getByRole('button', { name: 'Add', exact: true }).click()
    await expect(rateDialog(page).getByText('Choose a date from 1 Jan 2000 to 1 Jan 2030')).toBeVisible()
    await rateDialog(page).getByLabel('Effective Date').fill('2010-01-01')
    await rateDialog(page).getByRole('button', { name: 'Add', exact: true }).click()
    await rateDialog(page).getByRole('button', { name: 'Remove 6.00% from 1 Jun 2005' }).click()
    await rateDialog(page).getByRole('button', { name: 'Close' }).click()
    await saveMortgage(page).click()
    await expect(page.getByRole('status').filter({ hasText: 'Mortgage saved' }).first()).toBeVisible()
    await page.reload()
    await openAccount(page, 'Home loan')
    expect(await listedRates(page)).toEqual(['5.25% 1 Jan 2000', '6.50% 1 Jan 2010'])

    // Unsaved dialog edits are lost on reload.
    await addRates(page, [['7', '2012-01-01']])
    await page.reload()
    await openAccount(page, 'Home loan')
    expect(await listedRates(page)).toEqual(['5.25% 1 Jan 2000', '6.50% 1 Jan 2010'])

    // Unsaved changes: Stay, then Discard, from Back to Accounts.
    await page.getByLabel('Duration').fill('240')
    await page.getByRole('button', { name: 'Back to Accounts' }).click()
    const discard = page.getByRole('dialog', { name: 'Discard Unsaved Changes?' })
    await expect(discard).toBeVisible()
    await discard.getByRole('button', { name: 'Stay on This Page' }).click()
    await expect(page.getByLabel('Duration')).toHaveValue('240')
    await page.getByRole('button', { name: 'Back to Accounts' }).click()
    await discard.getByRole('button', { name: 'Discard Changes' }).click()
    await expect(page.getByRole('heading', { name: 'Your Accounts' })).toBeVisible()
    await openAccount(page, 'Home loan')
    await expect(page.getByLabel('Duration')).toHaveValue('360')

    // 320 px: nothing scrolls sideways at the page level.
    await openAccount(page, 'Home loan')
    await page.setViewportSize({ width: 320, height: 700 })
    const overflow = await page.evaluate(
      () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    )
    expect(overflow).toBeLessThanOrEqual(0)
  } finally {
    await context.close()
  }
})

test('two accounts show two titled cards, and the schedule pushes them down', async ({ browser }) => {
  const baseURL = process.env.PLAYWRIGHT_BASE_URL ?? 'http://localhost:5173'
  const context = await browser.newContext({ baseURL })

  try {
    await registerAndSignIn(context, `two-cards-${randomUUID()}@example.test`)
    await createMortgageAccount(context, 'Beach House', { ...homeDetails, openingBalance: 300000, duration: 120 })
    await createMortgageAccount(context, 'Home', { ...homeDetails, openingBalance: 500000, duration: 360 })
    const page = await context.newPage()
    await page.setViewportSize({ width: 1920, height: 1080 })
    await gotoAccounts(page)
    await openMortgages(page)

    // Ordered by account description.
    await expect(page.getByRole('heading', { level: 2 })).toHaveText(
      ['Beach House Amortization Schedule', 'Home Amortization Schedule'])
    for (const account of ['Beach House', 'Home']) {
      await expect(timeline(page, account).getByRole('img', { name: /balance over time/i })).toBeVisible()
    }
    // The Amortization Schedule view shows a table in each card; the second card sits below the first.
    await switchView(page, 'Show Amortization Schedule')
    for (const account of ['Beach House', 'Home']) {
      await expect(timeline(page, account).getByRole('table')).toBeVisible()
    }
    const first = await timeline(page, 'Beach House').boundingBox()
    const second = await timeline(page, 'Home').boundingBox()
    expect(second?.y ?? 0).toBeGreaterThanOrEqual((first?.y ?? 0) + (first?.height ?? 0) - 1)

    for (const mode of ['Light', 'Dark']) {
      await page.getByLabel('Theme').selectOption(mode)
      const accessibility = await new AxeBuilder({ page })
        .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'])
        .analyze()
      expect(accessibility.violations).toEqual([])
    }
  } finally {
    await context.close()
  }
})

async function importBalanceStatement(page: Page) {
  await page.getByRole('button', { name: 'Import Transactions' }).click()
  await expect(page.getByRole('button', { name: 'Choose CSV File' })).toBeEnabled()
  await page.locator('#csv-file').setInputFiles({
    name: 'balances.csv',
    mimeType: 'text/csv',
    buffer: Buffer.from(
      ['Date,Description,Amount,Balance', '2000-01-15,First,10.00,1000.00', '2000-02-15,Second,-100.00,900.00'].join('\n'),
    ),
  })
  await enterSignedConfiguration(page)
  await page.getByLabel('Balance Column (Optional)').selectOption('3')
  await saveAndReviewButton(page).click()
  await page.getByRole('button', { name: 'Confirm Import' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'transactions imported successfully' })).toBeVisible()
  await page.getByRole('button', { name: 'Return to Account' }).click()
}

test('mortgage on an account with imported balances: Actual Balance and Forecast columns', async ({ browser }) => {
  const baseURL = process.env.PLAYWRIGHT_BASE_URL ?? 'http://localhost:5173'
  const context = await browser.newContext({ baseURL })

  try {
    await registerAndSignIn(context, `mortgage-account-${randomUUID()}@example.test`)
    const page = await context.newPage()
    await gotoAccounts(page)

    await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Accounts' }).click()
    await page.getByLabel('Account Description').fill('Offset Journey')
    await page.getByLabel('Currency').selectOption('AUD')
    await page.getByRole('button', { name: 'Add Account' }).click()
    await expect(page.getByRole('heading', { name: 'Account Details' })).toBeVisible()
    await importBalanceStatement(page)

    // The details are entered on the same account whose balances are imported: no account to choose.
    await fillHeader(page, '500000', '12')
    await addRates(page, [['5.25', '2000-01-01']])
    await saveMortgage(page).click()
    await expect(page.getByText('Mortgage saved')).toBeVisible()
    await openMortgages(page)

    // 024: the Burndown plots the Actual Balance over the Bank Schedule and names both in the legend.
    const account = 'Offset Journey'
    const chart = timeline(page, account).getByRole('img', { name: /balance over time/i })
    await expect(chart).toContainText('Actual Balance')
    await expect(chart.locator('path[data-series="schedule"][data-part="line"]')).toHaveCount(1)
    await expect(chart.locator('path[data-series="actual"][data-part="line"], circle[data-series="actual"][data-part="dot"]')).toHaveCount(1)

    await timeline(page, account).getByRole('button', { name: 'Show Amortization Schedule' }).click()
    const headers = timeline(page, account).getByRole('columnheader')
    await expect(headers).toHaveText(['Period', 'Date', 'Bank Schedule', 'Actual Balance', 'Forecast Balance'])
    await expect(timeline(page, account).getByRole('cell', { name: '$900.00' }).first()).toBeVisible()
    // 042: from the row after the last Actual Balance, each row adds 5.25% interest and takes off the 100.00 payment.
    const forecast = (period: number) => timeline(page, account).getByRole('row').nth(period).getByRole('cell').nth(4)
    await expect(forecast(1)).toHaveText('')
    await expect(forecast(2)).toHaveText('')
    await expect(forecast(3)).toHaveText('$803.94')
    await expect(forecast(11)).toHaveText('$20.17')
    await expect(forecast(12)).toHaveText('$0.00')

    for (const mode of ['Light', 'Dark']) {
      await page.getByLabel('Theme').selectOption(mode)
      const accessibility = await new AxeBuilder({ page })
        .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'])
        .analyze()
      expect(accessibility.violations).toEqual([])
      // WEB-001 evidence: set CLUTCH_SHOT_DIR to keep a screenshot per theme.
      if (process.env.CLUTCH_SHOT_DIR) {
        await page.screenshot({ path: `${process.env.CLUTCH_SHOT_DIR}/mortgage-account-${mode.toLowerCase()}.png`, fullPage: true })
      }
    }
  } finally {
    await context.close()
  }
})

// 043 SC-003, SC-004: the imported balances are $1,000.00 and $900.00 with a $100.00 payment, so at 5.25% the
// forecast is $0.00 at row 12, 1 Jan 2001. Against a 24 month $500,000.00 Bank Schedule ending 1 Jan 2002 that is
// 12 months early, with $27,801.25 less $2,212.13 interest saved.
test('burndown boxes, chart callouts and payoff timeline, ahead of and behind schedule', async ({ browser }) => {
  const baseURL = process.env.PLAYWRIGHT_BASE_URL ?? 'http://localhost:5173'
  const context = await browser.newContext({ baseURL })

  try {
    await registerAndSignIn(context, `payoff-${randomUUID()}@example.test`)
    const page = await context.newPage()
    await gotoAccounts(page)

    await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Accounts' }).click()
    await page.getByLabel('Account Description').fill('Offset Payoff')
    await page.getByLabel('Currency').selectOption('AUD')
    await page.getByRole('button', { name: 'Add Account' }).click()
    await expect(page.getByRole('heading', { name: 'Account Details' })).toBeVisible()
    await importBalanceStatement(page)

    await fillHeader(page, '500000', '24')
    await addRates(page, [['5.25', '2000-01-01']])
    await saveMortgage(page).click()
    await expect(page.getByText('Mortgage saved')).toBeVisible()
    await openMortgages(page)

    const account = 'Offset Payoff'
    const card = timeline(page, account)
    await expect(card.getByText('Your Mortgage Balance Over Time')).toBeVisible()
    const boxes = card.locator('[data-slot="payoff-box"] dd')
    await expect(boxes).toHaveText(
      ['Jan 2001', '1 year earlier', '$25,589', 'vs. Bank Schedule', '5.25% p.a.', '$100.00 Repayment'])
    const chart = card.getByRole('img', { name: /balance over time/i })
    const callout = (series: string) => chart.locator(`[data-part="callout"][data-series="${series}"] tspan`)
    await expect(callout('start')).toHaveText(['1 Jan 2000', '$500,000'])
    await expect(callout('today')).toHaveText(['Today', '$900', '(5.25% p.a.)'])
    await expect(callout('forecast-payoff')).toHaveText(['Forecast Payoff', 'Jan 2001'])
    await expect(callout('bank-payoff')).toHaveText(['Bank Payoff', 'Jan 2002'])
    await expect(chart.locator('[data-part="interest-saved"] text')).toHaveText(['$25,589', 'Interest Saved'])
    await expect(chart).toHaveAccessibleName(/Estimated interest saved: \$25,589\. Time saved: 1 year \(12 months\)\./)
    const figure = card.getByRole('figure', { name: 'Payoff Timeline' })
    await expect(figure.getByRole('definition')).toHaveText(['Jan 2002', 'Jan 2001', '1 year earlier'])

    // Six months cannot pay it off: behind schedule, once the shorter Duration is saved.
    await openAccount(page, account)
    await page.getByLabel('Duration').fill('6')
    await saveMortgage(page).click()
    await expect(page.getByText('Mortgage saved')).toBeVisible()
    await openMortgages(page)
    await expect(boxes).toHaveText(
      ['-', '-', '-', 'vs. Bank Schedule', '5.25% p.a.', '$100.00 Repayment'])
    await expect(callout('today')).toHaveText(['Today', '$900', '(5.25% p.a.)'])
    await expect(callout('bank-payoff')).toHaveText(['Bank Payoff', 'Jul 2000'])
    await expect(callout('forecast-payoff')).toHaveCount(0)
    await expect(chart.locator('[data-part="interest-saved"] text').first()).toHaveText('-')
    await expect(figure.getByRole('definition')).toHaveText(['Jul 2000', '-', '-'])
    await expect(figure).not.toContainText('earlier')

    for (const mode of ['Light', 'Dark']) {
      await page.getByLabel('Theme').selectOption(mode)
      const accessibility = await new AxeBuilder({ page })
        .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'])
        .analyze()
      expect(accessibility.violations).toEqual([])
    }
  } finally {
    await context.close()
  }
})

test('calculated bank schedule: values and burndown line from the saved details', async ({ browser }) => {
  const baseURL = process.env.PLAYWRIGHT_BASE_URL ?? 'http://localhost:5173'
  const context = await browser.newContext({ baseURL })

  try {
    await registerAndSignIn(context, `calculated-${randomUUID()}@example.test`)
    await createMortgageAccount(context, 'Calculated Home', {
      openingBalance: 500000,
      duration: 360,
      disbursalDate: '2023-11-29',
      paymentFrequency: 'Monthly',
      interestRateChanges: [{ newInterestRate: 6, effectiveDate: '2023-11-29' }],
    })

    const page = await context.newPage()
    await gotoAccounts(page)
    await openMortgages(page)
    const card = timeline(page, 'Calculated Home')

    // Burndown: a plotted line with a value-describing text alternative.
    const chart = card.getByRole('img', { name: /balance over time/i })
    // 041: 29 Nov 2053 is a Saturday, so the final repayment is on Monday 1 Dec 2053.
    await expect(chart).toHaveAccessibleName(/falling from \$500,000\.00 on 29 Nov 2023 to \$0\.00 on 1 Dec 2053/)
    await expect(chart.locator('path[data-part="line"]')).toHaveCount(1)

    // Schedule: calculated balances, never saved.
    await switchView(page, 'Show Amortization Schedule', 'Calculated Home')
    await expect(card.getByRole('cell', { name: '$499,502.25' })).toBeVisible()
    await expect(card.getByRole('cell', { name: '$499,002.01' })).toBeVisible()

    const accessibility = await new AxeBuilder({ page })
      .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'])
      .analyze()
    expect(accessibility.violations).toEqual([])
  } finally {
    await context.close()
  }
})

/** Creates a calculated mortgage for a new user and opens its Burndown. */
async function openCalculatedBurndown(browser: import('@playwright/test').Browser, name: string, details: Details) {
  const baseURL = test.info().project.use.baseURL
  const context = await browser.newContext({ baseURL })
  await registerAndSignIn(context, `burndown-${randomUUID()}@example.test`)
  await createMortgageAccount(context, name, details)
  const page = await context.newPage()
  await gotoAccounts(page)
  await openMortgages(page)
  const chart = timeline(page, name).getByRole('img', { name: /balance over time/i })
  await expect(chart.locator('path[data-part="line"]')).toHaveCount(1)
  await chart.scrollIntoViewIfNeeded()
  return { context, page, chart, card: timeline(page, name) }
}

// 026: hover and keyboard both show the values the schedule table shows (FR-007, FR-009, SC-001, SC-004).
test('burndown hover label: pointer and keyboard show the schedule values, Escape hides', async ({ browser }) => {
  const { context, page, chart, card } = await openCalculatedBurndown(browser, 'Hover Home', {
    openingBalance: 500000,
    duration: 360,
    disbursalDate: '2023-11-29',
    paymentFrequency: 'Monthly',
    interestRateChanges: [{ newInterestRate: 6, effectiveDate: '2023-11-29' }],
  })
  try {
    const label = card.locator('[data-slot="burndown-label"]')
    const area = chart.locator('rect[data-part="pointer-area"]')
    const box = await area.boundingBox()
    if (!box) throw new Error('No plot area')

    // Pointer at the left edge: the Disbursal Date and the Opening Balance.
    await page.mouse.move(box.x + 0.25, box.y + box.height / 2)
    await expect(label).toContainText('29 Nov 2023')
    await expect(label).toContainText('$500,000.00')
    await expect(chart.locator('rect[data-part="band"]')).toHaveCount(1)
    await expect(chart.locator('circle[data-part="ring"]')).toHaveCount(1)
    // Pointer at the right edge: the final repayment.
    await page.mouse.move(box.x + box.width - 0.25, box.y + box.height / 2)
    await expect(label).toContainText('1 Dec 2053')
    await expect(label).toContainText('$0.00')
    // Leaving the plot hides a pointer-moved label.
    await page.mouse.move(box.x + box.width / 2, box.y - 40)
    await expect(label).toHaveCount(0)

    // Keyboard: focus shows nothing; Right shows the first date, then each row's closing balance.
    const values = card.getByRole('group', { name: 'Burndown Values' })
    await values.focus()
    await expect(label).toHaveCount(0)
    await page.keyboard.press('ArrowRight')
    await expect(label).toContainText('29 Nov 2023')
    await page.keyboard.press('ArrowRight')
    await expect(label).toContainText('29 Dec 2023')
    await expect(label).toContainText('$499,502.25')
    await expect(card.getByRole('status').filter({ hasText: '29 Dec 2023. Bank Schedule $499,502.25.' })).toHaveCount(1)
    await page.keyboard.press('ArrowRight')
    await expect(label).toContainText('$499,002.01')
    await page.keyboard.press('PageDown')
    await expect(label).toContainText('29 Jan 2025')
    await page.keyboard.press('End')
    await expect(label).toContainText('1 Dec 2053')
    await page.keyboard.press('Escape')
    await expect(label).toHaveCount(0)
    await expect(values).toBeFocused()

    // The same values in the schedule table.
    await switchView(page, 'Show Amortization Schedule', 'Hover Home')
    await expect(card.getByRole('cell', { name: '$499,502.25' })).toBeVisible()
    await expect(card.getByRole('cell', { name: '$499,002.01' })).toBeVisible()
  } finally {
    await context.close()
  }
})

// 026 SC-003: at 1,560 periods the label follows the pointer within 100 ms, measured in the browser.
test('burndown hover label follows the pointer within 100 ms at 1,560 periods', async ({ browser }) => {
  const { context, page, chart, card } = await openCalculatedBurndown(browser, 'Weekly Home', {
    openingBalance: 500000,
    duration: 1560,
    disbursalDate: '2023-11-29',
    paymentFrequency: 'Weekly',
    interestRateChanges: [{ newInterestRate: 6, effectiveDate: '2023-11-29' }],
  })
  try {
    const area = chart.locator('rect[data-part="pointer-area"]')
    const box = await area.boundingBox()
    if (!box) throw new Error('No plot area')
    // Warm up, then time pointer moves to new dates until the label shows each new date.
    await page.mouse.move(box.x + 5, box.y + box.height / 2)
    await expect(card.locator('[data-slot="burndown-label"]')).toBeVisible()
    const timings = await area.evaluate(async (element) => {
      const rect = element.getBoundingClientRect()
      const label = () => document.querySelector('[data-slot="burndown-label"]')?.textContent ?? ''
      const results: number[] = []
      for (const fraction of [0.2, 0.45, 0.7, 0.95]) {
        const before = label()
        const start = performance.now()
        element.dispatchEvent(new PointerEvent('pointermove', {
          bubbles: true,
          clientX: rect.left + rect.width * fraction,
          clientY: rect.top + rect.height / 2,
        }))
        while (label() === before) {
          await new Promise((resolve) => requestAnimationFrame(resolve))
        }
        results.push(performance.now() - start)
      }
      return results
    })
    for (const timing of timings) {
      expect(timing).toBeLessThan(100)
    }
  } finally {
    await context.close()
  }
})
