/// <reference lib="dom" />
import { expect, test, type Page } from '@playwright/test'

/*
 * 029 Asset Register journeys against a mocked API that keeps its own register. The real-API
 * lease journey is asset-edit-lease.spec.ts.
 */

type Valuation = { id: string; value: number; valuationDate: string }
type Asset = {
  id: string
  name: string
  description: string | null
  currencyCode: string
  valuations: Valuation[]
  incomeAccounts: Array<{ accountId: string; descriptions: string[] }>
  expenseAccounts: Array<{ accountId: string; descriptions: string[] }>
}
type Input = Omit<Asset, 'id' | 'valuations'> & {
  valuations: Array<{ id?: string; value: number; valuationDate: string }>
}

let counter = 0
const uuid = () => `550e8400-e29b-41d4-a716-${String(++counter).padStart(12, '0')}`

const format = { id: 'dot', decimalSeparator: '.', groupSeparator: ',', reference: 'CLDR', version: '44.0' }
const currencies = [
  { code: 'AUD', name: 'Australian Dollar', minorUnits: 2, amountFormats: [format] },
  { code: 'JPY', name: 'Japanese Yen', minorUnits: 0, amountFormats: [format] },
  { code: 'USD', name: 'US Dollar', minorUnits: 2, amountFormats: [format] },
]

const accounts = [
  { id: '550e8400-e29b-41d4-a716-446655449001', description: 'Rental Income', currencyCode: 'AUD' },
  { id: '550e8400-e29b-41d4-a716-446655449002', description: 'home loan', currencyCode: 'USD' },
  { id: '550e8400-e29b-41d4-a716-446655449003', description: 'Strata', currencyCode: 'AUD' },
]

function asset(name: string, currencyCode: string, ...valuations: Array<[number, string]>): Asset {
  return {
    id: uuid(),
    name,
    description: null,
    currencyCode,
    valuations: valuations.map(([value, valuationDate]) => ({ id: uuid(), value, valuationDate })),
    incomeAccounts: [],
    expenseAccounts: [],
  }
}

const newestFirst = (valuations: Valuation[]) =>
  [...valuations].sort((left, right) => right.valuationDate.localeCompare(left.valuationDate))

function listOf(assets: Asset[]) {
  const sums = new Map<string, number>()
  for (const item of assets) {
    const latest = newestFirst(item.valuations)[0]!
    // Whole cents, so the mock never adds fractions.
    sums.set(item.currencyCode, (sums.get(item.currencyCode) ?? 0) + Math.round(latest.value * 100))
  }
  // 050: the server leads with the Savings row; these journeys have no accounts.
  sums.set('AUD', sums.get('AUD') ?? 0)
  const savings = {
    id: null, isSystem: true, name: 'Savings', description: null, currencyCode: 'AUD',
    latestValuation: { value: 0, valuationDate: null },
  }
  return {
    assets: [savings, ...assets.map(({ valuations, ...item }) => {
      const { value, valuationDate } = newestFirst(valuations)[0]!
      return { ...item, isSystem: false, latestValuation: { value, valuationDate } }
    })],
    totals: [...sums].sort(([left], [right]) => left.localeCompare(right)).map(([currencyCode, cents]) => ({
      currencyCode,
      totalValue: (cents / 100).toFixed(currencyCode === 'JPY' ? 0 : 2),
    })),
  }
}

async function mockApi(page: Page, assets: Asset[] = []) {
  const register = { assets, writes: [] as string[], releases: 0 }
  await page.route((url) => url.pathname.startsWith('/api/'), async (route) => {
    const request = route.request()
    const path = new URL(request.url()).pathname
    const method = request.method()
    const [, assetId, tail] = /^\/api\/assets\/([^/]+)(?:\/(.*))?$/.exec(path) ?? []
    const found = register.assets.find((item) => item.id === assetId)
    const detail = (item: Asset) => ({ ...item, valuations: newestFirst(item.valuations) })
    const stored = (input: Input, id: string): Asset => ({
      id,
      name: input.name,
      description: input.description,
      currencyCode: input.currencyCode,
      valuations: input.valuations.map((item) => ({ ...item, id: item.id ?? uuid() })),
      incomeAccounts: input.incomeAccounts ?? [],
      expenseAccounts: input.expenseAccounts ?? [],
    })

    if (path === '/api/security/session') return route.fulfill({ json: { id: 'browser-user', roles: [] } })
    if (path === '/api/security/csrf-token') return route.fulfill({ json: { requestToken: 'test-token' } })
    if (path === '/api/preferences/navigation') return route.fulfill({ json: { state: 'Unpinned' } })
    if (path === '/api/preferences/theme') return route.fulfill({ json: { mode: 'Light' } })
    if (path === '/api/accounts') return route.fulfill({ json: accounts })
    if (path === '/api/currencies') return route.fulfill({ json: currencies })
    if (method !== 'GET') register.writes.push(`${method} ${path}`)
    if (path === '/api/assets' && method === 'GET') return route.fulfill({ json: listOf(register.assets) })
    if (path === '/api/assets' && method === 'POST') {
      const created = stored(request.postDataJSON() as Input, uuid())
      register.assets.push(created)
      return route.fulfill({ status: 201, json: detail(created) })
    }
    if (!found) {
      return route.fulfill({ status: 404, json: { title: 'Asset not found.', errors: { code: ['AssetNotFound'] } } })
    }
    if (tail === 'edits' && method === 'POST') {
      const now = Date.now()
      return route.fulfill({ status: 201, json: {
        editId: uuid(),
        serverTimeUtc: new Date(now).toISOString(),
        expiresAtUtc: new Date(now + 300_000).toISOString(),
        asset: detail(found),
      } })
    }
    if (tail === 'edit-status') {
      const editId = new URL(request.url()).searchParams.get('editId')!
      const expiresAtUtc = '2099-01-01T00:00:00Z'
      return route.fulfill({ json: {
        assetId,
        availability: 'Blocked',
        activeEdit: { id: editId, expiresAtUtc },
        watchedEdit: { id: editId, state: 'Active', expiresAtUtc },
      } })
    }
    if (tail?.startsWith('edits/') && method === 'DELETE') {
      register.releases += 1
      return route.fulfill({ status: 204 })
    }
    if (!tail && method === 'PUT') {
      const saved = stored(request.postDataJSON() as Input, found.id)
      register.assets.splice(register.assets.indexOf(found), 1, saved)
      return route.fulfill({ json: detail(saved) })
    }
    if (!tail && method === 'DELETE') {
      register.assets.splice(register.assets.indexOf(found), 1)
      return route.fulfill({ status: 204 })
    }
    return route.fulfill({ status: 404, json: { title: `Unexpected request: ${path}` } })
  })
  return register
}

const navigation = (page: Page) => page.getByRole('navigation', { name: 'Primary' })
const savingsRow = (page: Page) => page.locator('tbody tr').filter({ hasText: 'Calculated from your accounts' })
/** The rows of stored assets, or of valuations: every row but Savings. */
const dataRows = (page: Page) => page.locator('tbody tr').filter({ hasNotText: 'Calculated from your accounts' })
const row = (page: Page, name: string) =>
  dataRows(page).filter({ has: page.getByRole('button', { name: `Edit ${name}`, exact: true }) })
const total = (page: Page, code: string) => page.getByRole('row', { name: new RegExp(`^Total ${code} `) })
const heading = (page: Page, name: string) => page.getByRole('heading', { name, exact: true })
const field = (page: Page, name: string) => page.getByLabel(name, { exact: true })
const valuationDialog = (page: Page) => page.getByRole('dialog', { name: 'Add Valuation' })
const discardDialog = (page: Page) => page.getByRole('dialog', { name: 'Discard Unsaved Changes?' })

async function openAssets(page: Page) {
  await page.goto('/')
  await navigation(page).getByRole('button', { name: 'Assets' }).click()
  await page.mouse.move(600, 400)
  await expect(heading(page, 'Assets')).toBeVisible()
}

async function enterValuation(page: Page, value: string, date: string) {
  await page.getByRole('button', { name: 'Add Valuation' }).click()
  const dialog = valuationDialog(page)
  await dialog.getByLabel('Value', { exact: true }).fill(value)
  await dialog.getByLabel('Valuation Date').fill(date)
  await dialog.getByRole('button', { name: 'OK' }).click()
}

test('Assets sits directly below Accounts and an empty register shows only Savings', async ({ page }) => {
  await mockApi(page)
  await openAssets(page)

  const names = await navigation(page).getByRole('button').allInnerTexts()
  const labels = names.map((name) => name.trim()).filter(Boolean)
  expect(labels.indexOf('Assets')).toBe(labels.indexOf('Accounts') + 1)
  await expect(page).toHaveURL(/\/assets$/)
  await expect(savingsRow(page)).toContainText('Savings')
  await expect(savingsRow(page)).toContainText('System asset calculated from your accounts')
  await expect(savingsRow(page)).toContainText('$0.00')
  await expect(savingsRow(page).getByRole('button')).toHaveCount(0)
  await expect(dataRows(page)).toHaveCount(0)
  await expect(total(page, 'AUD')).toContainText('$0.00')
  await expect(page.getByRole('button', { name: 'Add Asset' })).toBeEnabled()
})

test('refuses the reserved name on the Name field', async ({ page }) => {
  const register = await mockApi(page)
  await openAssets(page)
  await page.getByRole('button', { name: 'Add Asset' }).click()
  await field(page, 'Name').fill(' savings ')

  await page.getByRole('button', { name: 'Save' }).click()

  await expect(field(page, 'Name')).toHaveAccessibleDescription('This name is reserved for the system Savings asset')
  expect(register.writes).toEqual([])
})

test('a list of 100 assets renders within 2 s of selecting Assets (SC-002)', async ({ page }) => {
  await mockApi(page, Array.from({ length: 100 }, (_, index) =>
    asset(`Asset ${String(index + 1).padStart(3, '0')}`, 'AUD', [index + 1, '2026-01-01'])))
  await page.goto('/')
  const assets = navigation(page).getByRole('button', { name: 'Assets' })
  await expect(assets).toBeVisible()

  const started = Date.now()
  await assets.click()
  await expect(total(page, 'AUD')).toContainText('$5,050.00')
  await expect(dataRows(page)).toHaveCount(100)

  expect(Date.now() - started).toBeLessThan(2000)
})

test('adds an asset, storing nothing until Save, and it appears last', async ({ page }) => {
  const register = await mockApi(page, [asset('House', 'AUD', [12000, '2026-01-01'])])
  await openAssets(page)

  await page.getByRole('button', { name: 'Add Asset' }).click()
  await expect(page).toHaveURL(/\/assets\/new$/)
  await field(page, 'Name').fill('Car')
  await field(page, 'Currency').selectOption('AUD')

  await page.getByRole('button', { name: 'Add Valuation' }).click()
  await valuationDialog(page).getByLabel('Value', { exact: true }).fill('999')
  await valuationDialog(page).getByRole('button', { name: 'Cancel' }).click()
  await expect(page.getByText('No valuations yet.')).toBeVisible()

  await enterValuation(page, '3500', '2026-02-01')
  await expect(dataRows(page)).toContainText(['$3,500.00'])
  expect(register.writes).toEqual([])

  await page.getByRole('button', { name: 'Save' }).click()

  await expect(page).toHaveURL(/\/assets$/)
  await expect(dataRows(page)).toHaveCount(2)
  await expect(dataRows(page).last()).toContainText('Car')
  await expect(total(page, 'AUD')).toContainText('$15,500.00')
  await expect(page.getByText('Car was saved.')).toBeVisible()
})

test('cancelling a new asset stores nothing', async ({ page }) => {
  const register = await mockApi(page)
  await openAssets(page)
  await page.getByRole('button', { name: 'Add Asset' }).click()
  await field(page, 'Name').fill('Car')

  await page.getByRole('button', { name: 'Cancel' }).click()
  await discardDialog(page).getByRole('button', { name: 'Discard Changes' }).click()

  await expect(page).toHaveURL(/\/assets$/)
  await expect(savingsRow(page)).toBeVisible()
  await expect(dataRows(page)).toHaveCount(0)
  expect(register.writes).toEqual([])
})

test('shows a field error for every invalid entry', async ({ page }) => {
  const register = await mockApi(page)
  await openAssets(page)
  await page.getByRole('button', { name: 'Add Asset' }).click()

  await page.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByText('Enter a name')).toBeVisible()
  await expect(field(page, 'Currency')).toHaveAccessibleDescription('Select a currency')
  await expect(page.getByText('Add at least one valuation')).toBeVisible()

  await field(page, 'Currency').selectOption('AUD')
  await enterValuation(page, '1', '2026-01-01')
  await page.getByRole('button', { name: 'Add Valuation' }).click()
  const dialog = valuationDialog(page)
  const value = dialog.getByLabel('Value', { exact: true })
  const date = dialog.getByLabel('Valuation Date')
  // A negative value cannot be entered at all: the sign never appears.
  await value.pressSequentially('-5')
  await expect(value).toHaveValue('5')
  await date.fill('9999-01-01')
  await dialog.getByRole('button', { name: 'OK' }).click()
  await expect(dialog.getByText('Enter a date that is not in the future')).toBeVisible()
  await date.fill('2026-01-01')
  await dialog.getByRole('button', { name: 'OK' }).click()
  await expect(dialog.getByText('This valuation date is already used')).toBeVisible()
  expect(register.writes).toEqual([])
})

test('a yen value takes no decimals', async ({ page }) => {
  await mockApi(page)
  await openAssets(page)
  await page.getByRole('button', { name: 'Add Asset' }).click()
  await field(page, 'Currency').selectOption('JPY')
  await page.getByRole('button', { name: 'Add Valuation' }).click()
  const value = valuationDialog(page).getByLabel('Value', { exact: true })

  await value.pressSequentially('5000.75')
  await expect(value).toHaveValue('500075')
  await value.blur()

  await expect(value).toHaveValue('¥500,075')
})

test('editing adds and deletes valuations, and each currency keeps its own total', async ({ page }) => {
  const register = await mockApi(page, [
    asset('House', 'AUD', [12000, '2026-01-01'], [10000, '2025-01-01']),
    asset('Car', 'AUD', [3500, '2026-01-01']),
    asset('Shares', 'USD', [2000, '2026-01-01']),
  ])
  await openAssets(page)
  await expect(total(page, 'AUD')).toContainText('$15,500.00')
  await expect(total(page, 'USD')).toContainText('$2,000.00')

  await page.getByRole('button', { name: 'Edit House', exact: true }).click()
  await expect(page).toHaveURL(new RegExp(`/assets/${register.assets[0]!.id}$`))
  await expect(field(page, 'Name')).toHaveValue('House')
  await expect(page.getByText('Currency: Australian Dollar (AUD)')).toBeVisible()
  await expect(page.getByLabel('Currency')).toHaveCount(0)
  await enterValuation(page, '20000', '2026-03-01')
  await page.getByRole('button', { name: 'Delete valuation dated 1 Jan 2025' }).click()
  expect(register.assets[0]!.valuations).toHaveLength(2)
  await page.getByRole('button', { name: 'Save' }).click()

  await expect(page).toHaveURL(/\/assets$/)
  await expect(row(page, 'House')).toContainText('$20,000.00')
  await expect(row(page, 'House')).toContainText('1 Mar 2026')
  await expect(total(page, 'AUD')).toContainText('$23,500.00')
  await expect(total(page, 'USD')).toContainText('$2,000.00')
  expect(register.assets[0]!.valuations.map((item) => item.valuationDate).sort())
    .toEqual(['2026-01-01', '2026-03-01'])
})

test('asks before browser Back discards unsaved edits', async ({ page }) => {
  const register = await mockApi(page, [asset('House', 'AUD', [1, '2026-01-01'])])
  await openAssets(page)
  await page.getByRole('button', { name: 'Edit House', exact: true }).click()
  await field(page, 'Name').fill('Home')
  const editUrl = page.url()

  await page.goBack()
  await expect(discardDialog(page)).toBeVisible()
  await expect(page).toHaveURL(editUrl)
  await discardDialog(page).getByRole('button', { name: 'Stay on This Page' }).click()
  await expect(field(page, 'Name')).toHaveValue('Home')
  expect(register.releases).toBe(0)

  await page.goBack()
  await discardDialog(page).getByRole('button', { name: 'Discard Changes' }).click()

  await expect(page).toHaveURL(/\/assets$/)
  await expect(row(page, 'House')).toBeVisible()
  await expect.poll(() => register.releases).toBe(1)
  expect(register.assets[0]!.name).toBe('House')
})

test('reloading an asset URL reopens the asset, and an unknown one returns to the list', async ({ page }) => {
  const register = await mockApi(page, [asset('House', 'AUD', [1, '2026-01-01'])])
  await page.goto(`/assets/${register.assets[0]!.id}`)
  await expect(field(page, 'Name')).toHaveValue('House')
  await page.reload()
  await expect(field(page, 'Name')).toHaveValue('House')

  await page.goto('/assets/550e8400-e29b-41d4-a716-999999999999')

  await expect(page.getByText('This asset no longer exists.')).toBeVisible()
  await expect(page).toHaveURL(/\/assets$/)
})

test('deletes an asset only once confirmed, and its total drops', async ({ page }) => {
  const register = await mockApi(page, [
    asset('House', 'AUD', [12000, '2026-01-01']),
    asset('Car', 'AUD', [3500, '2026-01-01']),
  ])
  await openAssets(page)

  await page.getByRole('button', { name: 'Delete Car' }).click()
  const dialog = page.getByRole('alertdialog', { name: 'Delete Asset' })
  await expect(dialog).toContainText('Car')
  await dialog.getByRole('button', { name: 'Cancel' }).click()
  await expect(dataRows(page)).toHaveCount(2)
  expect(register.writes).toEqual([])

  await page.getByRole('button', { name: 'Delete Car' }).click()
  await dialog.getByRole('button', { name: 'Delete', exact: true }).click()

  await expect(dataRows(page)).toHaveCount(1)
  await expect(total(page, 'AUD')).toContainText('$12,000.00')
  await expect(page.getByText('Car was deleted.')).toBeVisible()
  await expect(page).toHaveURL(/\/assets$/)
})

// 056 quickstart.md "Browser" scenarios 1 to 7.
const button = (page: Page, name: string) => page.getByRole('button', { name, exact: true })
const openEdit = async (page: Page, name: string) => {
  await button(page, `Edit ${name}`).click()
  await expect(button(page, 'Add Income Account')).toBeEnabled()
}
const incomeEntry = (page: Page, n: number) => page.getByRole('group', { name: `Income Entry ${n}` })
const description = (page: Page, n: number) =>
  incomeEntry(page, n).getByRole('textbox', { name: 'Income Description(s)' })
const chips = (page: Page, n: number) => incomeEntry(page, n).getByRole('button', { name: /^Remove (?!Income Account)/ })
const note = (page: Page) => page.getByText('All repayments or transfers to these accounts')
const expenseEntry = (page: Page, n: number) => page.getByRole('group', { name: `Expense Entry ${n}` })
const expenseDescription = (page: Page, n: number) =>
  expenseEntry(page, n).getByRole('textbox', { name: 'Expense Description(s)' })
const expenseChips = (page: Page, n: number) =>
  expenseEntry(page, n).getByRole('button', { name: /^Remove (?!Expense Account)/ })
const addExpenseDescription = async (page: Page, n: number, text: string) => {
  await expenseDescription(page, n).fill(text)
  await expenseDescription(page, n).press('Enter')
}
const addAccount = async (page: Page, kind: 'Income' | 'Expense', n: number, label?: string) => {
  await button(page, `Add ${kind} Account`).click()
  await expect(field(page, `${kind} Account ${n}`)).toBeFocused()
  if (label) await field(page, `${kind} Account ${n}`).selectOption({ label })
}
const addDescription = async (page: Page, n: number, text: string) => {
  await description(page, n).fill(text)
  await description(page, n).press('Enter')
}
const save = async (page: Page) => {
  await button(page, 'Save').click()
  await expect(heading(page, 'Assets')).toBeVisible()
}
const flat = () => [asset('Flat', 'AUD', [500000, '2026-01-01'])]

test('each income account keeps its own descriptions, and a removed one is gone on reopening', async ({ page }) => {
  const register = await mockApi(page, flat())
  await openAssets(page)
  await openEdit(page, 'Flat')
  expect(await page.locator('h2').allInnerTexts()).toEqual(['Cash Flow Rules', 'Valuations'])

  await addAccount(page, 'Income', 1, 'Rental Income (AUD)')
  await addAccount(page, 'Income', 2, 'Strata (AUD)')
  await addDescription(page, 1, 'Rent')
  await addDescription(page, 2, 'Levy')
  await expect(chips(page, 1)).toHaveCount(1)
  await expect(chips(page, 2)).toHaveCount(1)
  expect(register.writes.filter((write) => write.startsWith('PUT'))).toHaveLength(0)
  await save(page)

  await openEdit(page, 'Flat')
  await expect(field(page, 'Income Account 1')).toHaveValue(accounts[0]!.id)
  await expect(field(page, 'Income Account 2')).toHaveValue(accounts[2]!.id)
  await expect(chips(page, 1)).toHaveCount(1)
  await expect(chips(page, 2)).toHaveCount(1)

  await button(page, 'Remove Income Account 1').click()
  await save(page)
  await openEdit(page, 'Flat')
  await expect(field(page, 'Income Account 1')).toHaveValue(accounts[2]!.id)
  await expect(field(page, 'Income Account 2')).toHaveCount(0)
  expect(register.assets[0]!.incomeAccounts).toEqual([{ accountId: accounts[2]!.id, descriptions: ['Levy'] }])
})

test('income stops at five accounts and five descriptions an account', async ({ page }) => {
  await mockApi(page, flat())
  await openAssets(page)
  await openEdit(page, 'Flat')

  for (let n = 1; n <= 5; n += 1) await addAccount(page, 'Income', n)
  await expect(button(page, 'Add Income Account')).toBeDisabled()
  await expect(page.getByText('You can link up to 5 income accounts.')).toBeVisible()
  for (const text of ['a', 'b', 'c', 'd', 'e', 'f']) await addDescription(page, 1, text)
  await expect(page.getByText('Add up to 5 descriptions per account')).toBeVisible()
  await expect(chips(page, 1)).toHaveCount(5)
})

test('expense accounts keep their order, and an account is offered once per list', async ({ page }) => {
  const register = await mockApi(page, flat())
  await openAssets(page)
  await openEdit(page, 'Flat')

  await addAccount(page, 'Income', 1, 'Rental Income (AUD)')
  await addDescription(page, 1, 'Rent')
  await addAccount(page, 'Income', 2)
  await expect(field(page, 'Income Account 2').locator('option'))
    .toHaveText(['Choose Account', 'home loan (USD)', 'Strata (AUD)'])
  await button(page, 'Remove Income Account 2').click()
  await addAccount(page, 'Expense', 1)
  await expect(field(page, 'Expense Account 1').locator('option'))
    .toHaveText(['Choose Account', 'home loan (USD)', 'Rental Income (AUD)', 'Strata (AUD)'])
  await field(page, 'Expense Account 1').selectOption(accounts[2]!.id)
  await addAccount(page, 'Expense', 2, 'home loan (USD)')
  await addAccount(page, 'Expense', 3, 'Rental Income (AUD)')
  await expect(note(page)).toBeVisible()
  await button(page, 'Remove Expense Account 3').click()
  await save(page)

  await openEdit(page, 'Flat')
  await expect(field(page, 'Expense Account 1')).toHaveValue(accounts[2]!.id)
  await expect(field(page, 'Expense Account 2')).toHaveValue(accounts[1]!.id)
  await expect(field(page, 'Expense Account 3')).toHaveCount(0)
  expect(register.assets[0]!.expenseAccounts).toEqual([
    { accountId: accounts[2]!.id, descriptions: [] },
    { accountId: accounts[1]!.id, descriptions: [] },
  ])
})

// 057 quickstart.md "Browser" scenarios 1 to 7.
test('each expense account keeps its own descriptions, and removals are gone on reopening', async ({ page }) => {
  const register = await mockApi(page, flat())
  await openAssets(page)
  await openEdit(page, 'Flat')

  await addAccount(page, 'Expense', 1, 'home loan (USD)')
  await addAccount(page, 'Expense', 2, 'Strata (AUD)')
  await addExpenseDescription(page, 1, 'Repayment')
  await addExpenseDescription(page, 1, 'Interest')
  await addExpenseDescription(page, 2, 'Levy')
  await save(page)

  await openEdit(page, 'Flat')
  await expect(expenseChips(page, 1)).toHaveCount(2)
  await expect(expenseChips(page, 2)).toHaveCount(1)
  expect(register.assets[0]!.expenseAccounts).toEqual([
    { accountId: accounts[1]!.id, descriptions: ['Repayment', 'Interest'] },
    { accountId: accounts[2]!.id, descriptions: ['Levy'] },
  ])

  await expenseEntry(page, 1).getByRole('button', { name: 'Remove Interest' }).click()
  await button(page, 'Remove Expense Account 2').click()
  await save(page)
  await openEdit(page, 'Flat')
  await expect(expenseChips(page, 1)).toHaveCount(1)
  await expect(field(page, 'Expense Account 2')).toHaveCount(0)
  expect(register.assets[0]!.expenseAccounts).toEqual([
    { accountId: accounts[1]!.id, descriptions: ['Repayment'] },
  ])
})

test('expenses stop at five descriptions an account, with the income message', async ({ page }) => {
  await mockApi(page, flat())
  await openAssets(page)
  await openEdit(page, 'Flat')
  await addAccount(page, 'Expense', 1)

  for (const text of ['a', 'b', 'c', 'd', 'e', 'f']) await addExpenseDescription(page, 1, text)

  await expect(page.getByText('Add up to 5 descriptions per account')).toBeVisible()
  await expect(expenseChips(page, 1)).toHaveCount(5)
})

test('changing an expense account keeps its descriptions, and the note explains matching', async ({ page }) => {
  await mockApi(page, flat())
  await openAssets(page)
  await openEdit(page, 'Flat')
  await addAccount(page, 'Expense', 1, 'home loan (USD)')
  await addExpenseDescription(page, 1, 'Repayment')

  await field(page, 'Expense Account 1').selectOption({ label: 'Strata (AUD)' })

  await expect(expenseChips(page, 1)).toHaveCount(1)
  await expect(page.getByText(
    'except if a description is provided. Then only matching transactions will be treated as expenses.',
  )).toBeVisible()
})

test('Cancel discards expense descriptions', async ({ page }) => {
  const register = await mockApi(page, flat())
  const stored = [{ accountId: accounts[1]!.id, descriptions: ['Repayment'] }]
  register.assets[0]!.expenseAccounts = stored
  await openAssets(page)
  await openEdit(page, 'Flat')

  await addExpenseDescription(page, 1, 'Interest')
  await button(page, 'Cancel').click()
  await discardDialog(page).getByRole('button', { name: 'Discard Changes' }).click()
  await openEdit(page, 'Flat')

  await expect(expenseChips(page, 1)).toHaveCount(1)
  expect(register.assets[0]!.expenseAccounts).toEqual(stored)
})

test('Cancel discards entry changes', async ({ page }) => {
  const register = await mockApi(page, flat())
  const stored = [{ accountId: accounts[0]!.id, descriptions: ['Rent'] }]
  register.assets[0]!.incomeAccounts = stored
  await openAssets(page)
  await openEdit(page, 'Flat')

  await button(page, 'Remove Income Account 1').click()
  await addAccount(page, 'Expense', 1, 'Strata (AUD)')
  await button(page, 'Cancel').click()
  await discardDialog(page).getByRole('button', { name: 'Discard Changes' }).click()
  await openEdit(page, 'Flat')

  await expect(field(page, 'Income Account 1')).toHaveValue(accounts[0]!.id)
  await expect(chips(page, 1)).toHaveCount(1)
  await expect(field(page, 'Expense Account 1')).toHaveCount(0)
  expect(register.assets[0]!.incomeAccounts).toEqual(stored)
})

test('the cash flow panels stack on a narrow screen and every control is reached by keyboard', async ({ page }) => {
  await mockApi(page, flat())
  await openAssets(page)
  await openEdit(page, 'Flat')
  await addAccount(page, 'Income', 1, 'Rental Income (AUD)')
  await addAccount(page, 'Expense', 1, 'Strata (AUD)')
  const box = async (name: string) => (await heading(page, name).boundingBox())!
  expect((await box('Income')).y).toBe((await box('Expenses')).y)

  await page.setViewportSize({ width: 375, height: 800 })
  expect((await box('Expenses')).y).toBeGreaterThan((await description(page, 1).boundingBox())!.y)
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true)

  await field(page, 'Income Account 1').focus()
  for (const control of [
    button(page, 'Remove Income Account 1'),
    button(page, 'About Income Description(s)'),
    description(page, 1),
    button(page, 'Add Income Account'),
    field(page, 'Expense Account 1'),
    button(page, 'Remove Expense Account 1'),
    button(page, 'About Expense Description(s)'),
    expenseDescription(page, 1),
    button(page, 'Add Expense Account'),
  ]) {
    await page.keyboard.press('Tab')
    await expect(control).toBeFocused()
  }
})

// 058 quickstart.md "Browser" scenarios 3 and 4: the two new save rules, before anything is sent.
test('an income account without a description is refused on its field, and one with one saves', async ({ page }) => {
  const register = await mockApi(page, flat())
  await openAssets(page)
  await openEdit(page, 'Flat')
  await addAccount(page, 'Income', 1, 'Rental Income (AUD)')

  await button(page, 'Save').click()

  await expect(page.getByText('Add at least one description')).toBeVisible()
  expect(register.writes.filter((write) => write.startsWith('PUT'))).toHaveLength(0)
  await addDescription(page, 1, 'Rent')
  await save(page)
  expect(register.assets[0]!.incomeAccounts).toEqual([{ accountId: accounts[0]!.id, descriptions: ['Rent'] }])
})

test('an account on both sides needs a description on its expense entry', async ({ page }) => {
  const register = await mockApi(page, flat())
  await openAssets(page)
  await openEdit(page, 'Flat')
  await addAccount(page, 'Income', 1, 'Rental Income (AUD)')
  await addDescription(page, 1, 'Rent')
  await addAccount(page, 'Expense', 1, 'Rental Income (AUD)')

  await button(page, 'Save').click()

  await expect(page.getByText('Add a description: this account is also an income account')).toBeVisible()
  expect(register.writes.filter((write) => write.startsWith('PUT'))).toHaveLength(0)
  const expenseDescription = page.getByRole('textbox', { name: 'Expense Description(s)' }).first()
  await expenseDescription.fill('Gympie')
  await expenseDescription.press('Enter')
  await save(page)
  expect(register.assets[0]!.expenseAccounts).toEqual([{ accountId: accounts[0]!.id, descriptions: ['Gympie'] }])
})
