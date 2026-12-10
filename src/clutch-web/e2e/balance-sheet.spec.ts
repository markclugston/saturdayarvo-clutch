import AxeBuilder from '@axe-core/playwright'
import { expect, test, type Page } from '@playwright/test'

// 064 Balance Sheet against a mocked API.

type Line = { kind: string, id: string | null, name: string, amount: string }

type Sheet = {
  assets: Line[]
  liabilities: Line[]
  trend: (string | null)[]
  prior: boolean
}

/** A stable asset or account id for a fixture line. */
const lineId = (number: number) => `00000000-0000-4000-8000-${String(number).padStart(12, '0')}`

const MONTHS = ['2025-11', '2025-12', ...Array.from({ length: 11 }, (_, index) => `2026-${String(index + 1).padStart(2, '0')}`)]

const fullTrend = MONTHS.map((_, index) => `${1_700_000 + index * 65_000}.00`)

const sample: Sheet = {
  assets: [
    { kind: 'asset', id: lineId(11), name: 'Property', amount: '2574842.80' },
    { kind: 'asset', id: lineId(12), name: 'Shares', amount: '654280.56' },
    { kind: 'asset', id: lineId(13), name: 'Superannuation', amount: '654280.55' },
    { kind: 'savings', id: null, name: 'Savings', amount: '126877.84' },
    { kind: 'asset', id: lineId(14), name: 'Wine', amount: '110.00' },
  ],
  liabilities: [
    { kind: 'account', id: lineId(15), name: 'Home Loan Offset', amount: '872416.32' },
    { kind: 'account', id: lineId(16), name: 'Credit Card', amount: '385082.87' },
  ],
  trend: fullTrend,
  prior: true,
}

const total = (lines: Line[]) => lines.reduce((sum, line) => sum + Math.round(Number(line.amount) * 100), 0) / 100

function currencySheet(currencyCode: string, sheet: Sheet, decimals: number) {
  const assets = total(sheet.assets)
  const liabilities = total(sheet.liabilities)
  const totals = (month: string, a: number, l: number) => ({
    month, totalAssets: a.toFixed(decimals), totalLiabilities: l.toFixed(decimals), netPosition: (a - l).toFixed(decimals),
  })
  return {
    currencyCode,
    latest: totals('2026-11', assets, liabilities),
    prior: sheet.prior ? totals('2026-10', assets + 5262.67, liabilities + 1000) : null,
    assets: sheet.assets,
    liabilities: sheet.liabilities,
    // The newest month carries the boxes' totals (066); earlier months owe a tenth of their Net Position, at least 1.
    trend: MONTHS.map((month, index) => {
      const net = sheet.trend[index] ?? null
      if (net === null) return { month, totalAssets: null, totalLiabilities: null, netPosition: null }
      if (index === MONTHS.length - 1) {
        const { totalAssets, totalLiabilities, netPosition } = totals(month, assets, liabilities)
        return { month, totalAssets, totalLiabilities, netPosition }
      }
      const owed = Math.max(1, Math.round(Number(net) / 10))
      return {
        month,
        totalAssets: (Number(net) + owed).toFixed(decimals),
        totalLiabilities: owed.toFixed(decimals),
        netPosition: Number(net).toFixed(decimals),
      }
    }),
  }
}

/** The Balance Sheet response: an AUD sheet, and a JPY sheet when `yen` is given (065: every currency's lines open). */
function response(sheet: Sheet, yen?: Sheet) {
  return {
    month: '2026-11',
    sheets: [currencySheet('AUD', sheet, 2), ...(yen ? [currencySheet('JPY', yen, 0)] : [])],
  }
}

const yenSheet: Sheet = {
  assets: [
    { kind: 'asset', id: lineId(21), name: 'Gold', amount: '5000000' },
    { kind: 'savings', id: null, name: 'Savings', amount: '120000' },
  ],
  liabilities: [{ kind: 'account', id: lineId(22), name: 'Yen Card', amount: '80000' }],
  trend: MONTHS.map(() => '5040000'),
  prior: false,
}

async function mockApi(page: Page, sheet: Sheet = sample, yen?: Sheet) {
  const names = new Map([...sheet.assets, ...(yen?.assets ?? [])].map((line) => [line.id, line.name]))
  await page.route((url) => url.pathname.startsWith('/api/'), async (route) => {
    const path = new URL(route.request().url()).pathname
    if (path === '/api/security/session') await route.fulfill({ json: { id: 'browser-user', roles: [] } })
    else if (path === '/api/preferences/navigation') await route.fulfill({ json: { state: 'Unpinned' } })
    else if (path === '/api/preferences/theme') await route.fulfill({ json: { mode: 'Light' } })
    else if (path === '/api/security/csrf-token') await route.fulfill({ json: { requestToken: 'test-token' } })
    else if (path === '/api/accounts') await route.fulfill({ json: [] })
    else if (path === '/api/currencies') {
      const format = { id: 'dot', decimalSeparator: '.', groupSeparator: ',', reference: 'CLDR', version: '44.0' }
      await route.fulfill({ json: [
        { code: 'AUD', name: 'Australian Dollar', minorUnits: 2, amountFormats: [format] },
        { code: 'JPY', name: 'Japanese Yen', minorUnits: 0, amountFormats: [format] },
      ] })
    }
    else if (path === '/api/dashboard/cash-at-bank-delta') {
      await route.fulfill({ json: { charts: [] } })
    } else if (path === '/api/dashboard/properties') {
      await route.fulfill({ json: { assets: [] } })
    } else if (path === '/api/balance-sheet') await route.fulfill({ json: response(sheet, yen) })
    else if (path.startsWith('/api/assets/') && path.endsWith('/edits') && route.request().method() === 'POST') {
      const assetId = path.split('/')[3]!
      const now = Date.now()
      await route.fulfill({ status: 201, json: {
        editId: lineId(900),
        serverTimeUtc: new Date(now).toISOString(),
        expiresAtUtc: new Date(now + 300_000).toISOString(),
        asset: {
          id: assetId, name: names.get(assetId) ?? 'Property', description: null, currencyCode: 'AUD',
          valuations: [{ id: lineId(901), value: 100, valuationDate: '2026-01-01' }],
          incomeAccounts: [], expenseAccounts: [],
        },
      } })
    } else if (path.startsWith('/api/assets/')) await route.fulfill({ status: 204 })
    else await route.fulfill({ status: 404, json: { title: `Unexpected request: ${path}` } })
  })
}

async function openBalanceSheet(page: Page) {
  await page.goto('/')
  await page.getByRole('navigation', { name: 'Dashboard' }).getByRole('button', { name: 'Balance Sheet' }).click()
  await expect(page.getByRole('region', { name: 'Balance Sheet' })).toBeVisible()
  await page.mouse.move(600, 400)
}

test('shows Balance Sheet as a Dashboard tab, with Dashboard current in the navigation', async ({ page }) => {
  await mockApi(page)
  await page.goto('/')
  const dashboard = page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Dashboard' })
  const balanceSheet = page.getByRole('navigation', { name: 'Dashboard' }).getByRole('button', { name: 'Balance Sheet' })
  await expect(dashboard).toHaveAttribute('aria-current', 'page')
  await expect(page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Balance Sheet' })).toHaveCount(0)

  await balanceSheet.click()

  await expect(page.getByRole('region', { name: 'Balance Sheet' })).toBeVisible()
  await expect(page.getByRole('navigation', { name: 'Dashboard' })).toBeVisible()
  await expect(balanceSheet).toHaveAttribute('aria-current', 'true')
  await expect(dashboard).toHaveAttribute('aria-current', 'page')
})

// 065: the lines with an asset or account open it.
const assetsNav = (page: Page) => page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Assets' })
const balanceSheetNav = (page: Page) => page.getByRole('navigation', { name: 'Dashboard' }).getByRole('button', { name: 'Balance Sheet' })
const dashboardNav = (page: Page) => page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Dashboard' })
const accountsNav = (page: Page) => page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Accounts' })

test('opens an asset from its row at /assets/{id} with Assets current, and Back returns to the Balance Sheet', async ({ page }) => {
  await mockApi(page)
  await openBalanceSheet(page)

  await page.getByTestId('balance-assets').getByRole('row', { name: /Property/ }).getByText('$2,574,842.80').click()

  await expect(page).toHaveURL(`/assets/${lineId(11)}`)
  await expect(page.getByLabel('Name')).toHaveValue('Property')
  await expect(assetsNav(page)).toHaveAttribute('aria-current', 'page')
  await expect(dashboardNav(page)).not.toHaveAttribute('aria-current', 'page')

  await page.goBack()

  await expect(page.getByRole('region', { name: 'Balance Sheet' })).toBeVisible()
  await expect(balanceSheetNav(page)).toHaveAttribute('aria-current', 'true')
  await expect(dashboardNav(page)).toHaveAttribute('aria-current', 'page')
  await expect(assetsNav(page)).not.toHaveAttribute('aria-current', 'page')
})

test('opens an account from its liability row with Accounts current', async ({ page }) => {
  await mockApi(page)
  await openBalanceSheet(page)

  await page.getByTestId('balance-liabilities').getByRole('button', { name: 'Home Loan Offset' }).click()

  await expect(accountsNav(page)).toHaveAttribute('aria-current', 'page')
  await expect(dashboardNav(page)).not.toHaveAttribute('aria-current', 'page')
  await expect(page.getByRole('region', { name: 'Balance Sheet' })).toHaveCount(0)
  await expect(page).toHaveURL(/\/$/)
})

test('opens the asset and account lines of a second currency', async ({ page }) => {
  await mockApi(page, sample, yenSheet)
  await openBalanceSheet(page)
  // The JPY sheet follows the AUD one, so its cards are the second of each.
  const yenAssets = page.getByTestId('balance-assets').nth(1)
  const yenLiabilities = page.getByTestId('balance-liabilities').nth(1)
  await expect(page.getByRole('heading', { level: 2, name: 'JPY' })).toBeVisible()
  await expect(yenAssets.getByRole('row', { name: /Savings/ }).getByRole('button')).toHaveCount(0)

  await yenAssets.getByRole('button', { name: 'Gold' }).click()

  await expect(page).toHaveURL(`/assets/${lineId(21)}`)
  await expect(page.getByLabel('Name')).toHaveValue('Gold')
  await expect(assetsNav(page)).toHaveAttribute('aria-current', 'page')

  await page.goBack()
  await expect(page.getByRole('heading', { level: 2, name: 'JPY' })).toBeVisible()

  await yenLiabilities.getByRole('button', { name: 'Yen Card' }).click()

  await expect(accountsNav(page)).toHaveAttribute('aria-current', 'page')
  await expect(page.getByRole('region', { name: 'Balance Sheet' })).toHaveCount(0)
})

test('opens once from Enter on a row button', async ({ page }) => {
  await mockApi(page)
  let opened = 0
  page.on('request', (request) => {
    if (request.method() === 'POST' && request.url().endsWith('/edits')) opened += 1
  })
  await openBalanceSheet(page)

  await page.getByTestId('balance-assets').getByRole('button', { name: 'Superannuation' }).focus()
  await page.keyboard.press('Enter')

  await expect(page).toHaveURL(`/assets/${lineId(13)}`)
  await expect(page.getByLabel('Name')).toBeVisible()
  expect(opened).toBe(1)
})

test('gives Savings and Other no button, pointer or action', async ({ page }) => {
  await mockApi(page, { ...sample, assets: [...many(6, 'asset', 'Holding', 1000), sample.assets[3]!] })
  await openBalanceSheet(page)

  const assets = page.getByTestId('balance-assets')
  await expect(assets.getByRole('button')).toHaveCount(5)
  const other = assets.getByRole('row', { name: /Other/ })
  await expect(other).toBeVisible()
  await expect(other.getByRole('button')).toHaveCount(0)
  await expect(other).toHaveCSS('cursor', 'auto')
  await other.click()
  await expect(page.getByRole('region', { name: 'Balance Sheet' })).toBeVisible()
  await expect(page).toHaveURL(/\/$/)
  await expect(assets.getByRole('button', { name: 'Holding 1' }).locator('xpath=ancestor::tr')).toHaveCSS('cursor', 'pointer')
})

test('shows the shown lines of the Savings row without a button', async ({ page }) => {
  await mockApi(page)
  await openBalanceSheet(page)

  const savings = page.getByTestId('balance-assets').getByRole('row', { name: /Savings/ })
  await expect(savings.getByRole('button')).toHaveCount(0)
  await expect(savings).toHaveCSS('cursor', 'auto')
})

test('shows the As of date in each box, and boxes equal to the Totals of the cards', async ({ page }) => {
  await mockApi(page)
  await openBalanceSheet(page)

  for (const box of ['net-total-assets', 'net-total-liabilities', 'net-position']) {
    await expect(page.getByTestId(box).getByText('As of 30 Nov 2026')).toBeVisible()
  }
  await expect(page.getByText('As of 30 Nov 2026')).toHaveCount(3)
  for (const [box, card] of [['net-total-assets', 'balance-assets'], ['net-total-liabilities', 'balance-liabilities']] as const) {
    const boxText = (await page.getByTestId(box).locator('dd').first().textContent())!
    await expect(page.getByTestId(card).locator('p span.font-semibold')).toHaveText(boxText)
  }
  await expect(page.getByTestId('net-total-assets').getByTestId('month-change')).toContainText('vs Oct 2026')
})

test('shows lines largest first with shares, including "<1%" for a small one', async ({ page }) => {
  await mockApi(page)
  await openBalanceSheet(page)

  const assets = page.getByTestId('balance-assets')
  await expect(assets.getByRole('row')).toHaveCount(6)
  const names = await assets.locator('tbody tr td:nth-child(2)').allTextContents()
  expect(names).toEqual(['Property', 'Shares', 'Superannuation', 'Savings', 'Wine'])
  await expect(assets.getByRole('row', { name: /Wine/ })).toContainText('<1%')
  await expect(assets.getByRole('img', { name: 'Wine <1% of Total Assets' })).toBeVisible()
  await expect(page.getByTestId('balance-liabilities').getByRole('row', { name: /Home Loan Offset/ }))
    .toContainText('$872,416.32')
})

test('shows empty cards and no ring when there is no data', async ({ page }) => {
  await mockApi(page, { assets: [], liabilities: [], trend: [], prior: false })
  await openBalanceSheet(page)

  await expect(page.getByText('Add an account or an asset to see it here.')).toBeVisible()
  await expect(page.getByText('There are no liabilities at this month end.')).toBeVisible()
  await expect(page.getByText('There are no assets with value to show.')).toBeVisible()
  await expect(page.getByTestId('balance-assets')).toContainText('$0.00')
  await expect(page.getByTestId('net-position-trend').locator('[data-part="point"]')).toHaveCount(0)
})

test('plots a trend point per month with data and breaks the line before the first', async ({ page }) => {
  await mockApi(page, { ...sample, trend: fullTrend.map((value, index) => (index < 3 ? null : value)) })
  await openBalanceSheet(page)

  const trend = page.getByTestId('net-position-trend')
  await expect(trend.locator('[data-part="point"]')).toHaveCount(10)
  await expect(trend.locator('[data-part="line"]')).toHaveCount(9)
  await expect(trend.locator('[data-part="month-label"]')).toHaveCount(13)
  await expect(trend.getByRole('img', { name: /^Net Position from Nov 2025 to Nov 2026, latest/ })).toBeVisible()
})

const panelFigures = async (page: Page) =>
  page.getByRole('tooltip').locator('dd').allTextContents()

const boxFigures = async (page: Page) => Promise.all(
  ['net-total-assets', 'net-total-liabilities', 'net-position'].map(
    async (box) => (await page.getByTestId(box).locator('dd').first().textContent())!,
  ),
)

test('hovering the Nov 2026 point shows a panel equal to the three boxes, and an earlier month its own figures', async ({ page }) => {
  await mockApi(page)
  await openBalanceSheet(page)
  const months = page.getByTestId('net-position-trend').locator('[data-part="month"]')

  await months.first().hover()
  const panel = page.getByRole('tooltip')
  await expect(panel).toContainText('Nov 2026')
  expect(await panelFigures(page)).toEqual(await boxFigures(page))
  await expect(panel.locator('dt')).toHaveText(['Total Assets', 'Total Liabilities', 'Net Position'])

  await months.nth(5).hover()
  await expect(panel).toContainText('Jun 2026')
  expect(await panelFigures(page)).not.toEqual(await boxFigures(page))
})

test('Tab to a month shows its panel, Escape closes it, and leaving the chart closes a hover panel', async ({ page }) => {
  await mockApi(page)
  await openBalanceSheet(page)
  const trend = page.getByTestId('net-position-trend')

  await trend.locator('[data-part="month"]').first().focus()
  await expect(page.getByRole('tooltip')).toContainText('Nov 2026')
  await page.keyboard.press('Escape')
  await expect(page.getByRole('tooltip')).toHaveCount(0)

  await trend.locator('[data-part="month"]').nth(2).hover()
  await expect(page.getByRole('tooltip')).toBeVisible()
  await page.mouse.move(5, 5)
  await expect(page.getByRole('tooltip')).toHaveCount(0)
})

test('a month before the first data has no tab stop and no panel', async ({ page }) => {
  await mockApi(page, { ...sample, trend: fullTrend.map((value, index) => (index < 3 ? null : value)) })
  await openBalanceSheet(page)
  const months = page.getByTestId('net-position-trend').locator('[data-part="month"]')

  await expect(months.locator('xpath=self::*[@tabindex]')).toHaveCount(10)
  await months.last().hover({ force: true })
  await expect(page.getByRole('tooltip')).toHaveCount(0)
})

test('the panel covers its point and stays inside the chart at the edges and when scrolled narrow', async ({ page }) => {
  const trend = page.getByTestId('net-position-trend')
  const inside = async (index: number) => {
    // Scrolled into view first: a scroll closes a hover panel, and hovering can scroll.
    await trend.locator('[data-part="month"]').nth(index).scrollIntoViewIfNeeded()
    await page.waitForTimeout(100)
    await trend.locator('[data-part="month"]').nth(index).hover()
    await expect(page.getByRole('tooltip')).toBeVisible()
    // Measured after the hover, which may scroll the page.
    const frame = (await trend.locator('[data-part="amount-axis"]').evaluate((axis) => {
      const box = axis.parentElement!.getBoundingClientRect()
      return { left: box.left, right: box.right, top: box.top, bottom: box.bottom }
    }))
    const panel = (await page.getByRole('tooltip').boundingBox())!
    expect(panel.x).toBeGreaterThanOrEqual(frame.left - 1)
    expect(panel.x + panel.width).toBeLessThanOrEqual(frame.right + 1)
    expect(panel.y).toBeGreaterThanOrEqual(frame.top - 1)
    expect(panel.y + panel.height).toBeLessThanOrEqual(frame.bottom + 1)
    return panel
  }

  await mockApi(page, { ...sample, trend: ['1000000.00', ...Array.from({ length: 11 }, () => '2000000.00'), '3000000.00'] })
  await openBalanceSheet(page)
  for (const index of [0, 12, 1, 11]) {
    const panel = await inside(index)
    const point = (await trend.locator('[data-part="point"]').nth(index).boundingBox())!
    expect(panel.x).toBeLessThanOrEqual(point.x + point.width / 2)
    expect(panel.x + panel.width).toBeGreaterThanOrEqual(point.x + point.width / 2)
    expect(panel.y).toBeLessThanOrEqual(point.y + point.height / 2)
    expect(panel.y + panel.height).toBeGreaterThanOrEqual(point.y + point.height / 2)
  }

  await page.setViewportSize({ width: 600, height: 900 })
  await trend.getByRole('region', { name: 'Net Position Trend Chart' }).evaluate((region) => { region.scrollLeft = region.scrollWidth })
  await inside(12)
})

const many = (count: number, kind: string, name: string, top: number) =>
  Array.from({ length: count }, (_, index) => ({ kind, id: lineId(index + 100), name: `${name} ${index + 1}`, amount: `${top - index * 100}.00` }))

test('shows the 5 largest lines and an Other that adds up the rest, in both lists', async ({ page }) => {
  await mockApi(page, { ...sample, assets: many(9, 'asset', 'Holding', 1000), liabilities: many(7, 'account', 'Card', 900) })
  await openBalanceSheet(page)

  for (const [id, others, rest] of [['balance-assets', '$1,400.00', 4], ['balance-liabilities', '$700.00', 2]] as const) {
    const list = page.getByTestId(id)
    await expect(list.locator('tbody tr')).toHaveCount(6)
    const last = list.locator('tbody tr').last()
    await expect(last.locator('td:nth-child(2)')).toHaveText('Other')
    await expect(last.locator('td:nth-child(3)')).toHaveText(others)
    expect(rest).toBeGreaterThan(1)
  }
})

test('shows every line, with no Other, up to six', async ({ page }) => {
  await mockApi(page, { ...sample, assets: many(6, 'asset', 'Holding', 1000) })
  await openBalanceSheet(page)

  const names = await page.getByTestId('balance-assets').locator('tbody tr td:nth-child(2)').allTextContents()
  expect(names).toEqual(['Holding 1', 'Holding 2', 'Holding 3', 'Holding 4', 'Holding 5', 'Holding 6'])
})

test('puts the newest month on the left of the trend', async ({ page }) => {
  await mockApi(page)
  await openBalanceSheet(page)

  const labels = await page.getByTestId('net-position-trend').locator('[data-part="month-label"]').allTextContents()
  expect(labels[0]).toBe('Nov 2026')
  expect(labels.at(-1)).toBe('Nov 2025')
})

test('makes Assets and Liabilities the same height, and the trend takes the width the allocation leaves', async ({ page }) => {
  await mockApi(page)
  await openBalanceSheet(page)

  const [assets, liabilities] = [await page.getByTestId('balance-assets').boundingBox(), await page.getByTestId('balance-liabilities').boundingBox()]
  expect(Math.abs(assets!.height - liabilities!.height)).toBeLessThan(1)
  const cards = [await page.getByTestId('net-position-trend').boundingBox(), await page.getByTestId('asset-allocation').boundingBox()]
  const row = await page.getByTestId('net-position-trend').evaluate((trend) => trend.parentElement!.parentElement!.getBoundingClientRect().width)
  // The allocation is only as wide as it needs, and the two fill the row between them.
  expect(cards[1]!.width).toBeLessThan(cards[0]!.width)
  expect(Math.abs(cards[0]!.width + cards[1]!.width + 16 - row)).toBeLessThan(2)
  expect(Math.abs(cards[0]!.y - cards[1]!.y)).toBeLessThan(1)
  expect(Math.abs(cards[0]!.height - cards[1]!.height)).toBeLessThan(1)
})

for (const size of [{ width: 1440, height: 900 }, { width: 1920, height: 1080 }]) {
  test(`fits the page with no vertical scroll at ${size.width} x ${size.height}`, async ({ page }) => {
    await page.setViewportSize(size)
    await mockApi(page, { ...sample, assets: many(9, 'asset', 'Holding', 1000), liabilities: many(7, 'account', 'Card', 900) })
    await openBalanceSheet(page)

    const room = await page.locator('main').evaluate((main) => ({ scroll: main.scrollHeight, client: main.clientHeight }))
    expect(room.scroll).toBeLessThanOrEqual(room.client)
  })
}

test('ends the ring with Other above six assets', async ({ page }) => {
  const many = Array.from({ length: 8 }, (_, index) => ({ kind: 'asset', id: lineId(17), name: `Holding ${index + 1}`, amount: `${1000 - index * 100}.00` }))
  await mockApi(page, { ...sample, assets: many })
  await openBalanceSheet(page)

  const card = page.getByTestId('asset-allocation')
  await expect(card.locator('[data-part="segment"]')).toHaveCount(6)
  await expect(card.getByRole('list', { name: 'Asset Allocation Legend' }).getByRole('listitem')).toHaveCount(6)
  await expect(card.getByRole('listitem').last()).toContainText('Other')
})

for (const mode of ['Light', 'Dark'] as const) {
  test(`has no accessibility violations in the ${mode} theme`, async ({ page }) => {
    await mockApi(page)
    await openBalanceSheet(page)
    await page.getByRole('combobox', { name: 'Theme' }).selectOption(mode)
    await expect(page.locator('html')).toHaveClass(mode === 'Dark' ? /dark/ : /^(?!.*dark)/)
    // With a trend panel open, so its contrast is checked too (066).
    await page.getByTestId('net-position-trend').locator('[data-part="month"]').nth(3).hover()
    await expect(page.getByRole('tooltip')).toBeVisible()

    const accessibility = await new AxeBuilder({ page })
      .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'])
      .analyze()

    expect(accessibility.violations).toEqual([])
  })
}
