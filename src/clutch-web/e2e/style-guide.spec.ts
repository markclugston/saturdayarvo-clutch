/// <reference lib="dom" />
/// <reference lib="dom.iterable" />
import AxeBuilder from '@axe-core/playwright'
import { expect, test, type Locator, type Page } from '@playwright/test'
import { gotoAccounts, openAccounts } from './fixtures.js'

/*
 * Style-guide compliance states (specs/014-style-guide-compliance/contracts/visual-states.md).
 * Run only through playwright.style-guide.config.ts. Every API call is mocked.
 */

type Theme = 'Light' | 'Dark'

const accountId = '550e8400-e29b-41d4-a716-446655440011'
const otherAccountId = '550e8400-e29b-41d4-a716-446655440012'
const reviewId = '550e8400-e29b-41d4-a716-446655440099'
const longName = 'Household savings and everyday spending account for the whole family including holidays'
const accounts = [
  { id: accountId, description: longName, lastSuccessfulImportAtUtc: null },
  { id: otherAccountId, description: 'Everyday', lastSuccessfulImportAtUtc: null },
]
const assetId = '550e8400-e29b-41d4-a716-446655440301'
const assetEditId = '550e8400-e29b-41d4-a716-446655440302'
const longAssetName = 'Family home on the corner block with the granny flat and the workshop'
// 050: the calculated Savings row leads the list.
const savingsRow = {
  id: null, isSystem: true, name: 'Savings', description: null,
  latestValuation: { value: 3500, valuationDate: '2026-04-01' },
}
// With no accounts and no assets, the list is the one empty Savings row.
const savingsOnlyList = {
  assets: [{ ...savingsRow, latestValuation: { value: 0, valuationDate: null } }],
  totalValue: '0.00',
}
const assetList = {
  assets: [
    savingsRow,
    {
      id: assetId, isSystem: false, name: longAssetName,
      description: 'Valued by a local agent after the renovation of the kitchen, bathroom and rear deck',
      latestValuation: { value: 999999999999.99, valuationDate: '2026-01-01' },
    },
    {
      id: '550e8400-e29b-41d4-a716-446655440303', isSystem: false, name: 'Car', description: null,
      latestValuation: { value: 18500, valuationDate: '2025-06-30' },
    },
    {
      id: '550e8400-e29b-41d4-a716-446655440304', isSystem: false, name: 'Shares', description: 'Brokerage account',
      latestValuation: { value: 2000, valuationDate: '2026-03-01' },
    },
  ],
  totalValue: '1000000023999.99',
}
const assetDetail = {
  id: assetId, name: longAssetName, description: 'Brick and tile',
  valuations: [
    { id: '550e8400-e29b-41d4-a716-446655440311', value: 850000, valuationDate: '2026-01-01' },
    { id: '550e8400-e29b-41d4-a716-446655440312', value: 790000.5, valuationDate: '2025-01-01' },
  ],
  incomeAccounts: [] as Array<{ accountId: string; descriptions: string[] }>,
  expenseAccounts: [] as Array<{ accountId: string; descriptions: string[] }>,
}
const transactions = Array.from({ length: 8 }, (_, index) => ({
  id: `550e8400-e29b-41d4-a716-4466554401${String(index).padStart(2, '0')}`,
  transactionDate: `2024-03-${String(index + 10).padStart(2, '0')}`,
  description: `Card purchase ${index + 1} at a merchant with an exceptionally long trading name and location reference`,
  amount: `${(index + 1) * 12}.50`,
  direction: index % 2 === 0 ? 'Outgoing' : 'Incoming',
  balance: `${1000 - index * 12}.00`,
}))
// 030: Lists long enough to scroll well past their column headers.
const longTransactions = Array.from({ length: 60 }, (_, index) => ({
  ...transactions[index % transactions.length]!,
  id: `550e8400-e29b-41d4-a716-4466554406${String(index).padStart(2, '0')}`,
}))
const laterTransactions = transactions.map((transaction, index) => ({
  ...transaction,
  id: `550e8400-e29b-41d4-a716-4466554407${String(index).padStart(2, '0')}`,
  description: `Earlier purchase ${index + 1}`,
}))
// 033: available balances, newest first, including a negative and the widest amounts.
const availableBalances = [
  { id: '550e8400-e29b-41d4-a716-446655440501', balanceDate: '2024-03-20', amount: '-999999999999.99' },
  { id: '550e8400-e29b-41d4-a716-446655440502', balanceDate: '2024-03-19', amount: '0.00' },
  { id: '550e8400-e29b-41d4-a716-446655440503', balanceDate: '2024-03-18', amount: '1250.50' },
]
const longAvailableBalances = Array.from({ length: 60 }, (_, index) => ({
  id: `550e8400-e29b-41d4-a716-4466554409${String(index).padStart(2, '0')}`,
  balanceDate: new Date(Date.UTC(2024, 2, 20 - index)).toISOString().slice(0, 10),
  amount: availableBalances[index % availableBalances.length]!.amount,
}))
const longAssetList = {
  ...assetList,
  assets: [
    ...assetList.assets,
    ...Array.from({ length: 40 }, (_, index) => ({
      id: `550e8400-e29b-41d4-a716-4466554405${String(index).padStart(2, '0')}`,
      isSystem: false, name: `Holding ${index + 1}`, description: 'Brokerage account',
      latestValuation: { value: 1000 + index, valuationDate: '2026-02-01' },
    })),
  ],
}
const categoryNodes = [
  { id: 'group-1', parentId: null, name: 'Food and household running costs for the entire year', depth: 0 },
  { id: 'category-1', parentId: 'group-1', name: 'Groceries', depth: 1 },
  { id: 'group-2', parentId: null, name: 'Transport', depth: 0 },
]
const importReview = {
  id: reviewId,
  accountId,
  rowCount: 3,
  importRowCount: 2,
  duplicateConfirmationRequired: true,
  expiresAtUtc: '2099-01-01T00:00:00Z',
  configurationId: '550e8400-e29b-41d4-a716-446655440077',
  rows: [
    {
      sourceRowNumber: 2, transactionDate: '2024-01-02', description: 'Coffee', amount: '4.50',
      direction: 'Outgoing', isPossibleDuplicate: true, isExcluded: false, balance: '95.50',
    },
    {
      sourceRowNumber: 3, transactionDate: '2024-01-03', description: 'Salary', amount: '2000.00',
      direction: 'Incoming', isPossibleDuplicate: false, isExcluded: false, balance: '2095.50',
    },
    // 032: a row that will not be imported.
    {
      sourceRowNumber: 4, transactionDate: '2024-01-04', description: 'Fuel AUTH HOLD', amount: '40.00',
      direction: 'Outgoing', isPossibleDuplicate: false, isExcluded: true, balance: '2095.50',
    },
  ],
}
// 031: a long valuations list and a long import review.
const longAssetDetail = {
  ...assetDetail,
  valuations: Array.from({ length: 60 }, (_, index) => ({
    id: `550e8400-e29b-41d4-a716-4466554408${String(index).padStart(2, '0')}`,
    value: 850000 - index * 1000, valuationDate: `${2026 - index}-01-01`,
  })),
}
const longImportReview = {
  ...importReview,
  rowCount: 60,
  importRowCount: 60,
  rows: Array.from({ length: 60 }, (_, index) => ({
    ...importReview.rows[index % 2]!,
    sourceRowNumber: index + 2,
    description: `Card purchase ${index + 1} at a merchant with an exceptionally long trading name and location reference`,
  })),
}
const csv = {
  name: 'bank.csv',
  mimeType: 'text/csv',
  buffer: Buffer.from('Date,Description,Amount,Balance\n2024-01-02,Coffee,-4.50,95.50\n'),
}

type Session = 'ok' | 'unauthorized' | 'error' | 'hang'
type MortgagesMode = 'ok' | 'empty' | 'two' | 'many' | 'rates' | 'one-rate' | 'short' | 'longest' | 'error' | 'hang'

const longMortgageName = 'Family home loan with the offset account and the fixed rate period'
const mortgageFixture = (index: number) => ({
  accountId: `550e8400-e29b-41d4-a716-4466554402${String(index).padStart(2, '0')}`,
  accountName: index === 0 ? longMortgageName : `Mortgage ${index + 1}`,
  openingBalance: 500000.5,
  duration: 360,
  disbursalDate: '2000-01-01',
  paymentFrequency: 'Monthly',
  interestRateChanges: [
    { newInterestRate: 5.25, effectiveDate: '2000-01-01' },
    { newInterestRate: 6, effectiveDate: '2005-06-01' },
  ],
  version: 1,
})
// 024: 360 balances following the schedule with a wave on top; every 50th is blank and the last is below $0.
const actualBalancesFixture = () => ({
  periodCount: 360,
  balances: Array.from({ length: 360 }, (_, index) => {
    const period = index + 1
    return period % 50 === 0 ? null : (500000 - period * 1388.89 + 8000 * Math.sin(period / 20)).toFixed(2)
  }),
  payments: Array.from({ length: 360 }, () => '2750.00'),
})
// 027, 042: 120 balances falling $2,000 a month and payments of $2,725.00, so with interest at 6% the forecast
// starts at row 121, is $0.00 at row 250 and blank after.
const forecastBalancesFixture = () => ({
  periodCount: 360,
  balances: Array.from({ length: 120 }, (_, index) => (500000 - (index + 1) * 2000).toFixed(2)),
  payments: Array.from({ length: 120 }, () => '2725.00'),
})
// 043: 120 balances falling $100 a month with payments of $2,500.00, just above the interest at 6%, so the forecast
// is still owing at the last row, 1 Jan 2030.
const behindBalancesFixture = () => ({
  periodCount: 360,
  balances: Array.from({ length: 120 }, (_, index) => (500000 - (index + 1) * 100).toFixed(2)),
  payments: Array.from({ length: 120 }, () => '2500.00'),
})
// The account's own details: one change, or 60 (monthly from the disbursal date).
const oneRateDetails = () => ({
  ...mortgageFixture(0), accountId, interestRateChanges: [{ newInterestRate: 5.25, effectiveDate: '2000-01-01' }],
})
const sixtyRateDetails = () => ({
  ...mortgageFixture(0),
  accountId,
  interestRateChanges: Array.from({ length: 60 }, (_, index) => ({
    newInterestRate: 5 + (index % 4) / 4,
    effectiveDate: `${2000 + Math.floor(index / 12)}-${String((index % 12) + 1).padStart(2, '0')}-01`,
  })),
})
const emptyDetails = () => ({
  accountId, openingBalance: null, duration: null, disbursalDate: null, paymentFrequency: null,
  interestRateChanges: [], version: 0,
})

// 044: 30 months for the Dashboard chart, rising and falling, so it scrolls.
const cashDelta = {
  months: Array.from({ length: 30 }, (_, index) => ({
      month: `${2022 + Math.floor(index / 12)}-${String((index % 12) + 1).padStart(2, '0')}`,
      // Above, below and at zero, for the balance line (046).
      total: index % 10 === 9 ? '0.00' : `${index % 7 === 3 ? '-' : ''}${(index % 6 + 1) * 4000}.00`,
      delta: index % 5 === 4 ? '0.00' : `${index % 3 === 1 ? '-' : ''}${(index % 4 + 1) * 1250}.00`,
    })),
}

// Large amounts.
const largeCashDelta = {
  months: cashDelta.months.map((month, index) => ({
      ...month,
      total: index % 3 === 0 ? '-1250000.00' : '98765432.10',
      delta: index % 2 === 0 ? '100000.00' : '-1250000.00',    })),
}

// 058: an asset with 14 months of running net position (above, below and at zero), and one with no valuation or transaction.
const propertiesAssets = [
  {
    name: 'Rental Unit',
    latestValuation: { value: '420000.00', valuationDate: '2026-09-01' },
    debt: '-123456.78',
    months: Array.from({ length: 14 }, (_, index) => ({
      month: `${2025 + Math.floor((index + 9) / 12)}-${String(((index + 9) % 12) + 1).padStart(2, '0')}`,
      position: index === 6 ? '0.00' : `${index % 5 === 1 ? '-' : ''}${(index % 4 + 1) * 1500}.00`,
      income: index % 3 === 0 ? '0.00' : '2000.00',
      expense: index % 4 === 0 ? '0.00' : '800.00',
    })),
  },
  { name: 'Spare Room', latestValuation: null, months: [], debt: '0.00' },
]

// 064: the Balance Sheet, with its lines, trend and allocation.
const balanceTrend = Array.from({ length: 13 }, (_, index) => {
  const net = 1_700_000 + index * 65_000
  return {
    month: `${index < 2 ? 2025 : 2026}-${String(((index + 10) % 12) + 1).padStart(2, '0')}`,
    totalAssets: index < 2 ? null : `${net + 1_250_000}.00`,
    totalLiabilities: index < 2 ? null : '1250000.00',
    netPosition: index < 2 ? null : `${net}.00`,
  }
})
const balanceSheetOf = (assets: unknown[], liabilities: unknown[]) => ({
  month: '2026-11',
  latest: { month: '2026-11', totalAssets: '3774354.94', totalLiabilities: '1257499.19', netPosition: '2516855.75' },
  prior: { month: '2026-10', totalAssets: '3779617.61', totalLiabilities: '1314061.59', netPosition: '2465556.02' },
  assets,
  liabilities,
  trend: balanceTrend,
})
/** A stable asset or account id for a fixture line. */
const lineId = (number: number) => `00000000-0000-4000-8000-${String(number).padStart(12, '0')}`
const balanceAssets = [
  { kind: 'asset', id: lineId(11), name: 'Property', amount: '2574842.80' },
  { kind: 'asset', id: lineId(12), name: 'Superannuation', amount: '654280.55' },
  { kind: 'savings', id: null, name: 'Savings', amount: '126877.84' },
  { kind: 'asset', id: lineId(13), name: 'Shares', amount: '38000.00' },
  { kind: 'asset', id: lineId(14), name: 'Art', amount: '240.00' },
  { kind: 'asset', id: lineId(15), name: 'Wine', amount: '110.00' },
  { kind: 'asset', id: lineId(16), name: 'Coins', amount: '3.75' },
]
const balanceLiabilities = [
  { kind: 'account', id: lineId(17), name: 'Home Loan Offset', amount: '872416.32' },
  { kind: 'account', id: lineId(18), name: `Credit Card ${'with a very long account description '.repeat(3)}`, amount: '385082.87' },
]
const balanceSheet = balanceSheetOf(balanceAssets, balanceLiabilities)
const longBalanceSheet = balanceSheetOf(
  // Enough rows that a page-sized key press stays within the rows left to scroll.
  Array.from({ length: 100 }, (_, index) => ({ kind: 'asset', id: lineId(index + 100), name: `Holding ${index + 1}`, amount: `${1000 - index}.00` })),
  Array.from({ length: 100 }, (_, index) => ({ kind: 'account', id: lineId(index + 300), name: `Card ${index + 1}`, amount: `${500 - index}.00` })),
)
const emptyBalanceSheet = {
  ...balanceSheetOf([], []),
  latest: { month: '2026-11', totalAssets: '0.00', totalLiabilities: '0.00', netPosition: '0.00' },
  prior: null,
  trend: balanceTrend.map((point) => ({ ...point, totalAssets: null, totalLiabilities: null, netPosition: null })),
}

// 071: the Budget page. Long lists give Food 60 subcategories and 60 other top-level categories.
function budgetSummaryFixture(month: string, long: boolean) {
  const row = (id: string, parentId: string | null, name: string, depth: number, own: [string, number], total: [string, number], budget: string | null = null) => (
    { id, parentId, name, depth, ownTotal: own[0], ownCount: own[1], total: total[0], count: total[1], budget }
  )
  const subs = Array.from({ length: long ? 60 : 2 }, (_, index) => row(
    `sub-${index + 1}`, 'food', long ? `Sub ${index + 1}` : ['Groceries', 'Dining'][index]!, 1, ['25.00', 1], ['25.00', 1],
  ))
  const others = long
    ? Array.from({ length: 60 }, (_, index) => row(`cat-${index + 1}`, null, `Category ${index + 1}`, 0, ['10.00', 1], ['10.00', 1]))
    : [row('transport', null, 'Transport', 0, ['0.00', 0], ['0.00', 0]), row('home', null, 'Home', 0, ['80.00', 2], ['80.00', 2])]
  const food = row('food', null, 'Food', 0, ['40.00', 2], [`${40 + 25 * subs.length}.00`, 2 + subs.length], '500.00')
  return { month, unallocated: { total: '110.00', count: 4 }, categories: [food, ...subs, ...others] }
}

function budgetTransactionsFixture(category: string, long: boolean) {
  const count = category === 'unallocated' ? 4 : long ? 60 : 8
  return {
    items: Array.from({ length: count }, (_, index) => ({
      id: `budget-tx-${category}-${index + 1}`,
      transactionDate: `2026-11-${String(28 - (index % 27)).padStart(2, '0')}`,
      description: `Card purchase ${index + 1} at a merchant with an exceptionally long trading name`,
      amount: `${(index + 1) * 3}.50`,
      accountDescription: 'Everyday',
      categoryId: category === 'unallocated' ? null : category,
      allocation: category === 'unallocated' ? null : index % 2 === 0 ? 'Automatic' : 'Manual',
      confidencePercent: category === 'unallocated' || index % 2 !== 0 ? null : 87,
      // Every row has a note line and, with a coverage still free, the Add Note action (077).
      notes: [{
        id: `note-${index + 1}`, coverage: 'Merchant', version: 1,
        text: 'A long explanation of what this merchant is, long enough to be cut short on one line of the list',
      }],
      noteCoverages: ['Description', 'Merchant'],
    })),
  }
}

type Mock = {
  dashboard: 'ok' | 'empty' | 'error' | 'hang' | 'large'
  properties: 'ok' | 'empty' | 'error' | 'hang'
  balanceSheet: 'ok' | 'empty' | 'error' | 'hang'
  /** What reading the Budget month finds (071). */
  budget: 'ok' | 'error' | 'hang'
  /** The Budget's relearn (075): none, or the state it is in. */
  relearn: 'none' | 'Waiting' | 'Running' | 'Cancelling'
  theme: Theme | 'System'
  session: Session
  themeLoadFails: boolean
  failWrites: boolean
  ended: boolean
  /** The account preselects the user's own CSV file configuration. */
  rememberedConfiguration?: boolean
  mortgages: MortgagesMode
  /** The saved Amortization Schedule view, or 'delay' to answer only after 5 s. */
  loanPayoffTimeline: 'Burndown' | 'Schedule' | 'delay'
  /** The first mortgage is on an account whose balances (some blank, the last below $0) are plotted (024). */
  actualBalances: boolean
  /** With `actualBalances`, answer with balances that stop early, so a forecast follows them (027). */
  forecast: boolean
  /** With `actualBalances`, answer with balances whose forecast does not reach $0 in the schedule (043). */
  behind: boolean
  /** What opening an asset finds (029); 'expiring' gives an edit that lasts 1.5 s. */
  asset: 'open' | 'blocked' | 'ended' | 'expiring'
  /** Answer with transactions and assets lists that scroll (030). */
  longLists: boolean
  /** Answer the assets list with only an empty Savings row (050). */
  savingsOnly: boolean
  /** With `longLists`, offer a second page of transactions behind Load More (030). */
  morePages: boolean
  /** What reading an account's available balances finds (033). */
  availableBalances: 'ok' | 'empty' | 'error'
  /** The maximum import file size the browser reads (038). */
  maxFileSizeBytes: number
  /** When the mocked route received the saved-view request (ms since epoch). */
  loanPayoffTimelineRequestedAt?: number
}

async function mockApi(page: Page, options: Partial<Mock> = {}): Promise<Mock> {
  const mock: Mock = {
    dashboard: 'ok',
    properties: 'empty',
    balanceSheet: 'ok',
    budget: 'ok',
    relearn: 'none',
    theme: 'Light',
    session: 'ok',
    themeLoadFails: false,
    failWrites: false,
    ended: false,
    mortgages: 'ok',
    loanPayoffTimeline: 'Burndown',
    actualBalances: false,
    forecast: false,
    behind: false,
    asset: 'open',
    longLists: false,
    savingsOnly: false,
    morePages: false,
    availableBalances: 'ok',
    maxFileSizeBytes: 1000000,
    ...options,
  }
  await page.route((url) => url.pathname.startsWith('/api/'), async (route) => {
    const request = route.request()
    const path = new URL(request.url()).pathname
    const method = request.method()
    const search = new URL(request.url()).searchParams

    if (path === '/api/security/session') {
      if (mock.session === 'hang') return new Promise<void>(() => {})
      if (mock.session === 'unauthorized') return route.fulfill({ status: 401, json: { title: 'Unauthorized' } })
      if (mock.session === 'error') return route.fulfill({ status: 500, json: { title: 'Server error' } })
      return route.fulfill({ json: { id: 'browser-user', roles: ['Administrator'] } })
    }
    if (path === '/api/security/csrf-token') return route.fulfill({ json: { requestToken: 'test-token' } })
    if (path === '/api/assets' && method === 'GET') {
      if (mock.savingsOnly) return route.fulfill({ json: savingsOnlyList })
      return route.fulfill({ json: mock.longLists ? longAssetList : assetList })
    }
    if (path === `/api/assets/${assetId}/edits` && method === 'POST') {
      const now = Date.now()
      if (mock.asset === 'blocked') {
        return route.fulfill({ status: 409, json: {
          title: 'This asset is being edited in another session.',
          status: 409,
          errors: { code: ['AssetEditActive'] },
          editStatus: {
            assetId, availability: 'Blocked',
            activeEdit: { id: assetEditId, expiresAtUtc: '2099-01-01T00:00:00Z' }, watchedEdit: null,
          },
        } })
      }
      const lifetime = mock.asset === 'expiring' ? 1500 : 300_000
      return route.fulfill({ status: 201, json: {
        editId: assetEditId,
        serverTimeUtc: new Date(now).toISOString(),
        expiresAtUtc: new Date(now + lifetime).toISOString(),
        asset: mock.longLists ? longAssetDetail : assetDetail,
      } })
    }
    if (path === `/api/assets/${assetId}/edit-status`) {
      const activeEdit = { id: assetEditId, expiresAtUtc: '2099-01-01T00:00:00Z' }
      if (!search.get('editId')) {
        return route.fulfill({ json: { assetId, availability: 'Blocked', activeEdit, watchedEdit: null } })
      }
      if (mock.asset === 'ended') {
        return route.fulfill({ json: {
          assetId, availability: 'Available', activeEdit: null,
          watchedEdit: {
            id: assetEditId, state: 'Ended', endedAtUtc: '2026-01-01T00:00:00Z',
            endedBy: { userId: 'browser-user', userName: 'owner@example.test' },
          },
        } })
      }
      return route.fulfill({ json: {
        assetId, availability: 'Blocked', activeEdit,
        watchedEdit: { id: assetEditId, state: 'Active', expiresAtUtc: '2099-01-01T00:00:00Z' },
      } })
    }
    if (path === '/api/preferences/navigation') return route.fulfill({ json: { state: 'Unpinned' } })
    if (path === '/api/preferences/loan-payoff-timeline') {
      if (method === 'PUT') {
        const body = request.postDataJSON() as { view: 'Burndown' | 'Schedule' }
        return route.fulfill({ json: { view: body.view } })
      }
      mock.loanPayoffTimelineRequestedAt = Date.now()
      if (mock.loanPayoffTimeline === 'delay') {
        await new Promise((resolve) => setTimeout(resolve, 5000))
        return route.fulfill({ json: { view: 'Schedule' } }).catch(() => undefined)
      }
      return route.fulfill({ json: { view: mock.loanPayoffTimeline } })
    }
    if (path === '/api/preferences/theme') {
      if (mock.themeLoadFails) return route.fulfill({ status: 500, json: { title: 'Preference failure' } })
      return route.fulfill({ json: { mode: mock.theme } })
    }
    if (path === '/api/mortgages' && method === 'GET') {
      if (mock.mortgages === 'hang') return new Promise<void>(() => {})
      if (mock.mortgages === 'error') return route.fulfill({ status: 500, json: { title: 'Server error' } })
      if (mock.mortgages === 'short') return route.fulfill({ json: [{ ...mortgageFixture(1), duration: 6 }] })
      // Weekly from 2000 to close to the last date there is, 31 Dec 9999.
      if (mock.mortgages === 'longest') {
        return route.fulfill({ json: [{ ...mortgageFixture(1), duration: 417000, paymentFrequency: 'Weekly' }] })
      }
      const count = mock.mortgages === 'empty' ? 0 : mock.mortgages === 'many' ? 10 : mock.mortgages === 'two' ? 2 : 1
      return route.fulfill({
        json: Array.from({ length: count }, (_, index) => (
          mock.actualBalances && index === 0 ? { ...mortgageFixture(index), accountId: otherAccountId } : mortgageFixture(index)
        )),
      })
    }
    if (path === `/api/accounts/${accountId}/mortgage`) {
      if (method === 'GET') {
        if (mock.mortgages === 'hang') return new Promise<void>(() => {})
        if (mock.mortgages === 'empty') return route.fulfill({ json: emptyDetails() })
        if (mock.mortgages === 'rates') return route.fulfill({ json: sixtyRateDetails() })
        if (mock.mortgages === 'one-rate') return route.fulfill({ json: oneRateDetails() })
        const { openingBalance, duration, disbursalDate, paymentFrequency, interestRateChanges, version } = mortgageFixture(0)
        return route.fulfill({
          json: { accountId, openingBalance, duration, disbursalDate, paymentFrequency, interestRateChanges, version },
        })
      }
      if (method === 'PUT' && !mock.failWrites) {
        const body = request.postDataJSON() as { version: number }
        return route.fulfill({ json: { ...mortgageFixture(0), ...body, accountId, version: body.version + 1 } })
      }
    }
    if (method !== 'GET') {
      if (mock.failWrites) {
        return route.fulfill({
          status: 400,
          json: { title: 'Validation failed', detail: 'The request could not be saved. Check the values and try again.' },
        })
      }
      if (path === `/api/accounts/${accountId}/import-reviews`) {
        return route.fulfill({ status: 201, json: mock.longLists ? longImportReview : importReview })
      }
      if (method === 'PUT' && path === '/api/admin/import-limits') return route.fulfill({ json: limits })
      return route.fulfill({ status: 204 })
    }
    if (path === '/api/mortgages/period-balances') {
      if (mock.behind) return route.fulfill({ json: behindBalancesFixture() })
      return route.fulfill({ json: mock.forecast ? forecastBalancesFixture() : actualBalancesFixture() })
    }
    if (path === '/api/accounts') return route.fulfill({ json: mock.dashboard === 'empty' ? [] : accounts })
    if (path === '/api/dashboard/cash-at-bank-delta') {
      if (mock.dashboard === 'hang') return new Promise<void>(() => {})
      if (mock.dashboard === 'error') return route.fulfill({ status: 500, json: { title: 'Server error' } })
      if (mock.dashboard === 'large') return route.fulfill({ json: largeCashDelta })
      if (mock.dashboard === 'empty') return route.fulfill({ json: { months: [] } })
      return route.fulfill({ json: cashDelta })
    }
    if (path === '/api/dashboard/properties') {
      if (mock.properties === 'hang') return new Promise<void>(() => {})
      if (mock.properties === 'error') return route.fulfill({ status: 500, json: { title: 'Server error' } })
      return route.fulfill({ json: { assets: mock.properties === 'ok' ? propertiesAssets : [] } })
    }
    if (path === '/api/balance-sheet') {
      if (mock.balanceSheet === 'hang') return new Promise<void>(() => {})
      if (mock.balanceSheet === 'error') return route.fulfill({ status: 500, json: { title: 'Server error' } })
      if (mock.balanceSheet === 'empty') return route.fulfill({ json: emptyBalanceSheet })
      return route.fulfill({ json: mock.longLists ? longBalanceSheet : balanceSheet })
    }
    if (path === `/api/accounts/${accountId}`) return route.fulfill({ json: accounts[0] })
    if (path === `/api/accounts/${accountId}/transactions`) {
      if (search.has('cursor')) return route.fulfill({ json: { items: laterTransactions, nextCursor: null } })
      return route.fulfill({ json: {
        items: mock.longLists ? longTransactions : transactions,
        nextCursor: mock.morePages ? 'next-page' : null,
      } })
    }
    if (path === `/api/accounts/${accountId}/available-balances`) {
      if (mock.availableBalances === 'error') return route.fulfill({ status: 500, json: { title: 'Server error' } })
      if (mock.availableBalances === 'empty') return route.fulfill({ json: [] })
      return route.fulfill({ json: mock.longLists ? longAvailableBalances : availableBalances })
    }
    if (path === `/api/accounts/${accountId}/csv-file-configurations`) {
      return route.fulfill({ json: {
        rememberedConfigurationId: mock.rememberedConfiguration ? userConfiguration.id : null,
        configurations: [systemConfiguration, userConfiguration],
      } })
    }
    if (path === `/api/accounts/${accountId}/import-status`) {
      const watching = search.get('reviewId')
      if (!watching) {
        return route.fulfill({ json: { accountId, availability: 'Available', activeImport: null, watchedImport: null } })
      }
      if (mock.ended) {
        return route.fulfill({ json: {
          accountId,
          availability: 'Available',
          activeImport: null,
          watchedImport: {
            id: watching,
            state: 'Ended',
            endedAtUtc: '2024-01-01T00:00:00Z',
            endedBy: { userId: 'other-user', userName: 'Another User' },
          },
        } })
      }
      return route.fulfill({ json: {
        accountId,
        availability: 'Blocked',
        activeImport: { id: watching, stage: 'Preview', canEnd: true, expiresAtUtc: '2099-01-01T00:00:00Z' },
        watchedImport: { id: watching, state: 'Ready', expiresAtUtc: '2099-01-01T00:00:00Z' },
      } })
    }
    if (path === '/api/budget-review') {
      if (mock.budget === 'hang') return new Promise<void>(() => {})
      if (mock.budget === 'error') return route.fulfill({ status: 500, json: { title: 'Server error' } })
      return route.fulfill({ json: budgetSummaryFixture(search.get('month') ?? '2026-11', mock.longLists) })
    }
    if (path === '/api/budget-review/relearn') {
      if (mock.relearn === 'none') return route.fulfill({ status: 204 })
      const running = mock.relearn !== 'Waiting'
      return route.fulfill({ json: {
        relearnId: 'relearn-1', state: mock.relearn, phase: running ? 'Reallocating' : null, mlSkipped: false,
        done: running ? 500 : 0, total: running ? 2000 : 0, skipped: 0, endedAtUtc: null,
      } })
    }
    if (path === '/api/budget-review/transactions') {
      return route.fulfill({ json: budgetTransactionsFixture(search.get('category') ?? 'food', mock.longLists) })
    }
    if (path === '/api/budget-review/allocations') {
      if (mock.failWrites) {
        return route.fulfill({ status: 404, json: { title: 'Transaction not found.', errors: {
          transactionIds: ['Transaction budget-tx-food-1 does not exist or is not available to this user.'],
        } } })
      }
      return route.fulfill({ json: { changed: 1, unchanged: 0 } })
    }
    if (path.startsWith('/api/budget-review/budgets/')) {
      if (request.method() === 'DELETE') return route.fulfill({ status: 204 })
      return route.fulfill({ json: { categoryId: 'food', amount: '500.00' } })
    }
    if (path === '/api/category-nodes') return route.fulfill({ json: categoryNodes })
    if (/^\/api\/category-nodes\/[^/]+\/deletion-impact$/.test(path)) return route.fulfill({ json: { itemCount: 1 } })
    if (path === '/api/admin/import-limits') return route.fulfill({ json: limits })
    if (path === '/api/import-limits/upload') {
      return route.fulfill({
        json: { maxFileSizeBytes: mock.maxFileSizeBytes, maxRowsPerImport: limits.maxRowsPerImport },
      })
    }
    return route.fulfill({ status: 404, json: { title: `Unexpected request: ${path}` } })
  })
  return mock
}

const limits = { maxFileSizeBytes: 1000000, maxRowsPerImport: 1000, maxImportAttemptsPerUserPerMinute: 5 }

const systemConfiguration = {
  id: '6f0d8c0e-2b1a-4c55-9d53-0a6b4f0b7a11',
  name: 'Bankwest',
  isSystem: true,
  version: 1,
  mapping: {
    dateColumn: 2,
    descriptionColumn: 3,
    dateFormat: 'dd/MM/yyyy',
    amountMode: 'SeparateIncomingOutgoing',
    incomingAmountColumn: 6,
    outgoingAmountColumn: 5,
    balanceColumn: 7,
  },
}
const userConfiguration = {
  id: '550e8400-e29b-41d4-a716-446655440077',
  name: 'Everyday Bank',
  isSystem: false,
  version: 2,
  mapping: {
    dateColumn: 0,
    descriptionColumn: 1,
    dateFormat: 'yyyy-MM-dd',
    amountMode: 'Signed',
    signedAmountColumn: 2,
    incomingSign: 'Positive',
  },
}

async function forceDark(page: Page) {
  await page.evaluate(() => document.documentElement.classList.add('dark'))
}

async function expectTheme(page: Page, theme: Theme) {
  await expect(page.locator('html')).toHaveClass(theme === 'Dark' ? /dark/ : /^(?!.*dark)/)
}

const transactionsTable = (page: Page) => page.getByRole('table', { name: 'Transactions for this account' })
const balancesTable = (page: Page) => page.getByRole('table', { name: 'Available balances for this account' })
const balanceForm = (page: Page) => page.getByRole('form', { name: 'Account and Available Balance' })
const balanceAmount = (page: Page) => balanceForm(page).getByRole('textbox', { name: 'Available Balance', exact: true })
const saveAccount = (page: Page) => balanceForm(page).getByRole('button', { name: 'Save', exact: true })

async function openAccountPage(page: Page) {
  await page.getByRole('button', { name: new RegExp(longName) }).click()
  await expect(page.getByRole('heading', { name: 'Account Details' })).toBeVisible()
  await expect(transactionsTable(page)).toBeVisible()
}

async function openAccountDetails(page: Page) {
  await openAccountPage(page)
  await expect(balancesTable(page)).toBeVisible()
}

const configurationPicker = (page: Page) => page.getByLabel('CSV File Configuration', { exact: true })
const saveAndReview = (page: Page) =>
  page.getByRole('button', { name: 'Save Configuration & Review Import', exact: true })

async function openImportScreen(page: Page) {
  await openAccountDetails(page)
  await page.getByRole('button', { name: 'Import Transactions' }).click()
  await expect(page.getByRole('heading', { name: 'Import Transactions' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Choose CSV File' })).toBeEnabled()
  await expect(page.getByRole('option', { name: 'Everyday Bank' })).toBeAttached()
}

async function openImportWithFile(page: Page) {
  await openImportScreen(page)
  await page.locator('#csv-file').setInputFiles(csv)
  await expect(page.getByText(/^Selected file:/)).toBeVisible()
  await expect(configurationPicker(page)).toBeEnabled()
}

async function fillConfiguration(page: Page, name = 'Holiday Bank') {
  await page.getByLabel('Configuration Name').fill(name)
  await page.getByLabel('Transaction Date Column').selectOption('0')
  await page.getByLabel('Description Column').selectOption('1')
  await expect(page.getByLabel('Date Format')).toHaveValue('Year-Month-Day (YYYY-MM-DD)')
  await page.getByLabel('Amount Mapping').selectOption('Signed')
  await page.getByLabel('Signed Amount Column').selectOption('2')
  await page.getByLabel('Incoming Transactions Use').selectOption('Positive')
}

async function openImportReview(page: Page) {
  await openImportWithFile(page)
  await fillConfiguration(page)
  await saveAndReview(page).click()
  await expect(page.getByRole('heading', { name: 'Review Transactions' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Cancel Review' })).toBeEnabled()
}

async function openMortgages(page: Page) {
  await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Dashboard' }).click()
  await page.getByRole('navigation', { name: 'Dashboard' }).getByRole('button', { name: 'Mortgages' }).click()
  // Park the pointer on the logo: anywhere over the card could hover a chart point into a screenshot.
  await page.mouse.move(1, 1)
}

/** The Mortgage Details group of the account screen. */
const mortgageForm = (page: Page) => page.getByRole('form', { name: 'Mortgage Details' })

async function openAccountMortgage(page: Page) {
  await openAccountDetails(page)
  await expect(mortgageForm(page)).toBeVisible()
  await page.mouse.move(600, 400)
}

async function fillNewMortgage(page: Page) {
  await page.getByLabel('Opening Balance').fill('250000')
  await page.getByLabel('Duration').fill('120')
  await page.getByLabel('Disbursal Date').fill('2020-01-01')
  await page.getByLabel('Payment Frequency').selectOption('Monthly')
  await page.getByRole('button', { name: 'Interest Rates' }).click()
  const dialog = page.getByRole('dialog', { name: 'Interest Rates' })
  await dialog.getByLabel('New Interest Rate').fill('4.5')
  await dialog.getByRole('button', { name: 'Add', exact: true }).click()
  await dialog.getByRole('button', { name: 'Close' }).click()
  await expect(dialog).toHaveCount(0)
}

const rateDialog = (page: Page) => page.getByRole('dialog', { name: 'Interest Rates' })

const timelineGroup = (page: Page) => page.getByRole('region', { name: /Amortization Schedule$/ })

const assetPoints = (page: Page) => page.getByRole('img', { name: /\d{4}: cash invested/ })
const timelineTooltip = (page: Page) => page.locator('[data-slot="tooltip-popup"]')

async function openRateDialog(page: Page) {
  await page.getByRole('button', { name: 'Interest Rates' }).click()
  await expect(rateDialog(page)).toBeVisible()
  await page.mouse.move(5, 5)
}

async function openAssets(page: Page) {
  await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Assets' }).click()
  await page.mouse.move(600, 400)
}

async function openAsset(page: Page) {
  await openAssets(page)
  await page.getByRole('button', { name: `Edit ${longAssetName}`, exact: true }).click()
}

const regularToasts = (page: Page) => page.getByRole('region', { name: 'Notifications', exact: true })
const persistentToasts = (page: Page) => page.getByRole('region', { name: 'Persistent notifications' })

/** Lets an edit expire, then deletes an asset so a regular toast joins the persistent one. */
async function showBothToastStacks(page: Page) {
  await openAsset(page)
  await expect(persistentToasts(page).getByRole('status')).toContainText('expired')
  await page.getByRole('button', { name: 'Delete Car' }).click()
  await page.getByRole('alertdialog').getByRole('button', { name: 'Delete', exact: true }).click()
  await expect(regularToasts(page).getByRole('status')).toContainText('Car was deleted.')
}

// 030, 031: The lists whose card stops at the top of the content panel while the panel moves their rows.
// `deletes`: a row's last button opens a confirmation. `wide`: the table scrolls sideways at 320 px.
const pinnedLists = [
  {
    name: 'transactions',
    open: openAccountDetails,
    table: transactionsTable,
    buttonsPerRow: 1,
    deletes: true,
    wide: true,
  },
  {
    name: 'available-balances',
    open: openAccountDetails,
    table: balancesTable,
    buttonsPerRow: 1,
    deletes: true,
    wide: true,
  },
  {
    name: 'assets',
    open: openAssets,
    table: (page: Page) => page.getByRole('table', { name: 'Your assets with their latest valuations and total' }),
    buttonsPerRow: 2,
    deletes: true,
    wide: true,
  },
  {
    name: 'valuations',
    open: openAsset,
    table: (page: Page) => page.getByRole('table', { name: 'Valuations of this asset, newest first' }),
    buttonsPerRow: 1,
    deletes: false,
    wide: false,
  },
  {
    name: 'import-review',
    open: openImportReview,
    table: (page: Page) => page.getByRole('table', { name: 'Validated transactions for review' }),
    buttonsPerRow: 0,
    deletes: false,
    wide: true,
  },
  {
    name: 'budget-overview',
    open: openBudget,
    table: (page: Page) => page.getByRole('table', { name: 'Category Overview' }),
    buttonsPerRow: 1,
    deletes: false,
    wide: false,
  },
  {
    name: 'budget-breakdown',
    open: openBudgetFood,
    // With no heading above its rows, the list has room to pin on a screen the others do not.
    shortHeight: 280,
    table: (page: Page) => page.getByRole('table', { name: 'Subcategory Breakdown' }),
    buttonsPerRow: 1,
    deletes: false,
    wide: false,
  },
  {
    name: 'budget-transactions',
    open: openBudgetFood,
    table: (page: Page) => page.getByRole('table', { name: 'Transactions', exact: true }),
    // The header holds the Select All checkbox, which the first Tab reaches before any row (071).
    headerControls: 1,
    // The checkbox, the note line, the category pill and Add Note (077).
    buttonsPerRow: 4,
    deletes: false,
    wide: true,
  },
]
type PinnedList = Pick<(typeof pinnedLists)[number], 'table'>

/** Controls in a list's header, which Tab reaches before the first row's. */
const headerControlsOf = (list: object) => (list as { headerControls?: number }).headerControls ?? 0

async function tabPastHeader(page: Page, list: object) {
  for (let step = 0; step < headerControlsOf(list); step += 1) {
    await page.keyboard.press('Tab')
  }
}

/** The mortgages schedule: a table in a section, rendering only the rows in view. */
const scheduleList: PinnedList = { table: (page) => timelineGroup(page).getByRole('table') }

// A table's card, the region holding its rows, and its header.
const listSelectors = {
  card: '[data-slot="card"], section[data-slot="amortization-card"]',
  list: '[role="region"]',
  header: 'thead',
}

const listTable = (page: Page, list: PinnedList) => list.table(page)
const listRow = (page: Page, list: PinnedList, index: number) => listTable(page, list).locator('tbody tr').nth(index)

/** Where a list's card, header and rows are. Card edges are measured from where a stopped card's belong. */
async function pinGeometry(table: Locator) {
  return table.evaluate((element, selectors) => {
    const main = element.closest('main')!
    const card = element.closest(selectors.card)!.getBoundingClientRect()
    const region = element.closest(selectors.list)!
    const style = getComputedStyle(main)
    const panelTop = main.getBoundingClientRect().top
    return {
      scrollTop: main.scrollTop,
      maxScrollTop: main.scrollHeight - main.clientHeight,
      listScrollTop: region.scrollTop,
      hidden: region.scrollHeight - region.clientHeight,
      listOverflowY: getComputedStyle(region).overflowY,
      cardTop: card.top - (panelTop + parseFloat(style.paddingTop)),
      cardBottom: card.bottom - (panelTop + main.clientHeight - parseFloat(style.paddingBottom)),
      headerInCard: element.querySelector(selectors.header)!.getBoundingClientRect().top - card.top,
    }
  }, listSelectors)
}

/** True when the element is wholly between the list's header and the bottom of what the list shows. */
async function isShowingInList(target: Locator) {
  return target.evaluate((element) => {
    const region = element.closest('[role="region"]')!
    const view = region.getBoundingClientRect()
    const box = element.getBoundingClientRect()
    const headerBottom = region.querySelector('thead')!.getBoundingClientRect().bottom
    const panel = element.closest('main')!.getBoundingClientRect()
    return box.top >= headerBottom - 0.5 && box.bottom <= view.top + region.clientHeight + 0.5
      && box.top >= panel.top && box.bottom <= panel.bottom
  })
}

async function nextFrames(page: Page) {
  await page.evaluate(() => new Promise<void>((resolve) => {
    requestAnimationFrame(() => requestAnimationFrame(() => resolve()))
  }))
}

/** Scrolls the content panel and waits for the list to follow. */
async function scrollPanelTo(page: Page, scrollTop: number) {
  await page.locator('main').evaluate((element, value) => { element.scrollTop = value }, scrollTop)
  await nextFrames(page)
}

/** The panel positions at which the card stops and at which its list ends. */
async function pinnedRange(page: Page, list: PinnedList) {
  await scrollPanelTo(page, 0)
  await expect.poll(async () => (await pinGeometry(listTable(page, list))).hidden).toBeGreaterThan(500)
  const rest = await pinGeometry(listTable(page, list))
  const start = Math.ceil(rest.cardTop)
  return { start, end: start + rest.hidden, rest }
}

/** On an open list, scrolls to the middle of the range where its card is stopped. */
async function scrollListToMiddle(page: Page, list: PinnedList) {
  const { start, end } = await pinnedRange(page, list)
  await scrollPanelTo(page, Math.round((start + end) / 2))
  await expect.poll(async () => Math.abs((await pinGeometry(listTable(page, list))).cardTop)).toBeLessThan(1)
}

/** True when the header is what is seen across the visible width of each of its cells. */
async function headerIsOnTop(table: Locator) {
  return table.evaluate((element, selectors) => {
    const region = element.closest(selectors.list)!.getBoundingClientRect()
    const header = element.querySelector(selectors.header)
    return Array.from(element.querySelectorAll('thead th')).every((cell) => {
      const box = cell.getBoundingClientRect()
      const left = Math.max(box.left, region.left)
      const right = Math.min(box.right, region.right)
      if (right - left < 2) return true
      return [box.top + 2, box.bottom - 2].every((y) =>
        document.elementFromPoint((left + right) / 2, y)?.closest(selectors.header) === header)
    })
  }, listSelectors)
}

type StateDef = {
  name: string
  /** Pre-auth states and the theme-load failure never receive the theme from the API. */
  manualDark?: boolean
  mock?: Partial<Mock>
  reach: (page: Page, mock: Mock) => Promise<void>
}

const signedIn = { session: 'ok' } as const

/** Opens the Dashboard's Cash at Bank tab (070: the Dashboard lands on the Balance Sheet). */
async function openDashboard(page: Page) {
  await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Dashboard' }).click()
  await page.getByRole('navigation', { name: 'Dashboard' }).getByRole('button', { name: 'Cash at Bank' }).click()
  await page.mouse.move(600, 40)
}

async function openProperties(page: Page) {
  await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Dashboard' }).click()
  await page.getByRole('navigation', { name: 'Dashboard' }).getByRole('button', { name: 'Properties' }).click()
  // Parked above the cards, so no chart month is hovered.
  await page.mouse.move(600, 40)
}

/** Opens the Budget page (071): the overview, or Food's detail. */
async function openBudget(page: Page) {
  await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Budget', exact: true }).click()
  await page.mouse.move(600, 400)
  await expect(page.getByRole('table', { name: 'Category Overview' })).toBeVisible()
}

async function openBudgetFood(page: Page) {
  await openBudget(page)
  await page.getByRole('button', { name: 'Review Food' }).click()
  await expect(page.getByRole('table', { name: 'Transactions', exact: true })).toBeVisible()
  await page.mouse.move(600, 400)
}

async function openBalanceSheet(page: Page) {
  await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Dashboard' }).click()
  await page.getByRole('navigation', { name: 'Dashboard' }).getByRole('button', { name: 'Balance Sheet' }).click()
  await page.mouse.move(600, 400)
  await expect(page.getByRole('region', { name: 'Balance Sheet' })).toBeVisible()
}

const cashBars = (page: Page) => page.locator('section section')
  .filter({ has: page.getByRole('heading', { name: 'Cash at Bank Delta', exact: true }) })
  .getByRole('img', { name: /\d{4}:/ })

/** The balance line's points, in the card below the delta chart's (046). */
const cashPoints = (page: Page) => page.locator('section section')
  .filter({ has: page.getByRole('heading', { name: 'Cash at Bank', exact: true }) })
  .getByRole('img', { name: /\d{4}:/ })

/** The change badge and "vs" line of a month box (047). */
const monthChange = (page: Page, box: 'last' | 'prior') => page.getByTestId(`${box}-month-total`).getByTestId('month-change')

async function showCashLine(page: Page) {
  await openDashboard(page)
  await cashPoints(page).first().scrollIntoViewIfNeeded()
  // SC-002: all of the latest 12 months are in view.
  await expect(cashPoints(page).nth(11)).toBeInViewport({ ratio: 0.99 })
}

/** Scrolls the content panel until the schedule's row for `period` sits just below the sticky header. */
async function scrollScheduleTo(page: Page, period: number) {
  const table = timelineGroup(page).getByRole('table')
  await expect(table).toBeVisible()
  const row = table.locator(`tr[aria-rowindex="${period + 1}"]`)
  await table.evaluate((element, rowsAbove) => {
    const main = element.closest('main')!
    const list = element.parentElement!.getBoundingClientRect()
    const card = element.closest('section')!.getBoundingClientRect()
    // Where the list's top is once the card has stopped below the panel's padding (030).
    const stoppedListTop = main.getBoundingClientRect().top + parseFloat(getComputedStyle(main).paddingTop)
      + list.top - card.top
    // The header and every body row are 40 px tall.
    main.scrollTop += element.getBoundingClientRect().top - stoppedListTop + rowsAbove * 40
  }, period - 2)
  // Any part: at 320 px most of the row's width is off screen.
  await expect(row).toBeInViewport()
}

const states: StateDef[] = [
  {
    name: 'sign-in', manualDark: true, mock: { session: 'unauthorized' },
    reach: async (page) => { await expect(page.getByRole('heading', { name: 'Sign In' })).toBeVisible() },
  },
  {
    name: 'sign-in-errors', manualDark: true, mock: { session: 'unauthorized' },
    reach: async (page, mock) => {
      await page.getByLabel('Email').fill('person@example.com')
      await page.getByLabel('Password').fill('not-a-real-password')
      mock.failWrites = true
      await page.getByRole('button', { name: 'Sign In' }).click()
      await expect(page.getByRole('alert')).toBeVisible()
    },
  },
  {
    name: 'sign-in-field-focused', manualDark: true, mock: { session: 'unauthorized' },
    reach: async (page) => {
      await page.getByLabel('Email').focus()
      await expect(page.getByLabel('Email')).toBeFocused()
    },
  },
  {
    name: 'sign-in-field-filled', manualDark: true, mock: { session: 'unauthorized' },
    reach: async (page) => {
      await page.getByLabel('Email').fill('person@example.com')
      await page.getByRole('heading', { name: 'Sign In' }).click()
    },
  },
  {
    name: 'startup-loading', manualDark: true, mock: { session: 'hang' },
    reach: async (page) => { await expect(page.getByRole('status')).toContainText('Checking Your Session') },
  },
  {
    name: 'dashboard-loading', mock: { dashboard: 'hang' },
    reach: async (page) => {
      await openDashboard(page)
      await expect(page.getByRole('status')).toContainText('Loading dashboard')
    },
  },
  {
    name: 'dashboard-error', mock: { dashboard: 'error' },
    reach: async (page) => {
      await openDashboard(page)
      await expect(page.getByRole('button', { name: 'Retry' })).toBeVisible({ timeout: 15_000 })
    },
  },
  {
    name: 'dashboard-empty', mock: { dashboard: 'empty' },
    reach: async (page) => {
      await openDashboard(page)
      await expect(page.getByText('There are no accounts to chart yet.')).toHaveCount(2)
      await expect(page.getByText('There are no accounts to chart yet.').last()).toBeVisible()
          },
  },
  {
    name: 'dashboard-chart', mock: signedIn,
    reach: async (page) => {
      await openDashboard(page)
      await cashBars(page).first().scrollIntoViewIfNeeded()
      await expect(cashBars(page).first()).toBeInViewport()
      // SC-003: all of the latest 12 months are in view.
      await expect(cashBars(page).nth(11)).toBeInViewport({ ratio: 0.99 })
      // 047: the latest month is flat (amber) and the one before is down (red).
      await expect(monthChange(page, 'last')).toContainText('No change $0.00')
      await expect(monthChange(page, 'prior')).toContainText('Decrease −$1,250.00')
      // 051: each card's "As of" subtitle, checked for contrast in both themes.
      const subtitles = page.locator('section section h2 + p')
      await expect(subtitles).toHaveCount(2)
      for (const subtitle of await subtitles.all()) await expect(subtitle).toHaveText(/^As of \d{1,2} [A-Z][a-z]{2} \d{4}$/)
    },
  },
  {
    name: 'dashboard-large', mock: { dashboard: 'large' },
    reach: async (page) => {
      await openDashboard(page)
      // 047: the latest month is down (red) and the one before is up (green).
      await expect(monthChange(page, 'last')).toContainText('Decrease −$1,250,000.00')
      await expect(monthChange(page, 'prior')).toContainText('Increase +$100,000.00')
      // SC-003: long amounts do not push any of the latest 12 months out of view.
      await cashBars(page).first().scrollIntoViewIfNeeded()
      await expect(cashBars(page).first()).toBeInViewport()
      await expect(cashBars(page).nth(11)).toBeInViewport({ ratio: 0.99 })
    },
  },
  // 064: seven assets, so the ring ends with an "Other" segment.
  {
    name: 'balance-sheet', mock: signedIn,
    reach: async (page) => {
      await openBalanceSheet(page)
      await expect(page.getByRole('heading', { level: 2, name: 'Asset Allocation' })).toBeVisible()
      await expect(page.getByRole('list', { name: 'Asset Allocation Legend' })).toContainText('Other')
    },
  },
  // 065: a clickable row hovered, and its button focused from the keyboard.
  {
    name: 'balance-sheet-row-hover', mock: signedIn,
    reach: async (page) => {
      await openBalanceSheet(page)
      const row = page.getByTestId('balance-assets').getByRole('row', { name: /Property/ })
      await row.hover()
      await expect(row).toHaveCSS('cursor', 'pointer')
      // Tinted like a navigation tab: the cells carry the tint, rounded at the row's ends.
      await expect(row.locator('td').first()).not.toHaveCSS('background-color', 'rgba(0, 0, 0, 0)')
      await expect(row.locator('td').first()).toHaveCSS('border-top-left-radius', /^[1-9]/)
      await expect(row.locator('td').last()).toHaveCSS('border-top-right-radius', /^[1-9]/)
    },
  },
  {
    name: 'balance-sheet-row-focus', mock: signedIn,
    reach: async (page) => {
      await openBalanceSheet(page)
      const button = page.getByTestId('balance-assets').getByRole('button', { name: 'Property' })
      await button.focus()
      await page.keyboard.press('Shift+Tab')
      await page.keyboard.press('Tab')
      await expect(button).toBeFocused()
      await expect(button).toHaveCSS('outline-style', 'solid')
    },
  },
  // 067: the Dashboard tab strip, each tab current in turn and keyboard focus on a tab.
  {
    name: 'dashboard-tabs-cash-at-bank', mock: signedIn,
    reach: async (page) => {
      const tabs = page.getByRole('navigation', { name: 'Dashboard' })
      await tabs.getByRole('button', { name: 'Cash at Bank' }).click()
      await expect(tabs.getByRole('button', { name: 'Cash at Bank' })).toHaveAttribute('aria-current', 'true')
      await page.mouse.move(600, 400)
    },
  },
  {
    name: 'dashboard-tabs-balance-sheet', mock: signedIn,
    reach: async (page) => {
      await openBalanceSheet(page)
      await expect(page.getByRole('navigation', { name: 'Dashboard' }).getByRole('button', { name: 'Balance Sheet' })).toHaveAttribute('aria-current', 'true')
    },
  },
  {
    name: 'dashboard-tabs-properties', mock: { properties: 'ok' },
    reach: async (page) => {
      await openProperties(page)
      await expect(page.getByRole('navigation', { name: 'Dashboard' }).getByRole('button', { name: 'Properties' })).toHaveAttribute('aria-current', 'true')
      await expect(page.getByRole('heading', { name: 'Rental Unit', exact: true })).toBeVisible()
    },
  },
  {
    name: 'dashboard-tabs-focus', mock: signedIn,
    reach: async (page) => {
      const tab = page.getByRole('navigation', { name: 'Dashboard' }).getByRole('button', { name: 'Balance Sheet' })
      await tab.focus()
      await page.keyboard.press('Shift+Tab')
      await page.keyboard.press('Tab')
      await expect(tab).toBeFocused()
      await expect(tab).toHaveCSS('outline-style', 'solid')
    },
  },
  // 066: the Net Position Trend's panel open over its newest month.
  {
    name: 'balance-sheet-trend-hover', mock: signedIn,
    reach: async (page) => {
      await openBalanceSheet(page)
      await page.getByTestId('net-position-trend').locator('[data-part="month"]').first().hover()
      const panel = page.getByRole('tooltip')
      await expect(panel).toContainText('Total Assets')
      await expect(panel).toContainText('Total Liabilities')
      await expect(panel).toContainText('Net Position')
    },
  },
  {
    name: 'balance-sheet-loading', mock: { balanceSheet: 'hang' },
    reach: async (page) => {
      await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Dashboard' }).click()
      await page.getByRole('navigation', { name: 'Dashboard' }).getByRole('button', { name: 'Balance Sheet' }).click()
      await page.mouse.move(600, 40)
      await expect(page.getByRole('status')).toContainText('Loading Balance Sheet')
    },
  },
  {
    name: 'balance-sheet-error', mock: { balanceSheet: 'error' },
    reach: async (page) => {
      await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Dashboard' }).click()
      await page.getByRole('navigation', { name: 'Dashboard' }).getByRole('button', { name: 'Balance Sheet' }).click()
      await page.mouse.move(600, 40)
      await expect(page.getByRole('alert')).toContainText('Unable to load the Balance Sheet')
    },
  },
  {
    name: 'balance-sheet-empty', mock: { balanceSheet: 'empty' },
    reach: async (page) => {
      await openBalanceSheet(page)
      await expect(page.getByText('Add an account or an asset to see it here.')).toBeVisible()
      await expect(page.getByText('There are no liabilities at this month end.')).toBeVisible()
      await expect(page.getByText('There are no assets with value to show.')).toBeVisible()
    },
  },
  {
    name: 'dashboard-line', mock: signedIn,
    reach: async (page) => { await showCashLine(page) },
  },
  {
    name: 'dashboard-line-hover', mock: signedIn,
    reach: async (page) => {
      await showCashLine(page)
      await cashPoints(page).first().hover()
      await expect(page.getByRole('tooltip')).toBeVisible()
    },
  },
  {
    name: 'dashboard-line-large', mock: { dashboard: 'large' },
    reach: async (page) => {
      await showCashLine(page)
      await cashPoints(page).nth(1).hover()
      await expect(page.getByRole('tooltip')).toContainText('$98,765,432.10')
    },
  },
  {
    name: 'dashboard-properties-loading', mock: { properties: 'hang' },
    reach: async (page) => {
      await openProperties(page)
      await expect(page.getByRole('status')).toContainText('Loading properties')
    },
  },
  {
    name: 'dashboard-properties-error', mock: { properties: 'error' },
    reach: async (page) => {
      await openProperties(page)
      await expect(page.getByRole('button', { name: 'Retry' })).toBeVisible({ timeout: 15_000 })
      await expect(page.getByRole('alert')).toContainText('Unable to load the properties')
    },
  },
  {
    name: 'dashboard-properties-empty', mock: { properties: 'empty' },
    reach: async (page) => {
      await openProperties(page)
      await expect(page.getByText('There are no properties to show yet.')).toBeVisible()
    },
  },
  {
    name: 'dashboard-properties', mock: { properties: 'ok' },
    reach: async (page) => {
      await openProperties(page)
      await expect(page.getByRole('heading', { name: 'Rental Unit', exact: true })).toBeVisible()
      // 061: every asset has its sections; one without a valuation says so and has no badge.
      await expect(page.getByTestId('asset-cash-invested')).toHaveCount(2)
      await expect(page.getByTestId('asset-badge')).toHaveCount(1)
      await expect(page.getByTestId('asset-better-off').first()).toContainText('+$299,543')
      await expect(page.getByTestId('asset-better-off').nth(1)).toContainText('No valuation yet.')
      await expect(page.getByTestId('asset-ownership').nth(1)).toContainText('No valuation yet.')
      await expect(page.getByText("No transactions match this asset's income or expense accounts yet.")).toBeVisible()
    },
  },
  {
    name: 'dashboard-properties-hover', mock: { properties: 'ok' },
    reach: async (page) => {
      await openProperties(page)
      const points = assetPoints(page)
      await points.first().scrollIntoViewIfNeeded()
      await points.first().hover()
      await expect(page.getByRole('tooltip')).toContainText('Cash Invested')
      await expect(page.getByRole('tooltip')).toContainText('Income')
      await expect(page.getByRole('tooltip')).toContainText('Expense')
    },
  },
  {
    name: 'dashboard-properties-focus', mock: { properties: 'ok' },
    reach: async (page) => {
      await openProperties(page)
      const points = assetPoints(page)
      await points.first().scrollIntoViewIfNeeded()
      await points.first().focus()
      await expect(page.getByRole('tooltip')).toBeVisible()
      await expect(points.first()).toHaveAttribute('aria-describedby', /.+/)
    },
  },
  {
    name: 'dashboard-properties-info', mock: { properties: 'ok' },
    reach: async (page) => {
      await openProperties(page)
      // The tooltip opens for keyboard focus, so the icon is reached with Tab.
      await page.getByRole('button', { name: 'About Total Cash Invested' }).first().focus()
      await page.keyboard.press('Tab')
      await expect(timelineTooltip(page)).toHaveText('The valuation less the debt less the total cash invested.')
    },
  },
  {
    name: 'accounts', mock: signedIn,
    reach: async (page) => { await expect(page.getByRole('heading', { name: 'Your Accounts' })).toBeVisible() },
  },
  {
    name: 'accounts-field-errors', mock: signedIn,
    reach: async (page) => {
      await page.getByRole('button', { name: 'Add Account' }).click()
      await expect(page.getByText('Enter an account description')).toBeVisible()
      await expect(page.getByLabel('Account Description')).toBeFocused()
    },
  },
  {
    name: 'sign-in-validation-errors', manualDark: true, mock: { session: 'unauthorized' },
    reach: async (page) => {
      await page.getByRole('button', { name: 'Sign In' }).click()
      await expect(page.getByText('Enter your password')).toBeVisible()
      await expect(page.getByLabel('Email')).toBeFocused()
    },
  },
  {
    name: 'sign-up-field-errors', manualDark: true, mock: { session: 'unauthorized' },
    reach: async (page) => {
      await page.getByRole('button', { name: 'New Here? Create an Account' }).click()
      await page.getByRole('button', { name: 'Create Account', exact: true }).click()
      await expect(page.getByText(/^Enter a valid email address/)).toBeVisible()
      await expect(page.getByLabel('Email')).toBeFocused()
    },
  },
  {
    name: 'categories-field-errors', mock: signedIn,
    reach: async (page) => {
      await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Categories' }).click()
      await page.getByRole('button', { name: 'Rename Groceries' }).click()
      await page.getByLabel('New name for Groceries').fill(' ')
      await page.getByRole('button', { name: 'Save' }).click()
      await page.getByRole('button', { name: 'Add', exact: true }).click()
      await expect(page.getByText('Enter a name of 1 to 100 characters')).toHaveCount(2)
      await page.mouse.move(600, 400)
    },
  },
  {
    name: 'import-file-too-large', mock: { ...signedIn, maxFileSizeBytes: 10 },
    reach: async (page) => {
      await openImportScreen(page)
      await page.locator('#csv-file').setInputFiles(csv)
      await expect(page.getByRole('alert')).toContainText('Choose a file of up to 0.0097 KB')
    },
  },
  {
    name: 'import-content-error', mock: signedIn,
    reach: async (page) => {
      await openImportScreen(page)
      await page.locator('#csv-file').setInputFiles({
        ...csv,
        buffer: Buffer.from('Date,Description,Amount\n31/02/2025,Market,10.00'),
      })
      await page.getByLabel('CSV File Configuration', { exact: true }).selectOption(userConfiguration.id)
      await page.getByRole('button', { name: 'Review Import' }).click()
      await expect(page.locator('#csv-file-error'))
        .toContainText('A transaction date does not match the selected date format.')
    },
  },
  {
    name: 'accounts-create-errors', mock: signedIn,
    reach: async (page, mock) => {
      await page.getByLabel('Account Description').fill('Savings')
      mock.failWrites = true
      await page.getByRole('button', { name: 'Add Account' }).click()
      await expect(page.getByRole('alert')).toBeVisible()
    },
  },
  {
    name: 'nav-expanded', mock: signedIn,
    reach: async (page) => {
      await expect(page.getByRole('heading', { name: 'Your Accounts' })).toBeVisible()
      // The rail expands on mouse hover (keyboard focus no longer expands it; see layout-navigation.md).
      await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Accounts' }).hover()
      await expect(page.getByRole('navigation', { name: 'Primary' }).getByText('Categories')).toBeVisible()
    },
  },
  {
    name: 'account-details', mock: signedIn,
    reach: async (page) => { await openAccountDetails(page) },
  },
  {
    name: 'account-details-errors', mock: signedIn,
    reach: async (page, mock) => {
      await openAccountDetails(page)
      await page.getByLabel('Account Description').fill('Renamed account')
      mock.failWrites = true
      await saveAccount(page).click()
      await expect(page.getByRole('alert')).toBeVisible()
    },
  },
  {
    name: 'account-details-no-available-balances', mock: { ...signedIn, availableBalances: 'empty' },
    reach: async (page) => {
      await openAccountPage(page)
      await expect(page.getByText('Save an available balance to see it here.')).toBeVisible()
    },
  },
  {
    name: 'account-details-available-balances-failed', mock: { ...signedIn, availableBalances: 'error' },
    reach: async (page) => {
      await openAccountPage(page)
      // The query retries before it reports the failure.
      await expect(page.getByRole('alert')).toContainText('load the available balances', { timeout: 15_000 })
      await expect(page.getByRole('button', { name: 'Retry' })).toBeVisible()
    },
  },
  {
    name: 'account-details-available-balance-errors', mock: signedIn,
    reach: async (page) => {
      await openAccountDetails(page)
      await page.getByLabel('Account Description').fill(' ')
      await balanceAmount(page).fill('-')
      await saveAccount(page).click()
      await expect(balanceForm(page).getByText('Enter an account description')).toBeVisible()
      await expect(balanceForm(page).getByText('Enter a valid date')).toBeVisible()
      await expect(balanceForm(page).getByText('Enter an amount', { exact: true })).toBeVisible()
    },
  },
  {
    name: 'account-details-available-balance-save-failed', mock: signedIn,
    reach: async (page, mock) => {
      await openAccountDetails(page)
      await balanceForm(page).getByLabel('Available Balance Date').fill('2024-03-01')
      await balanceAmount(page).fill('-1250.5')
      mock.failWrites = true
      await saveAccount(page).click()
      await expect(balanceForm(page).getByRole('alert')).toBeVisible()
    },
  },
  {
    name: 'delete-available-balance-dialog', mock: signedIn,
    reach: async (page) => {
      await openAccountDetails(page)
      await page.getByRole('button', { name: /^Delete available balance / }).first().click()
      await expect(page.getByRole('alertdialog', { name: 'Delete Available Balance' })).toBeVisible()
    },
  },
  {
    name: 'delete-account-dialog', mock: signedIn,
    reach: async (page) => {
      await openAccountDetails(page)
      await page.getByRole('button', { name: 'Delete Account' }).click()
      await expect(page.getByRole('alertdialog', { name: 'Delete Account' })).toBeVisible()
    },
  },
  {
    name: 'delete-transaction-dialog', mock: signedIn,
    reach: async (page) => {
      await openAccountDetails(page)
      await page.getByRole('button', { name: /^Delete Card purchase 1 / }).click()
      await expect(page.getByRole('alertdialog')).toBeVisible()
    },
  },
  {
    name: 'import-configuration-disabled', mock: { ...signedIn, rememberedConfiguration: true },
    reach: async (page) => {
      await openImportScreen(page)
      await expect(page.getByLabel('Configuration Name')).toHaveValue(userConfiguration.name)
      await expect(page.getByLabel('Configuration Name')).toBeDisabled()
      await expect(configurationPicker(page)).toBeDisabled()
      await expect(page.getByRole('button', { name: 'Review Import', exact: true })).toBeDisabled()
    },
  },
  {
    name: 'import-configuration-blank', mock: signedIn,
    reach: async (page) => {
      await openImportWithFile(page)
      await expect(page.getByLabel('Configuration Name')).toHaveValue('')
      await expect(saveAndReview(page)).toBeDisabled()
    },
  },
  {
    name: 'import-configuration-filled', mock: { ...signedIn, rememberedConfiguration: true },
    reach: async (page) => {
      await openImportWithFile(page)
      await expect(configurationPicker(page)).toHaveValue(userConfiguration.id)
      await expect(page.getByText('Your Configuration', { exact: true })).toBeVisible()
      await expect(page.getByRole('button', { name: 'Delete Configuration' })).toBeEnabled()
      await expect(page.getByRole('button', { name: 'Review Import', exact: true })).toBeEnabled()
    },
  },
  {
    name: 'import-configuration-changed', mock: { ...signedIn, rememberedConfiguration: true },
    reach: async (page) => {
      await openImportWithFile(page)
      await page.getByLabel('Configuration Name').fill('Everyday Bank Savings')
      await page.getByLabel('Incoming Transactions Use').selectOption('Negative')
      await expect(saveAndReview(page)).toBeEnabled()
    },
  },
  {
    name: 'import-configuration-mismatch', mock: signedIn,
    reach: async (page) => {
      await openImportWithFile(page)
      await configurationPicker(page).selectOption(systemConfiguration.id)
      await expect(page.getByText('System Configuration', { exact: true })).toBeVisible()
      await expect(page.getByRole('alert')).toContainText('does not match this file')
    },
  },
  {
    name: 'import-configuration-field-errors', mock: signedIn,
    reach: async (page) => {
      await openImportWithFile(page)
      await fillConfiguration(page, systemConfiguration.name)
      await page.getByLabel('Description Column').selectOption('0')
      await saveAndReview(page).click()
      await expect(page.getByLabel('Configuration Name')).toBeFocused()
      await expect(page.getByText('A configuration with this name already exists. Enter a different name.'))
        .toBeVisible()
      await expect(page.getByText('Each column can be used only once.')).toBeVisible()
    },
  },
  {
    name: 'import-configuration-unreadable-date', mock: signedIn,
    reach: async (page) => {
      await openImportWithFile(page)
      await page.getByLabel('Transaction Date Column').selectOption('1')
      await expect(page.getByText('Row 2 fits no date format.', { exact: false })).toBeVisible()
    },
  },
  {
    name: 'import-configuration-save-failed', mock: signedIn,
    reach: async (page, mock) => {
      await openImportWithFile(page)
      await fillConfiguration(page)
      mock.failWrites = true
      await saveAndReview(page).click()
      await expect(page.getByRole('alert')).toBeVisible()
    },
  },
  {
    name: 'import-configuration-delete-dialog', mock: { ...signedIn, rememberedConfiguration: true },
    reach: async (page) => {
      await openImportWithFile(page)
      await page.getByRole('button', { name: 'Delete Configuration' }).click()
      await expect(page.getByRole('alertdialog', { name: 'Delete CSV File Configuration' })).toBeVisible()
    },
  },
  {
    name: 'import-review', mock: signedIn,
    reach: async (page) => {
      await openImportReview(page)
      await expect(page.getByText('Possible Duplicate', { exact: true })).toBeVisible()
      await expect(page.getByRole('row', { name: /Fuel AUTH HOLD.*Will Not Be Imported/ })).toBeVisible()
      await expect(page.getByText('2 transactions will be imported into this account.')).toBeVisible()
      await expect(page.getByRole('checkbox')).toBeVisible()
    },
  },
  {
    name: 'import-ended-dialog', mock: signedIn,
    reach: async (page, mock) => {
      await openImportReview(page)
      mock.ended = true
      await page.evaluate(() => window.dispatchEvent(new Event('focus')))
      await expect(page.getByRole('dialog', { name: 'Import Ended' })).toBeVisible({ timeout: 10_000 })
    },
  },
  {
    name: 'categories', mock: signedIn,
    reach: async (page) => {
      await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Categories' }).click()
      await expect(page.getByRole('group', { name: 'Groups and categories' })).toBeVisible()
      await page.mouse.move(600, 400)
    },
  },
  {
    name: 'categories-errors', mock: signedIn,
    reach: async (page, mock) => {
      await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Categories' }).click()
      await page.mouse.move(600, 400)
      await page.getByLabel('Name', { exact: true }).fill('Utilities')
      mock.failWrites = true
      await page.getByRole('button', { name: 'Add', exact: true }).click()
      await expect(page.getByRole('alert')).toBeVisible()
      await page.mouse.move(600, 400)
    },
  },
  {
    name: 'delete-category-panel', mock: signedIn,
    reach: async (page) => {
      await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Categories' }).click()
      await page.mouse.move(600, 400)
      await page.getByRole('button', { name: 'Delete Groceries' }).click()
      await expect(page.getByRole('alertdialog')).toContainText('This will permanently delete Groceries')
      await page.mouse.move(600, 400)
    },
  },
  {
    name: 'mortgages-loading', mock: { ...signedIn, mortgages: 'hang' },
    reach: async (page) => {
      await openMortgages(page)
      await expect(page.getByRole('status')).toContainText('Loading...')
    },
  },
  {
    name: 'mortgages-failed', mock: { ...signedIn, mortgages: 'error' },
    reach: async (page) => {
      await openMortgages(page)
      await expect(page.getByRole('alert')).toContainText('load your mortgages')
      await expect(page.getByRole('button', { name: 'Retry' })).toBeVisible()
    },
  },
  {
    name: 'mortgages-empty', mock: { ...signedIn, mortgages: 'empty' },
    reach: async (page) => {
      await openMortgages(page)
      await expect(page.getByText(/Set up a mortgage on an account/)).toHaveCount(1)
    },
  },
  {
    name: 'mortgages-loaded', mock: signedIn,
    reach: async (page) => {
      await openMortgages(page)
      await expect(timelineGroup(page).getByRole('img', { name: /balance over time/i })).toBeVisible()
    },
  },
  {
    name: 'mortgages-two-cards', mock: { ...signedIn, mortgages: 'two' },
    reach: async (page) => {
      await openMortgages(page)
      await expect(timelineGroup(page)).toHaveCount(2)
    },
  },
  {
    name: 'account-mortgage-details', mock: signedIn,
    reach: async (page) => { await openAccountMortgage(page) },
  },
  {
    name: 'account-mortgage-empty', mock: { ...signedIn, mortgages: 'empty' },
    reach: async (page) => { await openAccountMortgage(page) },
  },
  {
    name: 'account-mortgage-field-errors', mock: signedIn,
    reach: async (page) => {
      await openAccountMortgage(page)
      await page.getByLabel('Duration').fill('0')
      await mortgageForm(page).getByRole('button', { name: 'Save', exact: true }).click()
      await expect(mortgageForm(page).getByRole('alert')).toBeVisible()
      await page.mouse.move(600, 400)
    },
  },
  {
    name: 'account-mortgage-rate-dialog', mock: signedIn,
    reach: async (page) => {
      await openAccountMortgage(page)
      await openRateDialog(page)
    },
  },
  {
    name: 'account-mortgage-rate-dialog-60', mock: { ...signedIn, mortgages: 'rates' },
    reach: async (page) => {
      await openAccountMortgage(page)
      await openRateDialog(page)
    },
  },
  {
    name: 'account-mortgage-rate-dialog-errors', mock: signedIn,
    reach: async (page) => {
      await openAccountMortgage(page)
      await openRateDialog(page)
      await rateDialog(page).getByLabel('New Interest Rate').fill('100.5')
      await rateDialog(page).getByLabel('Effective Date').fill('2005-06-01')
      await rateDialog(page).getByRole('button', { name: 'Add', exact: true }).click()
      await expect(rateDialog(page).getByText('Enter an interest rate from 0 to 100')).toBeVisible()
    },
  },
  {
    name: 'account-mortgage-discard-dialog', mock: signedIn,
    reach: async (page) => {
      await openAccountMortgage(page)
      await page.getByLabel('Duration').fill('240')
      await page.getByRole('button', { name: 'Back to Accounts' }).click()
      await expect(page.getByRole('dialog', { name: 'Discard Unsaved Changes?' })).toBeVisible()
    },
  },
  {
    name: 'account-mortgage-saved-toast', mock: { ...signedIn, mortgages: 'empty' },
    reach: async (page) => {
      await openAccountMortgage(page)
      await fillNewMortgage(page)
      await mortgageForm(page).getByRole('button', { name: 'Save', exact: true }).click()
      await expect(page.getByRole('status').filter({ hasText: 'Mortgage saved' })).toBeVisible()
    },
  },
  {
    name: 'mortgages-timeline-burndown', mock: signedIn,
    reach: async (page) => {
      await openMortgages(page)
      await expect(timelineGroup(page).getByRole('img', { name: /balance over time/i })).toBeVisible()
      // 023: the Bank Schedule line is plotted.
      await expect(timelineGroup(page).locator('path[data-series="schedule"][data-part="line"]')).toBeVisible()
    },
  },
  {
    name: 'mortgages-burndown-actual', mock: { ...signedIn, actualBalances: true },
    reach: async (page) => {
      await openMortgages(page)
      const chart = timelineGroup(page).getByRole('img', { name: /Actual Balance/ })
      await expect(chart).toBeVisible()
      await expect(chart.locator('path[data-series="actual"][data-part="line"]')).toBeVisible()
    },
  },
  {
    name: 'mortgages-burndown-forecast', mock: { ...signedIn, actualBalances: true, forecast: true },
    reach: async (page) => {
      await openMortgages(page)
      const chart = timelineGroup(page).getByRole('img', { name: /Forecast Balance/ })
      await expect(chart).toBeVisible()
      await expect(chart.locator('path[data-series="forecast"][data-part="line"]')).toBeVisible()
    },
  },
  {
    // 043: a forecast that does not reach $0 within the schedule.
    name: 'mortgages-burndown-behind', mock: { ...signedIn, actualBalances: true, behind: true },
    reach: async (page) => {
      await openMortgages(page)
      const chart = timelineGroup(page).getByRole('img', { name: /Forecast Balance/ })
      await expect(chart).toBeVisible()
      await expect(chart.locator('path[data-series="forecast"][data-part="line"]')).toBeVisible()
    },
  },
  {
    name: 'mortgages-schedule-forecast',
    mock: { ...signedIn, loanPayoffTimeline: 'Schedule', actualBalances: true, forecast: true },
    reach: async (page) => {
      await openMortgages(page)
      await expect(timelineGroup(page).getByRole('columnheader', { name: 'Forecast Balance' })).toBeVisible()
      await scrollScheduleTo(page, 121)
    },
  },
  {
    name: 'mortgages-timeline-schedule', mock: { ...signedIn, loanPayoffTimeline: 'Schedule' },
    reach: async (page) => {
      await openMortgages(page)
      await expect(timelineGroup(page).getByRole('table')).toBeVisible()
    },
  },
  {
    name: 'mortgages-timeline-tooltip-hover', mock: signedIn,
    reach: async (page) => {
      await openMortgages(page)
      await page.getByRole('button', { name: 'Show Amortization Schedule' }).hover()
      await expect(timelineTooltip(page)).toBeVisible()
    },
  },
  {
    name: 'mortgages-timeline-tooltip-focus', mock: { ...signedIn, loanPayoffTimeline: 'Schedule' },
    reach: async (page) => {
      await openMortgages(page)
      const button = page.getByRole('button', { name: 'Show Burndown Chart' })
      await button.focus()
      await page.keyboard.press('Shift+Tab')
      await page.keyboard.press('Tab')
      await expect(button).toBeFocused()
      await expect(timelineTooltip(page)).toBeVisible()
    },
  },
  {
    name: 'assets', mock: signedIn,
    reach: async (page) => { await openAssets(page) },
  },
  {
    name: 'assets-savings-only', mock: { ...signedIn, savingsOnly: true },
    reach: async (page) => {
      await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Assets' }).click()
      await page.mouse.move(600, 400)
      await expect(page.getByRole('row', { name: /^Total / })).toBeVisible()
    },
  },
  {
    name: 'budget-overview', mock: signedIn,
    reach: async (page) => { await openBudget(page) },
  },
  {
    name: 'budget-detail', mock: signedIn,
    reach: async (page) => { await openBudgetFood(page) },
  },
  {
    name: 'budget-unallocated', mock: signedIn,
    reach: async (page) => {
      await openBudget(page)
      await page.getByRole('button', { name: 'Review Unallocated' }).click()
      await expect(page.getByRole('table', { name: 'Transactions', exact: true })).toBeVisible()
      await page.mouse.move(600, 400)
    },
  },
  {
    name: 'budget-row-hover', mock: signedIn,
    reach: async (page) => {
      await openBudget(page)
      await page.getByRole('row', { name: /Food/ }).hover()
    },
  },
  {
    name: 'budget-note-add', mock: signedIn,
    reach: async (page) => {
      await openBudgetFood(page)
      await page.getByRole('button', { name: /^Edit Note for Card purchase 1 at/ }).click()
      await page.getByRole('radio', { name: 'This Description' }).click()
      await expect(page.getByRole('dialog', { name: 'Add Note' })).toBeVisible()
    },
  },
  {
    name: 'budget-note-edit-error', mock: signedIn,
    reach: async (page) => {
      await openBudgetFood(page)
      await page.getByRole('button', { name: /^Edit Note:/ }).first().click()
      await page.getByRole('textbox', { name: 'Note' }).fill('a'.repeat(501))
      await page.getByRole('button', { name: 'Save' }).click()
      await expect(page.getByText('Enter a note of up to 500 characters.')).toBeVisible()
      // Off Save, so the checks see the button at rest, as the other form states do.
      await page.mouse.move(1, 1)
    },
  },
  {
    name: 'budget-budget-edit', mock: signedIn,
    reach: async (page) => {
      await openBudgetFood(page)
      await page.getByRole('button', { name: 'Edit Budget' }).click()
      await page.getByLabel('Monthly Budget').fill('600')
    },
  },
  {
    name: 'budget-bulk-selection', mock: signedIn,
    reach: async (page) => {
      await openBudgetFood(page)
      await page.getByRole('checkbox', { name: /^Select Card purchase 1 at/ }).check()
      await page.getByRole('checkbox', { name: /^Select Card purchase 2 at/ }).check()
      await expect(page.getByText('2 Selected')).toBeVisible()
    },
  },
  {
    name: 'budget-picker', mock: signedIn,
    reach: async (page) => {
      await openBudgetFood(page)
      await page.getByRole('button', { name: /^Category For Card purchase 1 at/ }).click()
      await expect(page.getByRole('combobox', { name: 'Filter Categories' })).toBeVisible()
    },
  },
  {
    name: 'budget-bulk-picker', mock: signedIn,
    reach: async (page) => {
      await openBudgetFood(page)
      await page.getByRole('checkbox', { name: 'Select All Transactions' }).click()
      await page.getByRole('button', { name: /^Category For 8 Selected Transactions/ }).click()
      await expect(page.getByRole('combobox', { name: 'Filter Categories' })).toBeVisible()
    },
  },
  {
    name: 'budget-picker-error', mock: { ...signedIn, failWrites: true },
    reach: async (page) => {
      await openBudgetFood(page)
      await page.getByRole('button', { name: /^Category For Card purchase 1 at/ }).click()
      await page.getByRole('option', { name: 'Unallocated' }).click()
      await expect(page.getByRole('dialog').getByRole('alert')).toBeVisible()
    },
  },
  ...(['Waiting', 'Running', 'Cancelling'] as const).map((relearn): StateDef => ({
    name: `budget-relearn-${relearn.toLowerCase()}`, mock: { ...signedIn, relearn },
    reach: async (page) => {
      await openBudget(page)
      await expect(page.getByTestId('relearn-control')).toBeVisible()
      await page.mouse.move(600, 400)
    },
  })),
  {
    name: 'budget-loading', mock: { ...signedIn, budget: 'hang' },
    reach: async (page) => {
      await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Budget', exact: true }).click()
      await expect(page.getByRole('status')).toContainText('Loading Budget')
    },
  },
  {
    name: 'budget-error', mock: { ...signedIn, budget: 'error' },
    reach: async (page) => {
      await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Budget', exact: true }).click()
      await expect(page.getByRole('alert')).toContainText('Unable to load the Budget')
    },
  },
  ...pinnedLists.map((list): StateDef => ({
    name: `${list.name}-list-pinned`, mock: { ...signedIn, longLists: true },
    reach: async (page) => {
      await list.open(page)
      await scrollListToMiddle(page, list)
    },
  })),
  {
    name: 'assets-delete-dialog', mock: signedIn,
    reach: async (page) => {
      await openAssets(page)
      await page.getByRole('button', { name: 'Delete Car' }).click()
      await expect(page.getByRole('alertdialog')).toBeVisible()
    },
  },
  {
    name: 'asset-new-errors', mock: signedIn,
    reach: async (page) => {
      await openAssets(page)
      await page.getByRole('button', { name: 'Add Asset' }).click()
      await page.getByRole('button', { name: 'Save' }).click()
      await expect(page.getByText('Add at least one valuation')).toBeVisible()
    },
  },
  {
    name: 'asset-valuation-dialog-errors', mock: signedIn,
    reach: async (page) => {
      await openAsset(page)
      await page.getByRole('button', { name: 'Add Valuation' }).click()
      const dialog = page.getByRole('dialog', { name: 'Add Valuation' })
      await dialog.getByRole('button', { name: 'OK' }).click()
      await expect(dialog.getByText('Enter a value')).toBeVisible()
    },
  },
  {
    name: 'asset-edit', mock: signedIn,
    reach: async (page) => {
      await openAsset(page)
      await expect(page.getByLabel('Name', { exact: true })).toHaveValue(longAssetName)
    },
  },
  {
    // 056: several entries, chips, a refused description, the expense note and both lists' errors.
    name: 'asset-cash-flow-rules', mock: signedIn,
    reach: async (page) => {
      await openAsset(page)
      const add = page.getByRole('button', { name: 'Add Expense Account' })
      await expect(add).toBeEnabled()
      await add.click()
      await page.getByLabel('Expense Account 1', { exact: true }).selectOption(otherAccountId)
      await add.click()
      await page.getByRole('button', { name: 'Add Income Account' }).click()
      await page.getByLabel('Income Account 1', { exact: true }).selectOption(accountId)
      await page.getByRole('button', { name: 'Add Income Account' }).click()
      const entry = page.getByRole('textbox', { name: 'Income Description(s)' }).first()
      for (const text of ['Rent', 'Rental', longAssetName, 'rent']) {
        await entry.fill(text)
        await entry.press('Enter')
      }
      await expect(page.getByText('This description is already in the list')).toBeVisible()
      // 057: the same field under an expense entry, with its own refused description.
      const expense = page.getByRole('textbox', { name: 'Expense Description(s)' }).first()
      for (const text of ['Fuel', 'fuel']) {
        await expense.fill(text)
        await expense.press('Enter')
      }
      await expect(page.getByText('This description is already in the list')).toHaveCount(2)
      await page.getByRole('button', { name: 'Save', exact: true }).click()
      await expect(page.getByText('Choose an account or remove this entry')).toHaveCount(2)
    },
  },
  {
    // 056: both lists at five entries, with their disabled Add buttons and limit notes.
    name: 'asset-cash-flow-rules-limit', mock: signedIn,
    reach: async (page) => {
      await openAsset(page)
      for (const kind of ['Income', 'Expense']) {
        const add = page.getByRole('button', { name: `Add ${kind} Account` })
        await expect(add).toBeEnabled()
        for (let n = 0; n < 5; n += 1) await add.click()
        await expect(add).toBeDisabled()
      }
      await expect(page.getByText('You can link up to 5 expense accounts.')).toBeVisible()
    },
  },
  {
    name: 'asset-blocked', mock: { ...signedIn, asset: 'blocked' },
    reach: async (page) => {
      await openAsset(page)
      await expect(page.getByRole('button', { name: 'End Other Edit' })).toBeVisible()
    },
  },
  {
    name: 'asset-edit-ended', mock: { ...signedIn, asset: 'ended' },
    reach: async (page) => {
      await openAsset(page)
      await expect(page.getByRole('alertdialog', { name: 'Edit Ended' })).toBeVisible()
    },
  },
  {
    name: 'assets-persistent-toast', mock: { ...signedIn, asset: 'expiring' },
    reach: async (page) => {
      await showBothToastStacks(page)
      // Holding the pointer over the regular toast keeps it open while the checks run.
      await regularToasts(page).getByRole('status').hover()
    },
  },
  {
    name: 'import-limits', mock: signedIn,
    reach: async (page) => {
      await page.getByRole('button', { name: 'Import Limits' }).click()
      await expect(page.getByRole('heading', { name: 'Import Limits', level: 1 })).toBeVisible()
    },
  },
  {
    name: 'import-limits-errors', mock: signedIn,
    reach: async (page, mock) => {
      await page.getByRole('button', { name: 'Import Limits' }).click()
      // Focus first: the field swaps in its plain digits then, which would drop the selection `fill` makes.
      await page.getByLabel('Maximum Rows per Import').focus()
      await page.getByLabel('Maximum Rows per Import').fill('2000')
      mock.failWrites = true
      await page.getByRole('button', { name: 'Save Limits' }).click()
      await expect(page.getByRole('alert')).toBeVisible()
    },
  },
  {
    name: 'import-limits-field-errors', mock: signedIn,
    reach: async (page) => {
      await page.getByRole('button', { name: 'Import Limits' }).click()
      const rows = page.getByLabel('Maximum Rows per Import')
      const attempts = page.getByLabel('Maximum Attempts per User per Minute')
      await rows.focus()
      await rows.fill('')
      await attempts.focus()
      await attempts.fill('2147483648')
      await page.getByRole('button', { name: 'Save Limits' }).click()
      await expect(rows).toHaveAccessibleDescription('Enter a whole number of 1 or more')
      await expect(attempts).toHaveAccessibleDescription('Enter a whole number no larger than 2,147,483,647')
      await expect(rows).toBeFocused()
    },
  },
  {
    name: 'theme-selector-error', manualDark: true, mock: { themeLoadFails: true },
    reach: async (page) => {
      await expect(page.getByRole('alert')).toContainText('Your saved theme could not be loaded')
    },
  },
  {
    name: 'sign-up', manualDark: true, mock: { session: 'unauthorized' },
    reach: async (page) => {
      await page.getByRole('button', { name: 'New Here? Create an Account' }).click()
      await expect(page.getByLabel('Password')).toHaveAccessibleDescription(/at least 12 characters/)
    },
  },
  {
    name: 'session-error', manualDark: true, mock: { session: 'error' },
    reach: async (page) => {
      await expect(page.getByRole('alert')).toContainText('Unable to load your session')
      await expect(page.getByRole('button', { name: 'Try Again' })).toBeVisible()
    },
  },
]

const axeTags = ['wcag2a', 'wcag2aa', 'wcag21aa', 'wcag22aa']

/** Lets colour transitions (0.01ms under reduced motion) finish before computed styles are read. */
async function settle(page: Page) {
  await page.evaluate(() => document.fonts.ready.then(() => undefined))
  await page.evaluate(() => new Promise<void>((resolve) => {
    requestAnimationFrame(() => requestAnimationFrame(() => resolve()))
  }))
  // A dialog still fading in would be judged at part opacity, so wait for every animation that ends.
  await page.evaluate(() => Promise.all(document.getAnimations()
    .filter((animation) => animation.playState === 'running' && animation.effect?.getTiming().iterations !== Infinity)
    .map((animation) => animation.finished.then(() => undefined, () => undefined))).then(() => undefined))
  await page.waitForTimeout(50)
}

async function expectSurfaces(page: Page) {
  await expect.poll(() => page.evaluate(() => {
    const problems: string[] = []
    const resolve = (token: string) => {
      const probe = document.createElement('div')
      probe.style.backgroundColor = `rgb(var(--${token}))`
      document.body.appendChild(probe)
      const value = getComputedStyle(probe).backgroundColor
      probe.remove()
      return value
    }
    const hasZeroBorder = (element: Element) => {
      const style = getComputedStyle(element)
      return [style.borderTopWidth, style.borderRightWidth, style.borderBottomWidth, style.borderLeftWidth]
        .every((width) => width === '0px')
    }
    const rgb = (value: string) => (value.match(/\d+(\.\d+)?/g) ?? []).slice(0, 3).map(Number)
    const luminance = (value: string) => {
      const [r = 0, g = 0, b = 0] = rgb(value).map((channel) => {
        const v = channel / 255
        return v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4
      })
      return 0.2126 * r + 0.7152 * g + 0.0722 * b
    }

    const canvas = resolve('surface-canvas')
    const content = resolve('surface-content')
    const card = resolve('surface-card')

    const nav = document.querySelector('nav[aria-label="Primary"]')
    // The navigation sits on a canvas backing layer (its previous sibling); the nav element itself is transparent.
    const backing = nav?.previousElementSibling
    if (backing && getComputedStyle(backing).backgroundColor !== canvas) problems.push('nav is not canvas')
    const main = document.querySelector('main')
    if (!main) {
      problems.push('no main')
    } else {
      const style = getComputedStyle(main)
      if (style.backgroundColor !== content) problems.push(`main is ${style.backgroundColor}, not content`)
      if (style.borderTopLeftRadius !== '22px') problems.push(`main radius ${style.borderTopLeftRadius}`)
    }
    for (const element of document.querySelectorAll('nav[aria-label="Primary"], main, header')) {
      if (!hasZeroBorder(element)) problems.push(`${element.tagName.toLowerCase()} has a border`)
    }
    for (const element of document.querySelectorAll('[data-slot="card"]')) {
      const style = getComputedStyle(element)
      if (style.backgroundColor !== card) problems.push(`card is ${style.backgroundColor}, not card`)
      if (style.borderTopLeftRadius !== '16px') problems.push(`card radius ${style.borderTopLeftRadius}`)
      if (!hasZeroBorder(element)) problems.push('card has a border')
    }
    const current = nav?.querySelector('[aria-current="page"]')
    if (current) {
      // The selected item is a tint over the canvas, so judge its label against the blended tint.
      const style = getComputedStyle(current)
      const [tr = 0, tg = 0, tb = 0, ta = 1] = (style.backgroundColor.match(/[\d.]+/g) ?? []).map(Number)
      const [cr = 0, cg = 0, cb = 0] = rgb(canvas)
      const blended = `rgb(${tr * ta + cr * (1 - ta)}, ${tg * ta + cg * (1 - ta)}, ${tb * ta + cb * (1 - ta)})`
      const a = luminance(style.color)
      const b = luminance(blended)
      const ratio = (Math.max(a, b) + 0.05) / (Math.min(a, b) + 0.05)
      if (ratio < 3) problems.push(`current nav item contrast ${ratio.toFixed(2)}`)
    }
    return problems
  }), { timeout: 3000 }).toEqual([])
}

async function expectNoHorizontalScroll(page: Page) {
  const overflow = await page.evaluate(
    () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
  )
  expect(overflow).toBeLessThanOrEqual(0)
}

async function expectFocusRings(page: Page) {
  await page.evaluate(() => (document.activeElement as HTMLElement | null)?.blur())
  const problems: string[] = []
  const seen = new Set<string>()
  for (let step = 0; step < 60; step += 1) {
    await page.keyboard.press('Tab')
    const info = await page.evaluate(() => {
      const element = document.activeElement
      if (!element || element === document.body) return null
      if (element.hasAttribute('data-base-ui-focus-guard') || element.closest('[data-base-ui-focus-guard]')) return { skip: true, marker: '', already: false, label: '', outlineStyle: '', outlineWidth: 0 }
      const style = getComputedStyle(element)
      const marker = element.getAttribute('data-sweep') ?? `sweep-${Math.random().toString(36).slice(2)}`
      const already = element.hasAttribute('data-sweep')
      element.setAttribute('data-sweep', marker)
      const label = `${element.tagName.toLowerCase()}${element.id ? `#${element.id}` : ''} ${(element.getAttribute('aria-label') ?? element.textContent ?? '').trim().slice(0, 30)}`
      return {
        marker, already, label, skip: false,
        outlineStyle: style.outlineStyle, outlineWidth: parseFloat(style.outlineWidth),
      }
    })
    if (!info) continue
    if (info.skip) continue
    if (info.already || seen.has(info.marker)) break
    seen.add(info.marker)
    if (info.outlineStyle === 'none' || info.outlineWidth < 2) {
      problems.push(`${info.label}: outline ${info.outlineStyle} ${info.outlineWidth}px`)
    }
  }
  expect(problems).toEqual([])
}

async function expectNoPureBlackOrWhite(page: Page) {
  const offenders = await page.evaluate(() => {
    const found: string[] = []
    for (const element of document.querySelectorAll('body, body *')) {
      const style = getComputedStyle(element)
      if (style.backgroundColor === 'rgb(0, 0, 0)') found.push(`${element.tagName} background`)
      if (style.color === 'rgb(255, 255, 255)') found.push(`${element.tagName} text`)
    }
    return found.slice(0, 10)
  })
  expect(offenders).toEqual([])
}

type Violations = Awaited<ReturnType<AxeBuilder['analyze']>>['violations']

/**
 * Axe judges a row scrolled out of its list against whatever is drawn at that place, such as the notice
 * above the import review (031). That row is clipped and cannot be seen, so its contrast is not judged.
 */
async function withoutClippedRows(page: Page, violations: Violations): Promise<Violations> {
  const kept: Violations = []
  for (const violation of violations) {
    if (violation.id !== 'color-contrast' && violation.id !== 'target-size') {
      kept.push(violation)
      continue
    }
    const nodes: typeof violation.nodes = []
    for (const node of violation.nodes) {
      const clipped = await page.locator(String(node.target[0])).evaluate((element, rule) => {
        const region = element.closest('tbody')?.closest('[role="region"]')
        if (!region) return false
        const list = region.getBoundingClientRect()
        const box = element.getBoundingClientRect()
        if (rule === 'color-contrast') return box.bottom <= list.top || box.top >= list.bottom
        // A control the list's edge or held header cuts through is full size once scrolled to.
        const top = region.querySelector('thead')?.getBoundingClientRect().bottom ?? list.top
        return box.top < top || box.bottom > list.bottom
      }, violation.id)
      if (!clipped) nodes.push(node)
    }
    if (nodes.length > 0) kept.push({ ...violation, nodes })
  }
  return kept
}

async function runChecks(page: Page, name: string, theme: Theme) {
  await settle(page)
  await expectSurfaces(page)
  const results = await new AxeBuilder({ page }).withTags(axeTags).analyze()
  const violations = await withoutClippedRows(page, results.violations)
  expect(violations, JSON.stringify(violations.map((v) => ({ id: v.id, nodes: v.nodes.map((n) => n.target) })))).toEqual([])
  await expectNoHorizontalScroll(page)
  if (theme === 'Dark') await expectNoPureBlackOrWhite(page)
  if (process.env.STYLE_SCREENSHOTS === '1') {
    await expect(page).toHaveScreenshot(`${name}-${theme}.png`, { fullPage: true, mask: [page.locator('.animate-spin')] })
  }
  await expectFocusRings(page)
}

async function reachState(page: Page, state: StateDef, theme: Theme) {
  const mock = await mockApi(page, { ...state.mock, theme })
  await page.goto('/')
  // Dashboard is the landing page (046): other signed-in states start from Accounts.
  if ((state.mock?.session ?? 'ok') === 'ok' && !state.name.startsWith('dashboard')) await openAccounts(page)
  await state.reach(page, mock)
  if (state.manualDark && theme === 'Dark') await forceDark(page)
  else if (!state.manualDark) await expectTheme(page, theme)
  return mock
}

for (const theme of ['Light', 'Dark'] as const) {
  for (const state of states) {
    test(`${state.name} [${theme}]`, async ({ page }) => {
      await reachState(page, state, theme)
      await runChecks(page, state.name, theme)
    })
  }
}

// 067 SC-004: the Dashboard tab strip states at 320 px. The strip scrolls within itself to its last tab,
// and the page never scrolls sideways.
for (const theme of ['Light', 'Dark'] as const) {
  for (const state of states.filter((candidate) => candidate.name.startsWith('dashboard-tabs-'))) {
    test(`${state.name} at 320 px [${theme}]`, async ({ page }) => {
      await page.setViewportSize({ width: 320, height: 800 })
      await reachState(page, state, theme)
      const strip = page.getByRole('navigation', { name: 'Dashboard' }).getByRole('list')
      const before = await strip.evaluate((element) => element.scrollLeft)
      // 070 SC-002: Balance Sheet leads the strip, so it shows at the strip's start. Choosing a later tab
      // may have scrolled the strip, so measure from the start.
      await strip.evaluate((element) => { element.scrollLeft = 0 })
      await expect(page.getByRole('navigation', { name: 'Dashboard' }).getByRole('button', { name: 'Balance Sheet' })).toBeInViewport()
      await strip.evaluate((element) => { element.scrollLeft = element.scrollWidth })
      await expect(page.getByRole('navigation', { name: 'Dashboard' }).getByRole('button', { name: 'Mortgages' })).toBeInViewport()
      await expectNoHorizontalScroll(page)
      await strip.evaluate((element, left) => { element.scrollLeft = left }, before)
      await runChecks(page, `${state.name}-320`, theme)
    })
  }
}

// 049 FR-016: 919 px is about what Chrome leaves of a 1920×1080 screen once the tabs, address bar and taskbar
// are taken off. Cash at Bank fits it (068); a taller screen is still filled (046).
for (const theme of ['Light', 'Dark'] as const) {
  test(`dashboard fits 1920×1080 and fills a taller screen [${theme}]`, async ({ page }) => {
    await page.setViewportSize({ width: 1920, height: 919 })
    await reachState(page, states.find((state) => state.name === 'dashboard-chart')!, theme)
    await expect(cashPoints(page).first()).toBeVisible()
    const scrolls = () => page.getByRole('main').evaluate((main) => main.scrollHeight > main.clientHeight)
    // 068 FR-011: Cash at Bank's two cards fit without scrolling.
    await expect.poll(scrolls).toBe(false)
    for (const height of [1300, 1400, 1300]) {
      await page.setViewportSize({ width: 1920, height })
      // The room left under the last card, inside the panel's padding; negative would mean scrolling.
      await expect.poll(() => page.getByRole('main').evaluate((main) => {
        const bottom = main.querySelector('section section:last-of-type')!.getBoundingClientRect().bottom
        const edge = main.getBoundingClientRect().top + main.clientHeight - parseFloat(getComputedStyle(main).paddingBottom)
        const gap = edge - bottom
        return main.scrollHeight <= main.clientHeight && gap >= 0 && gap < 4
      })).toBe(true)
    }
    await expect(cashPoints(page).first()).toBeInViewport({ ratio: 1 })
    // 047 SC-003: the month boxes are side by side from the left, with empty space to their right.
    const { row, last, prior } = await monthBoxes(page)
    expect(prior.y).toBe(last.y)
    expect(last.x).toBe(row.x)
    expect(prior.x).toBeGreaterThan(last.x + last.width)
    expect(prior.x + prior.width).toBeLessThan(row.x + row.width * 0.75)
    if (process.env.FIT_SCREENSHOT) await page.screenshot({ path: `${process.env.FIT_SCREENSHOT}/fit-${theme}.png` })
  })

  // 047 US2: on a narrow screen the Prior Month box wraps below, and large amounts stay inside their boxes.
  // 061: hidden descriptions far down the panel must not stretch the page and give it a second scrollbar.
  test(`dashboard asset cards scroll the content panel only [${theme}]`, async ({ page }) => {
    await mockApi(page, { properties: 'ok', theme })
    await page.setViewportSize({ width: 1440, height: 600 })
    await page.goto('/')
    await page.getByRole('navigation', { name: 'Dashboard' }).getByRole('button', { name: 'Properties' }).click()
    await expect(page.getByRole('heading', { name: 'Spare Room', exact: true })).toBeAttached()
    const overflow = await page.evaluate(() => document.documentElement.scrollHeight - document.documentElement.clientHeight)
    expect(overflow).toBe(0)
  })

  test(`dashboard month boxes wrap on a narrow screen [${theme}]`, async ({ page }) => {
    await page.setViewportSize({ width: 1280, height: 919 })
    await reachState(page, states.find((state) => state.name === 'dashboard-large')!, theme)
    await page.setViewportSize({ width: 320, height: 800 })
    await expect.poll(async () => {
      const { last, prior } = await monthBoxes(page)
      return prior.y >= last.y + last.height && prior.x === last.x
    }).toBe(true)
    for (const box of ['last', 'prior'] as const) {
      const outer = (await page.getByTestId(`${box}-month-total`).boundingBox())!
      const badge = (await monthChange(page, box).boundingBox())!
      expect(badge.x).toBeGreaterThanOrEqual(outer.x)
      expect(badge.x + badge.width).toBeLessThanOrEqual(outer.x + outer.width)
    }
    await expectNoHorizontalScroll(page)
  })
}

/** Where the month boxes and their row are (047). */
async function monthBoxes(page: Page) {
  const last = page.getByTestId('last-month-total')
  return {
    row: (await last.locator('..').boundingBox())!,
    last: (await last.boundingBox())!,
    prior: (await page.getByTestId('prior-month-total').boundingBox())!,
  }
}

// 023: the Bank Schedule line, framed on the chart itself (the page screenshots clip it below the fold).
for (const theme of ['Light', 'Dark'] as const) {
  test(`mortgages burndown line [${theme}]`, async ({ page }) => {
    await reachState(page, states.find((state) => state.name === 'mortgages-timeline-burndown')!, theme)
    const chart = timelineGroup(page).getByRole('img', { name: /falling from/i })
    await chart.scrollIntoViewIfNeeded()
    await expect(chart.locator('path[data-series="schedule"][data-part="line"]')).toBeVisible()
    await settle(page)
    await expect(chart).toHaveScreenshot(`mortgages-burndown-line-${theme}.png`)
  })
}

// 024: the two-line chart (solid Actual Balance over Bank Schedule, axis below $0), on the chart itself and at 320 px.
for (const theme of ['Light', 'Dark'] as const) {
  test(`mortgages burndown actual balance line [${theme}]`, async ({ page }) => {
    await reachState(page, states.find((state) => state.name === 'mortgages-burndown-actual')!, theme)
    const chart = timelineGroup(page).getByRole('img', { name: /Actual Balance/ })
    await chart.scrollIntoViewIfNeeded()
    await settle(page)
    await expect(chart).toHaveScreenshot(`mortgages-burndown-actual-chart-${theme}.png`)
  })

  test(`mortgages burndown actual balance line at 320 px has no sideways scroll [${theme}]`, async ({ page }) => {
    await page.setViewportSize({ width: 320, height: 800 })
    await reachState(page, states.find((state) => state.name === 'mortgages-burndown-actual')!, theme)
    const chart = timelineGroup(page).getByRole('img', { name: /Actual Balance/ })
    await chart.scrollIntoViewIfNeeded()
    await settle(page)
    await expectNoHorizontalScroll(page)
    await expect(chart).toHaveScreenshot(`mortgages-burndown-actual-${theme}-320.png`)
    const results = await new AxeBuilder({ page }).withTags(axeTags).analyze()
    expect(results.violations).toEqual([])
  })
}

// 026: the hover label, band and rings. The style-guide config runs with reduced motion.
async function reachBurndownValues(page: Page, theme: Theme) {
  await reachState(page, states.find((state) => state.name === 'mortgages-burndown-actual')!, theme)
  const values = timelineGroup(page).getByRole('group', { name: 'Burndown Values' })
  await values.scrollIntoViewIfNeeded()
  await expect(values.locator('path[data-series="actual"][data-part="line"]')).toBeVisible()
  return values
}

const burndownLabel = (page: Page) => timelineGroup(page).locator('[data-slot="burndown-label"]')

/** The label's box lies within the chart group's box, and its text has 4.5:1 against its surface. */
async function expectLabelInsideAndReadable(page: Page) {
  const values = timelineGroup(page).getByRole('group', { name: 'Burndown Values' })
  const label = burndownLabel(page)
  await expect(label).toBeVisible()
  const chartBox = await values.boundingBox()
  const labelBox = await label.boundingBox()
  if (!chartBox || !labelBox) throw new Error('No chart or label box')
  expect(labelBox.x).toBeGreaterThanOrEqual(chartBox.x - 0.5)
  expect(labelBox.y).toBeGreaterThanOrEqual(chartBox.y - 0.5)
  expect(labelBox.x + labelBox.width).toBeLessThanOrEqual(chartBox.x + chartBox.width + 0.5)
  expect(labelBox.y + labelBox.height).toBeLessThanOrEqual(chartBox.y + chartBox.height + 0.5)
  const ratios = await label.evaluate((element) => {
    const parse = (value: string) => (value.match(/[\d.]+/g) ?? []).slice(0, 3).map(Number)
    const luminance = (value: string) => {
      const [r = 0, g = 0, b = 0] = parse(value).map((channel) => {
        const v = channel / 255
        return v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4
      })
      return 0.2126 * r + 0.7152 * g + 0.0722 * b
    }
    const background = luminance(getComputedStyle(element).backgroundColor)
    return Array.from(element.querySelectorAll('p, dt, dd')).map((text) => {
      const foreground = luminance(getComputedStyle(text).color)
      return (Math.max(foreground, background) + 0.05) / (Math.min(foreground, background) + 0.05)
    })
  })
  expect(ratios.length).toBeGreaterThan(0)
  for (const ratio of ratios) expect(ratio).toBeGreaterThanOrEqual(4.5)
}

for (const theme of ['Light', 'Dark'] as const) {
  test(`mortgages burndown hover label stays inside the chart and is readable [${theme}]`, async ({ page }) => {
    const values = await reachBurndownValues(page, theme)
    const area = values.locator('rect[data-part="pointer-area"]')
    const box = await area.boundingBox()
    if (!box) throw new Error('No plot area')

    // First and last dates, where the label is most likely to spill out (FR-010, SC-005).
    await page.mouse.move(box.x + 1, box.y + box.height / 2)
    await expect(burndownLabel(page)).toContainText('Bank Schedule')
    await expectLabelInsideAndReadable(page)
    await page.mouse.move(box.x + box.width - 1, box.y + box.height / 2)
    await expectLabelInsideAndReadable(page)

    // A date with both series, for the screenshot and axe with the label shown.
    await page.mouse.move(box.x + box.width * 0.1, box.y + box.height / 2)
    await expect(burndownLabel(page)).toContainText('Actual Balance')
    await expectLabelInsideAndReadable(page)
    // No motion on the overlay under reduced motion (FR-010): it declares none, so only the app-wide
    // reduced-motion rule's 0.01ms applies.
    const durationMs = (value: string) => (value.trim().endsWith('ms') ? parseFloat(value) : parseFloat(value) * 1000)
    const durations = await values.evaluate((element) => Array.from(
      element.querySelectorAll('[data-slot="burndown-label"], rect[data-part="band"], circle[data-part="ring"]'),
    ).map((part) => {
      const style = getComputedStyle(part)
      return [style.transitionDuration, style.animationDuration]
    }))
    expect(durations.length).toBeGreaterThanOrEqual(3)
    for (const [transition = '', animation = ''] of durations) {
      expect(transition.split(',').every((value) => durationMs(value) <= 0.01)).toBe(true)
      expect(animation.split(',').every((value) => durationMs(value) <= 0.01)).toBe(true)
    }
    await settle(page)
    const results = await new AxeBuilder({ page }).withTags(axeTags).analyze()
    expect(results.violations, JSON.stringify(results.violations.map((v) => ({ id: v.id, nodes: v.nodes.map((n) => n.target) })))).toEqual([])
    await expect(values).toHaveScreenshot(`mortgages-burndown-hover-${theme}.png`)
  })

  test(`mortgages burndown hover label at 320 px stays inside the chart [${theme}]`, async ({ page }) => {
    await page.setViewportSize({ width: 320, height: 800 })
    const values = await reachBurndownValues(page, theme)
    await values.focus()
    for (const key of ['Home', 'End']) {
      await page.keyboard.press(key)
      await expectLabelInsideAndReadable(page)
    }
    await expectNoHorizontalScroll(page)
    await settle(page)
    await expect(values).toHaveScreenshot(`mortgages-burndown-hover-${theme}-320.png`)
  })

  test(`mortgages burndown values group shows a focus ring [${theme}]`, async ({ page }) => {
    const values = await reachBurndownValues(page, theme)
    await page.keyboard.press('Shift+Tab')
    await values.focus()
    await page.keyboard.press('ArrowRight')
    await expect(burndownLabel(page)).toBeVisible()
    const outline = await values.evaluate((element) => {
      const style = getComputedStyle(element)
      return { focusVisible: element.matches(':focus-visible'), style: style.outlineStyle, width: parseFloat(style.outlineWidth) }
    })
    expect(outline.focusVisible).toBe(true)
    expect(outline.style).not.toBe('none')
    expect(outline.width).toBeGreaterThanOrEqual(2)
    await settle(page)
    await expect(timelineGroup(page)).toHaveScreenshot(`mortgages-burndown-focus-${theme}.png`)
  })
}

// 027: the Forecast Balance series and column.
const stateNamed = (name: string) => states.find((state) => state.name === name)!

async function reachForecastValues(page: Page, theme: Theme) {
  await reachState(page, stateNamed('mortgages-burndown-forecast'), theme)
  const values = timelineGroup(page).getByRole('group', { name: 'Burndown Values' })
  await values.scrollIntoViewIfNeeded()
  await expect(values.locator('path[data-series="forecast"][data-part="line"]')).toBeVisible()
  return values
}

/** Points at row 180 of 360, a forecast date, and waits for its label. */
async function hoverForecastDate(page: Page, values: Locator) {
  const box = await values.locator('rect[data-part="pointer-area"]').boundingBox()
  if (!box) throw new Error('No plot area')
  await page.mouse.move(box.x + box.width * 0.5, box.y + box.height / 2)
  await expect(burndownLabel(page)).toContainText('Forecast Balance')
}

async function expectNoViolations(page: Page) {
  const results = await new AxeBuilder({ page }).withTags(axeTags).analyze()
  expect(results.violations, JSON.stringify(results.violations.map((v) => ({ id: v.id, nodes: v.nodes.map((n) => n.target) })))).toEqual([])
}

/** Header and cell of the Forecast Balance column are on screen, unclipped and clear of Actual Balance. */
async function expectForecastColumnReadable(page: Page, period: number) {
  const table = timelineGroup(page).getByRole('table')
  const row = table.locator(`tr[aria-rowindex="${period + 1}"]`)
  const header = table.getByRole('columnheader', { name: 'Forecast Balance' })
  const cell = row.getByRole('cell').nth(4)
  await cell.evaluate((element) => element.scrollIntoView({ block: 'nearest', inline: 'end' }))
  for (const [forecast, actual] of [
    [header, table.getByRole('columnheader', { name: 'Actual Balance' })],
    [cell, row.getByRole('cell').nth(3)],
  ] as const) {
    await expect(forecast).toBeInViewport({ ratio: 1 })
    expect(await forecast.evaluate((element) => element.scrollWidth - element.clientWidth)).toBeLessThanOrEqual(0)
    const [forecastBox, actualBox] = [await forecast.boundingBox(), await actual.boundingBox()]
    if (!forecastBox || !actualBox) throw new Error('No column box')
    expect(forecastBox.x).toBeGreaterThanOrEqual(actualBox.x + actualBox.width - 0.5)
  }
}

for (const theme of ['Light', 'Dark'] as const) {
  test(`mortgages burndown forecast chart and hover label [${theme}]`, async ({ page }) => {
    const values = await reachForecastValues(page, theme)
    await settle(page)
    await expect(values).toHaveScreenshot(`mortgages-burndown-forecast-chart-${theme}.png`)

    await hoverForecastDate(page, values)
    await expectLabelInsideAndReadable(page)
    await settle(page)
    await expectNoViolations(page)
    await expect(values).toHaveScreenshot(`mortgages-burndown-forecast-hover-${theme}.png`)
  })

  test(`mortgages burndown forecast at 320 px stays inside the chart [${theme}]`, async ({ page }) => {
    await page.setViewportSize({ width: 320, height: 800 })
    const values = await reachForecastValues(page, theme)
    const chart = values.getByRole('img', { name: /Forecast Balance/ })
    const outside = await chart.evaluate((svg) => {
      const bounds = svg.getBoundingClientRect()
      const selectors = [
        'path[data-series="forecast"][data-part="line"]',
        'path[data-series="actual"][data-part="area"]',
        '[data-part="legend"][data-series="schedule"]',
        '[data-part="legend"][data-series="actual"]',
        '[data-part="legend"][data-series="forecast"]',
      ]
      const boxes = selectors.map((selector) => [selector, svg.querySelector(selector)!.getBoundingClientRect()] as const)
      const problems = boxes
        .filter(([, box]) => box.left < bounds.left - 0.5 || box.right > bounds.right + 0.5
          || box.top < bounds.top - 0.5 || box.bottom > bounds.bottom + 0.5)
        .map(([selector]) => `${selector} is outside the chart`)
      const legends = boxes.slice(2)
      legends.slice(1).forEach(([selector, box], index) => {
        if (box.left < legends[index]![1].right) problems.push(`${selector} overlaps the entry before it`)
      })
      return problems
    })
    expect(outside).toEqual([])
    await settle(page)
    await expect(values).toHaveScreenshot(`mortgages-burndown-forecast-${theme}-320.png`)

    await hoverForecastDate(page, values)
    await expectLabelInsideAndReadable(page)
    await expectNoHorizontalScroll(page)
    await settle(page)
    await expectNoViolations(page)
    await expect(values).toHaveScreenshot(`mortgages-burndown-forecast-hover-${theme}-320.png`)
  })

  for (const narrow of [false, true]) {
    const suffix = narrow ? '-320' : ''
    test(`mortgages schedule forecast rows${narrow ? ' at 320 px' : ''} [${theme}]`, async ({ page }) => {
      if (narrow) await page.setViewportSize({ width: 320, height: 800 })
      await reachState(page, stateNamed('mortgages-schedule-forecast'), theme)
      const table = timelineGroup(page).getByRole('table')
      const cell = (period: number) => table.locator(`tr[aria-rowindex="${period + 1}"]`).getByRole('cell').nth(4)

      // The first forecast row, then the last positive value, $0.00 and a blank cell.
      for (const [name, period] of [['start', 121], ['end', 249]] as const) {
        await scrollScheduleTo(page, period)
        if (narrow) await expectForecastColumnReadable(page, period)
        await expectNoHorizontalScroll(page)
        await settle(page)
        await expectNoViolations(page)
        await expect(page).toHaveScreenshot(`mortgages-schedule-forecast-${name}-${theme}${suffix}.png`)
      }
      await expect(cell(249)).toHaveText('$2,666.01')
      await expect(cell(250)).toHaveText('$0.00')
      await expect(cell(251)).toHaveText('')
    })
  }
}

// 043: the areas are semi-transparent from the theme's tokens and fade towards $0; the Actual Balance and its
// forecast share one.
for (const theme of ['Light', 'Dark'] as const) {
  test(`mortgages burndown area strength [${theme}]`, async ({ page }) => {
    const values = await reachForecastValues(page, theme)
    const strengths = await values.getByRole('img').evaluate((svg) => {
      const token = (name: string) => Number(getComputedStyle(document.documentElement).getPropertyValue(name))
      const stops = (series: string) => Array.from(svg.querySelectorAll(`linearGradient[data-series="${series}"] stop`))
        .map((stop) => Number(getComputedStyle(stop).stopOpacity))
      return {
        area: token('--chart-area-opacity'),
        fade: token('--chart-area-fade-opacity'),
        savings: stops('savings'),
        schedule: stops('schedule'),
        actual: stops('actual'),
        greenAreas: svg.querySelectorAll('path[data-part="area"]:is([data-series="actual"], [data-series="forecast"])')
          .length,
      }
    })
    expect(strengths.area).toBeLessThan(1)
    expect(strengths.fade).toBeLessThan(strengths.area)
    expect(strengths.schedule).toEqual([strengths.area, strengths.fade])
    expect(strengths.actual).toEqual([strengths.area, strengths.fade])
    expect(strengths.greenAreas).toBe(1)
    // Ahead of schedule: the green tint under the Bank Schedule fades out past the Forecast Payoff.
    expect(strengths.savings).toEqual([strengths.fade, strengths.fade, 0])
  })
}

/**
 * Problems with where the callouts and the annotation sit: outside the chart, over each other or the legend, or
 * text wider than its label.
 */
async function calloutProblems(values: Locator) {
  return values.getByRole('img').evaluate((svg) => {
    const bounds = svg.getBoundingClientRect()
    const box = (element: Element) => element.getBoundingClientRect()
    const apart = (a: DOMRect, b: DOMRect) => a.right <= b.left + 0.5 || b.right <= a.left + 0.5
      || a.bottom <= b.top + 0.5 || b.bottom <= a.top + 0.5
    const labels = Array.from(svg.querySelectorAll('[data-part="callout"]')).map((callout) => ({
      name: callout.getAttribute('data-series'),
      box: box(callout.querySelector('rect')!),
      text: box(callout.querySelector('text')!),
    }))
    const legends = Array.from(svg.querySelectorAll('[data-part="legend"]')).map(box)
    const saved = svg.querySelector('[data-part="interest-saved"]')
    const problems: string[] = []
    labels.forEach((label, index) => {
      const { box: at, text } = label
      if (at.left < bounds.left - 0.5 || at.right > bounds.right + 0.5
        || at.top < bounds.top - 0.5 || at.bottom > bounds.bottom + 0.5) problems.push(`${label.name} is outside`)
      if (text.left < at.left - 0.5 || text.right > at.right + 0.5) problems.push(`${label.name} text spills`)
      if (legends.some((legend) => !apart(at, legend))) problems.push(`${label.name} covers the legend`)
      if (saved && !apart(at, box(saved))) problems.push(`${label.name} covers the annotation`)
      for (const other of labels.slice(index + 1)) {
        if (!apart(at, other.box)) problems.push(`${label.name} covers ${other.name}`)
      }
    })
    if (labels.length === 0) problems.push('no callouts')
    return problems
  })
}

const payoffBoxValues = (page: Page) => timelineGroup(page).locator('[data-slot="payoff-box"] dd')
const payoffTimeline = (page: Page) => timelineGroup(page).getByRole('figure', { name: 'Payoff Timeline' })
// The payoff boxes and their row, in whole pixels.
const payoffBoxLayout = (page: Page) =>
  timelineGroup(page).locator('[data-slot="payoff-box"]').evaluateAll((boxes) => {
    const edges = (element: Element) => {
      const { left, right, top, width } = element.getBoundingClientRect()
      return { left: Math.round(left), right: Math.round(right), top: Math.round(top), width: Math.round(width) }
    }
    const row = boxes[0]!.parentElement!
    return { row: edges(row), container: edges(row.parentElement!), boxes: boxes.map(edges) }
  })

for (const theme of ['Light', 'Dark'] as const) {
  // 043 SC-002, SC-005: the whole card ahead and behind schedule, with axe, at both widths.
  for (const [name, state] of [['ahead', 'mortgages-burndown-forecast'], ['behind', 'mortgages-burndown-behind']] as const) {
    test(`mortgages burndown card ${name} of schedule [${theme}]`, async ({ page }) => {
      await reachState(page, stateNamed(state), theme)
      const values = timelineGroup(page).getByRole('group', { name: 'Burndown Values' })
      await expect(payoffBoxValues(page).first()).toBeVisible()
      await settle(page)
      expect(await calloutProblems(values)).toEqual([])
      await expectNoViolations(page)
      await expect(timelineGroup(page)).toHaveScreenshot(`mortgages-burndown-card-${name}-${theme}.png`)

      // 053: one row of equal-width boxes from the left, a gap apart, spare space on the right.
      await page.setViewportSize({ width: 1920, height: 1080 })
      await settle(page)
      const wide = await payoffBoxLayout(page)
      expect(new Set(wide.boxes.map((box) => box.top)).size).toBe(1)
      expect(wide.boxes.map((box, index) => box.left - (wide.boxes[index - 1]?.right ?? wide.row.left)))
        .toEqual([0, 12, 12])
      expect(new Set(wide.boxes.map((box) => box.width)).size).toBe(1)
      expect(wide.container.right - wide.boxes[2]!.right).toBeGreaterThan(12)

      // Tall enough for the whole card, so the screenshot is not clipped by the panel's scroll.
      await page.setViewportSize({ width: 320, height: 1600 })
      await settle(page)
      expect(await calloutProblems(values)).toEqual([])
      // 053: stacked boxes each start at the left, at one width.
      const narrow = await payoffBoxLayout(page)
      expect(narrow.boxes.map((box) => box.left)).toEqual([narrow.row.left, narrow.row.left, narrow.row.left])
      expect(new Set(narrow.boxes.map((box) => box.width)).size).toBe(1)
      // No box lets a figure spill past its edge.
      expect(await timelineGroup(page).locator('[data-slot="payoff-box"]').evaluateAll((boxes) =>
        boxes.filter((box) => box.scrollWidth > box.clientWidth).length)).toBe(0)
      // Nor does the timeline's text.
      expect(await payoffTimeline(page).evaluate((figure) => {
        const bounds = figure.getBoundingClientRect()
        // The bars' wrappers are left out: their end dots overhang them by design.
        const text = 'dt, dd > span:not([aria-hidden]), [data-part="difference"] > span:not([aria-hidden])'
        return Array.from(figure.querySelectorAll(text))
          .filter((part) => {
            const at = part.getBoundingClientRect()
            return at.left < bounds.left - 0.5 || at.right > bounds.right + 0.5 || part.scrollWidth > part.clientWidth + 1
          }).map((part) => part.textContent)
      })).toEqual([])
      await expectNoHorizontalScroll(page)
      await expectNoViolations(page)
      await expect(timelineGroup(page)).toHaveScreenshot(`mortgages-burndown-card-${name}-${theme}-320.png`)
    })
  }

  // 043 SC-003: behind schedule, every savings figure is a dash while dates, balances and the rate still show.
  test(`mortgages burndown behind schedule dashes [${theme}]`, async ({ page }) => {
    await reachState(page, stateNamed('mortgages-burndown-behind'), theme)
    await expect(payoffBoxValues(page)).toHaveText(
      ['-', '-', '-', 'vs. Bank Schedule', '6.00% p.a.', '$2,500.00 Repayment'])
    const chart = timelineGroup(page).getByRole('img', { name: /Actual Balance/ })
    await expect(chart.locator('[data-part="interest-saved"] text').first()).toHaveText('-')
    await expect(chart.locator('[data-part="callout"][data-series="today"]')).toContainText('(6.00% p.a.)')
    await expect(chart.locator('[data-part="callout"][data-series="bank-payoff"]')).toContainText('Jan 2030')
    await expect(chart.locator('[data-series="forecast-payoff"]')).toHaveCount(0)
    await expect(payoffTimeline(page).getByRole('definition')).toHaveText(['Jan 2030', '-', '-'])
  })

  // 043: the series, annotation and badge colours reach 3:1 (WCAG 2.2 SC 1.4.11), callout and box text 4.5:1.
  // Contrast against the series fills is not required for the Burndown: an accepted exception
  // (specs/027-forecast-balance/plan.md, specs/043-amortization-burndown-redesign/plan.md).
  test(`mortgages burndown series contrast and distinct colours [${theme}]`, async ({ page }) => {
    await reachForecastValues(page, theme)
    await settle(page)
    const problems = await timelineGroup(page).evaluate((card) => {
      type Rgb = [number, number, number]
      const parse = (value: string): Rgb => {
        const [r = 0, g = 0, b = 0] = (value.match(/[\d.]+/g) ?? []).slice(0, 3).map(Number)
        return [r, g, b]
      }
      const resolve = (token: string) => {
        const probe = document.createElement('div')
        probe.style.color = `rgb(var(--${token}))`
        document.body.appendChild(probe)
        const value = getComputedStyle(probe).color
        probe.remove()
        return parse(value)
      }
      const linear = (colour: Rgb) => colour.map((channel) => {
        const v = channel / 255
        return v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4
      }) as Rgb
      const luminance = (colour: Rgb) => {
        const [r, g, b] = linear(colour)
        return 0.2126 * r + 0.7152 * g + 0.0722 * b
      }
      const contrast = (a: Rgb, b: Rgb) => {
        const [high, low] = [luminance(a), luminance(b)].sort((x, y) => y - x) as [number, number]
        return (high + 0.05) / (low + 0.05)
      }
      const oklab = (colour: Rgb): Rgb => {
        const [r, g, b] = linear(colour)
        const l = Math.cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b)
        const m = Math.cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b)
        const s = Math.cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b)
        return [
          0.2104542553 * l + 0.793617785 * m - 0.0040720468 * s,
          1.9779984951 * l - 2.428592205 * m + 0.4505937099 * s,
          0.0259040371 * l + 0.7827717662 * m - 0.808675766 * s,
        ]
      }

      const found: string[] = []
      const surface = resolve('surface-card')
      const panel = resolve('chart-panel')
      const check = (selector: string, property: 'fill' | 'stroke' | 'color', against: Rgb, minimum: number) => {
        const elements = card.querySelectorAll(selector)
        if (elements.length === 0) found.push(`${selector} is missing`)
        for (const element of Array.from(elements)) {
          const ratio = contrast(parse(getComputedStyle(element)[property]), against)
          if (ratio < minimum) found.push(`${selector} ${ratio.toFixed(2)}`)
        }
      }
      check('path[data-part="line"]', 'stroke', surface, 3)
      check('[data-part="legend"] line', 'stroke', surface, 3)
      check('circle[data-part="point"]', 'fill', surface, 3)
      check('[data-part="interest-saved"]', 'fill', surface, 3)
      check('[data-part="end-dot"]', 'backgroundColor' as 'color', surface, 3)
      check('[data-part="difference"]', 'color', surface, 4.5)
      check('[data-slot="payoff-box"] dt, [data-slot="payoff-box"] dd', 'color', panel, 4.5)
      // Each callout's words against its own label.
      const callouts = Array.from(card.querySelectorAll('[data-part="callout"]'))
      if (callouts.length === 0) found.push('no callouts')
      for (const callout of callouts) {
        const label = parse(getComputedStyle(callout.querySelector('rect')!).fill)
        for (const line of Array.from(callout.querySelectorAll('tspan'))) {
          const ratio = contrast(parse(getComputedStyle(line).fill), label)
          if (ratio < 4.5) found.push(`${callout.getAttribute('data-series')} "${line.textContent}" ${ratio.toFixed(2)}`)
        }
      }
      for (const badge of Array.from(card.querySelectorAll('[data-slot="payoff-badge"]'))) {
        const style = getComputedStyle(badge)
        const ratio = contrast(parse(style.color), parse(style.backgroundColor))
        if (ratio < 3) found.push(`badge ${ratio.toFixed(2)}`)
      }
      const series = (['schedule', 'actual', 'forecast'] as const)
        .map((name) => [name, oklab(resolve(`chart-${name}`))] as const)
      series.forEach(([name, a], index) => {
        for (const [other, b] of series.slice(index + 1)) {
          const gap = Math.hypot(a[0] - b[0], a[1] - b[1], a[2] - b[2])
          if (gap < 0.1) found.push(`${name} is ${gap.toFixed(3)} from ${other}`)
        }
      })
      return found
    })
    expect(problems).toEqual([])
  })
}

// 030: the transactions and assets cards stop at the top of the panel while their rows scroll within them.
for (const theme of ['Light', 'Dark'] as const) {
  for (const list of pinnedLists) {
    const open = async (page: Page, options: Partial<Mock> = {}) => {
      await mockApi(page, { theme, longLists: true, ...options })
      await gotoAccounts(page)
      await list.open(page)
      await expectTheme(page, theme)
    }

    test(`${list.name} card stops with a margin while the panel scrolls through its rows [${theme}]`, async ({ page }) => {
      await open(page)
      const table = listTable(page, list)
      const { start, end, rest } = await pinnedRange(page, list)
      expect(rest.listScrollTop).toBe(0)
      expect(rest.listOverflowY, 'the panel is the only vertical scroller').toBe('hidden')

      // Before it stops, the card travels with the page.
      await scrollPanelTo(page, start - 40)
      const approaching = await pinGeometry(table)
      expect(Math.abs(approaching.cardTop - (rest.cardTop - start + 40))).toBeLessThan(1)
      expect(approaching.listScrollTop).toBe(0)

      const positions = [start]
      for (let position = start + 90; position < end; position += 90) positions.push(position)
      positions.push(end)
      for (const position of positions) {
        await scrollPanelTo(page, position)
        const at = await pinGeometry(table)
        expect(Math.abs(at.cardTop), `card top at ${position}`).toBeLessThan(1)
        expect(Math.abs(at.cardBottom), `card bottom at ${position}`).toBeLessThan(1)
        expect(Math.abs(at.headerInCard - rest.headerInCard), `header at ${position}`).toBeLessThan(1)
        expect(Math.abs(at.listScrollTop - (position - rest.cardTop)), `rows at ${position}`).toBeLessThan(1.5)
        expect(await headerIsOnTop(table), `header on top at ${position}`).toBe(true)
      }
      expect((await pinGeometry(table)).maxScrollTop).toBeGreaterThanOrEqual(end - 1)
      expect(await isShowingInList(table.locator('tbody tr').last())).toBe(true)

      await scrollPanelTo(page, 0)
      const back = await pinGeometry(table)
      expect(back.listScrollTop).toBe(0)
      expect(back.cardTop).toBeCloseTo(rest.cardTop, 0)
    })

    test(`${list.name} wheel over the list scrolls the page from top to the last row [${theme}]`, async ({ page }) => {
      await open(page)
      const table = listTable(page, list)
      const { end, rest } = await pinnedRange(page, list)
      const main = page.locator('main')
      await main.evaluate((element) => {
        const positions: number[] = []
        Object.assign(window, { positions })
        element.addEventListener('scroll', () => positions.push(Math.round(element.scrollTop)))
      })
      const box = (await main.boundingBox())!
      await page.mouse.move(box.x + box.width / 2, box.y + box.height - 60)

      for (let wanted = 200; wanted < end + 200; wanted += 200) {
        await page.mouse.wheel(0, 200)
        await expect.poll(async () => (await pinGeometry(table)).scrollTop).toBeGreaterThanOrEqual(Math.min(wanted, end) - 1)
        await nextFrames(page)
        const at = await pinGeometry(table)
        const past = at.scrollTop - rest.cardTop
        expect(Math.abs(at.listScrollTop - Math.min(Math.max(past, 0), at.hidden)), `rows at ${wanted}`).toBeLessThan(1.5)
      }
      await page.waitForTimeout(300)

      const wheeled = await page.evaluate(() => (window as unknown as { positions: number[] }).positions)
      expect(wheeled, 'the panel only ever moves down').toEqual([...wheeled].sort((a, b) => a - b))
      expect(await isShowingInList(table.locator('tbody tr').last())).toBe(true)
    })

    test(`${list.name} content after the card scrolls into view once the list ends [${theme}]`, async ({ page }) => {
      await open(page)
      const table = listTable(page, list)
      await pinnedRange(page, list)
      await table.evaluate((element) => {
        const extra = document.createElement('p')
        extra.textContent = 'Content after the list'
        extra.style.height = '600px'
        element.closest('[data-slot="card"]')!.parentElement!.after(extra)
      })
      const { end } = await pinnedRange(page, list)

      await scrollPanelTo(page, end + 300)

      const at = await pinGeometry(table)
      expect(Math.abs(at.cardTop + 300)).toBeLessThan(1.5)
      expect(Math.abs(at.listScrollTop - at.hidden)).toBeLessThan(1.5)
      await expect(page.getByText('Content after the list')).toBeInViewport()
    })

    if (list.buttonsPerRow > 0) test(`${list.name} keyboard focus is always fully showing [${theme}]`, async ({ page }) => {
      await open(page)
      await pinnedRange(page, list)
      const table = listTable(page, list)
      const focused = page.locator(':focus')
      await table.evaluate((element) => (element.closest('[role="region"]') as HTMLElement).focus())

      await tabPastHeader(page, list)
      // 24 rows, more than the list shows at once.
      for (let step = 0; step < 24 * list.buttonsPerRow; step += 1) {
        await page.keyboard.press('Tab')
        await expect.poll(() => isShowingInList(focused), { message: `Tab ${step + 1}` }).toBe(true)
      }
      expect((await pinGeometry(table)).listScrollTop).toBeGreaterThan(0)
      expect(Math.abs((await pinGeometry(table)).cardTop)).toBeLessThan(1)
      for (let step = 0; step < 20; step += 1) {
        await page.keyboard.press('Shift+Tab')
        await expect.poll(() => isShowingInList(focused), { message: `Shift+Tab ${step + 1}` }).toBe(true)
      }
    })

    test(`${list.name} keys pressed on the list scroll the page and its rows [${theme}]`, async ({ page }) => {
      await open(page)
      const table = listTable(page, list)
      await scrollListToMiddle(page, list)
      const before = await pinGeometry(table)
      await table.evaluate((element) => (element.closest('[role="region"]') as HTMLElement).focus({ preventScroll: true }))

      await page.keyboard.press('PageDown')

      await expect.poll(async () => (await pinGeometry(table)).listScrollTop).toBeGreaterThan(before.listScrollTop + 100)
      // The page follows the list a frame later.
      await expect.poll(async () => Math.abs((await pinGeometry(table)).cardTop)).toBeLessThan(1)
    })

    test(`${list.name} scrolling to a row, as find in page does, moves the page with it [${theme}]`, async ({ page }) => {
      await open(page)
      const table = listTable(page, list)
      await pinnedRange(page, list)
      const row = listRow(page, list, 35)

      await row.evaluate((element) => element.scrollIntoView({ block: 'center' }))
      await nextFrames(page)
      await nextFrames(page)

      await expect.poll(() => isShowingInList(row)).toBe(true)
      await expect.poll(async () => Math.abs((await pinGeometry(table)).cardTop)).toBeLessThan(1)
      await nextFrames(page)
      await nextFrames(page)
      const found = await pinGeometry(table)
      expect(Math.abs(found.cardTop)).toBeLessThan(1)
      // The next scroll carries on from there rather than jumping back.
      await scrollPanelTo(page, found.scrollTop + 40)
      expect(Math.abs((await pinGeometry(table)).listScrollTop - found.listScrollTop - 40)).toBeLessThan(1.5)
    })

    if (list.buttonsPerRow > 0) test(`${list.name} keyboard focus left behind does not paint over the header [${theme}]`, async ({ page }) => {
      await open(page)
      await scrollListToMiddle(page, list)
      const table = listTable(page, list)
      await table.evaluate((element) => (element.closest('[role="region"]') as HTMLElement).focus({ preventScroll: true }))
      await tabPastHeader(page, list)
      await page.keyboard.press('Tab')
      const focused = page.locator(':focus')
      await expect.poll(() => isShowingInList(focused)).toBe(true)
      const { scrollTop } = await pinGeometry(table)
      const button = (await focused.boundingBox())!
      const header = (await table.locator('thead').boundingBox())!

      // Scroll on until the focused button's middle is at the header's middle.
      await scrollPanelTo(page, scrollTop + (button.y + button.height / 2) - (header.y + header.height / 2))

      const seen = await page.evaluate(() => {
        const box = document.activeElement!.getBoundingClientRect()
        return document.elementFromPoint(box.left + box.width / 2, box.top + box.height / 2)?.closest('thead') !== null
      })
      expect(seen).toBe(true)
    })

    for (const edge of list.deletes ? ['top', 'bottom'] as const : []) {
      test(`${list.name} row control cut off at the ${edge} of the list takes a click without moving [${theme}]`, async ({ page }) => {
        await open(page)
        await scrollListToMiddle(page, list)
        const table = listTable(page, list)
        // Each row's last button deletes, which opens a dialog.
        const target = listRow(page, list, 25).locator('button').last()
        const edges = () => table.evaluate((element) => {
          const region = element.closest('[role="region"]')!
          return {
            top: element.querySelector('thead')!.getBoundingClientRect().bottom,
            bottom: region.getBoundingClientRect().top + region.clientHeight,
          }
        })
        const box = (await target.boundingBox())!
        const middle = box.y + box.height / 2
        const { scrollTop } = await pinGeometry(table)
        await scrollPanelTo(page, scrollTop + middle - (await edges())[edge])
        const cut = (await target.boundingBox())!
        const before = (await pinGeometry(table)).scrollTop

        await page.mouse.click(cut.x + cut.width / 2, edge === 'top' ? cut.y + cut.height - 6 : cut.y + 6)

        await expect(page.getByRole('alertdialog')).toBeVisible()
        // The page behind a dialog is hidden from role queries.
        expect(await page.locator('main').evaluate((element) => element.scrollTop)).toBe(before)
      })
    }

    if (list.wide) test(`${list.name} header stays over its columns while scrolled sideways at 320 px [${theme}]`, async ({ page }) => {
      await page.setViewportSize({ width: 320, height: 800 })
      await open(page)
      await scrollListToMiddle(page, list)
      const table = listTable(page, list)
      const before = await pinGeometry(table)
      const scrolled = await table.evaluate((element) => {
        const region = element.closest('[role="region"]')!
        region.scrollLeft = region.scrollWidth
        return region.scrollLeft
      })
      expect(scrolled, 'the table is wider than its region').toBeGreaterThan(0)
      await settle(page)

      const columns = await table.evaluate((element) => {
        const edges = (selector: string) => Array.from(element.querySelectorAll(selector)).map((cell) => {
          const box = cell.getBoundingClientRect()
          return [Math.round(box.left), Math.round(box.right)]
        })
        return { header: edges('thead th'), body: edges('tbody tr:first-child td') }
      })
      expect(columns.header).toEqual(columns.body)
      const after = await pinGeometry(table)
      expect(after.scrollTop).toBe(before.scrollTop)
      expect(Math.abs(after.cardTop)).toBeLessThan(1)
      expect(await headerIsOnTop(table)).toBe(true)
      await expectNoHorizontalScroll(page)
      await expectNoViolations(page)
    })

    test(`${list.name} card refits when the window is resized while stopped [${theme}]`, async ({ page }) => {
      await open(page)
      await scrollListToMiddle(page, list)
      const table = listTable(page, list)

      await page.setViewportSize({ width: 1280, height: 640 })

      await expect.poll(async () => {
        const at = await pinGeometry(table)
        return Math.max(Math.abs(at.cardTop), Math.abs(at.cardBottom))
      }).toBeLessThan(1)
      expect(await headerIsOnTop(table)).toBe(true)
    })

    test(`${list.name} on a short screen scrolls as an ordinary page [${theme}]`, async ({ page }) => {
      await page.setViewportSize({ width: 1024, height: ('shortHeight' in list && list.shortHeight) || 330 })
      await open(page)
      const table = listTable(page, list)
      // Some lists are reached with the panel already scrolled.
      await scrollPanelTo(page, 0)
      const rest = await pinGeometry(table)
      expect(rest.hidden).toBe(0)

      await scrollPanelTo(page, rest.cardTop + 400)

      expect(Math.abs((await pinGeometry(table)).cardTop + 400)).toBeLessThan(1.5)
    })

    test(`${list.name} card that fits scrolls as an ordinary card [${theme}]`, async ({ page }) => {
      await page.setViewportSize({ width: 1440, height: 1400 })
      await open(page, { longLists: false })
      const table = listTable(page, list)
      await nextFrames(page)

      const rest = await pinGeometry(table)
      expect(rest.hidden).toBe(0)
      expect(rest.cardBottom).toBeLessThanOrEqual(0.5)
    })
  }

  test(`assets totals are seen only at the end of the list [${theme}]`, async ({ page }) => {
    const list = pinnedLists.find((item) => item.name === 'assets')!
    await mockApi(page, { theme, longLists: true })
    await gotoAccounts(page)
    await list.open(page)
    const total = page.getByRole('row', { name: /^Total / })
    const { start, end } = await pinnedRange(page, list)

    for (const position of [0, start, Math.round((start + end) / 2), end - 200]) {
      await scrollPanelTo(page, position)
      await expect(total, `totals at scroll ${position}`).not.toBeInViewport()
    }

    await scrollPanelTo(page, end)
    await expect(total).toBeInViewport({ ratio: 1 })
  })

  test(`transactions Load More is reached at the end and adds rows without moving [${theme}]`, async ({ page }) => {
    const list = pinnedLists.find((item) => item.name === 'transactions')!
    await mockApi(page, { theme, longLists: true, morePages: true })
    await gotoAccounts(page)
    await list.open(page)
    const table = listTable(page, list)
    const loadMore = page.getByRole('button', { name: 'Load More' })
    const { start, end } = await pinnedRange(page, list)
    await scrollPanelTo(page, Math.round((start + end) / 2))
    await expect(loadMore).not.toBeInViewport()

    await scrollPanelTo(page, end)
    await expect(loadMore).toBeInViewport({ ratio: 1 })
    // Room for the focus ring, 2 px wide and 2 px out, inside the list that clips it.
    const room = await loadMore.evaluate((element) => {
      const region = element.closest('[role="region"]')!.getBoundingClientRect()
      const box = element.getBoundingClientRect()
      return Math.min(box.left - region.left, region.bottom - box.bottom)
    })
    expect(room).toBeGreaterThanOrEqual(4)
    const lastRow = listRow(page, list, 59)
    const before = (await lastRow.boundingBox())!

    await loadMore.click()

    await expect(table.locator('tbody tr')).toHaveCount(68)
    await nextFrames(page)
    expect(Math.abs((await lastRow.boundingBox())!.y - before.y)).toBeLessThan(1.5)
    expect(Math.abs((await pinGeometry(table)).cardTop)).toBeLessThan(1)
    const grown = await pinnedRange(page, list)
    await scrollPanelTo(page, grown.end)
    expect(await isShowingInList(table.locator('tbody tr').last())).toBe(true)
  })
}

// 030: the mortgages schedule card stops like the other lists.
for (const theme of ['Light', 'Dark'] as const) {
  const open = async (page: Page, options: Partial<Mock> = {}) => {
    await reachState(page, { ...stateNamed('mortgages-timeline-schedule'), mock: {
      ...signedIn, loanPayoffTimeline: 'Schedule', ...options,
    } }, theme)
  }
  /** The periods rendered across what the list shows, top to bottom; null where a row is missing. */
  const periodsShowing = (table: Locator) => table.evaluate((element) => {
    const list = element.parentElement!
    const view = list.getBoundingClientRect()
    const header = element.querySelector('tr[aria-rowindex="1"]')!.getBoundingClientRect()
    const found: (number | null)[] = []
    for (let y = header.bottom + 20; y < view.top + list.clientHeight - 20; y += 40) {
      const row = document.elementFromPoint(view.left + 20, y)?.closest('tr[aria-rowindex]')
      found.push(row ? Number(row.getAttribute('aria-rowindex')) - 1 : null)
    }
    return found
  })

  for (const [columns, options] of [['plain', {}], ['balance', { actualBalances: true }]] as const) {
    test(`mortgages schedule card stops while its ${columns} rows scroll [${theme}]`, async ({ page }) => {
      await open(page, options)
      const table = scheduleList.table(page)
      const switchButton = timelineGroup(page).getByRole('button', { name: 'Show Burndown Chart' })
      const { start, end, rest } = await pinnedRange(page, scheduleList)
      expect(rest.listScrollTop).toBe(0)
      expect(rest.listOverflowY).toBe('hidden')
      await scrollPanelTo(page, start)
      const switchAt = (await switchButton.boundingBox())!.y

      for (const position of [start, start + 90, start + 1010, Math.round((start + end) / 2), end - 70, end]) {
        await scrollPanelTo(page, position)
        const at = await pinGeometry(table)
        expect(Math.abs(at.cardTop), `card top at ${position}`).toBeLessThan(1)
        expect(Math.abs(at.cardBottom), `card bottom at ${position}`).toBeLessThan(1)
        expect(Math.abs(at.headerInCard - rest.headerInCard), `header at ${position}`).toBeLessThan(1)
        expect(Math.abs(at.listScrollTop - (position - rest.cardTop)), `rows at ${position}`).toBeLessThan(1.5)
        expect(Math.abs((await switchButton.boundingBox())!.y - switchAt)).toBeLessThan(1)
        expect(await headerIsOnTop(table), `header on top at ${position}`).toBe(true)
        // Every row in view is rendered, in order.
        await expect.poll(async () => {
          const periods = await periodsShowing(table)
          return periods.length > 5 && periods.every((period, index) => period === periods[0]! + index)
        }, { message: `rows rendered at ${position}` }).toBe(true)
      }
      await expect.poll(async () => (await periodsShowing(table)).at(-1)).toBeGreaterThanOrEqual(359)
      await expect(table.locator('tr[aria-rowindex="361"]')).toBeInViewport({ ratio: 1 })
    })
  }

  // 031: the rows drawn are placed by arithmetic, so each must be exactly 40 px from the next.
  for (const width of [320, 1440]) {
    test(`mortgages schedule rows are exactly 40 px apart at ${width} px [${theme}]`, async ({ page }) => {
      await page.setViewportSize({ width, height: 800 })
      await open(page, { actualBalances: true })
      const table = scheduleList.table(page)
      await scrollListToMiddle(page, scheduleList)

      const pitches = await table.evaluate((element) => {
        const tops = Array.from(element.querySelectorAll('tbody tr[aria-rowindex]'))
          .map((row) => row.getBoundingClientRect().top)
        return tops.slice(1).map((top, index) => top - tops[index]!)
      })

      expect(pitches.length).toBeGreaterThan(10)
      for (const pitch of pitches) expect(pitch).toBeCloseTo(40, 1)
    })
  }

  test(`mortgages schedule wheel and keys scroll the page and its rows [${theme}]`, async ({ page }) => {
    await open(page)
    const table = scheduleList.table(page)
    const { rest } = await pinnedRange(page, scheduleList)
    const main = page.locator('main')
    const box = (await main.boundingBox())!
    await page.mouse.move(box.x + box.width / 2, box.y + box.height - 60)

    for (let step = 1; step <= 10; step += 1) {
      await page.mouse.wheel(0, 300)
      await expect.poll(async () => (await pinGeometry(table)).scrollTop).toBeGreaterThanOrEqual(step * 300 - 1)
      await nextFrames(page)
      const at = await pinGeometry(table)
      expect(Math.abs(at.listScrollTop - Math.max(at.scrollTop - rest.cardTop, 0))).toBeLessThan(1.5)
    }

    const before = await pinGeometry(table)
    await table.evaluate((element) => (element.parentElement as HTMLElement).focus({ preventScroll: true }))
    await page.keyboard.press('PageDown')
    await expect.poll(async () => (await pinGeometry(table)).listScrollTop).toBeGreaterThan(before.listScrollTop + 100)
    expect(Math.abs((await pinGeometry(table)).cardTop)).toBeLessThan(1)
  })

  test(`mortgages schedule scrolls sideways within its stopped card at 320 px [${theme}]`, async ({ page }) => {
    await page.setViewportSize({ width: 320, height: 800 })
    await open(page, { actualBalances: true })
    const table = scheduleList.table(page)
    await scrollListToMiddle(page, scheduleList)
    const before = await pinGeometry(table)

    await table.evaluate((element) => (element.parentElement as HTMLElement).focus({ preventScroll: true }))
    await page.keyboard.press('ArrowRight')
    await expect.poll(() => table.evaluate((element) => element.parentElement!.scrollLeft)).toBeGreaterThan(0)
    const sideways = await table.evaluate((element) => {
      element.parentElement!.scrollLeft = element.parentElement!.scrollWidth
      const main = element.closest('main')!
      return { list: element.parentElement!.scrollLeft, panel: main.scrollWidth - main.clientWidth }
    })
    expect(sideways.list).toBeGreaterThan(0)
    expect(sideways.panel, 'only the list scrolls sideways').toBeLessThanOrEqual(0)
    await settle(page)

    await expect.poll(() => table.evaluate((element) => {
      const edges = (cells: NodeListOf<Element>) => JSON.stringify(Array.from(cells).map((cell) => {
        const box = cell.getBoundingClientRect()
        return [Math.round(box.left), Math.round(box.right)]
      }))
      const row = element.querySelector('tbody tr[aria-rowindex]')!
      return edges(element.querySelectorAll('thead th')) === edges(row.querySelectorAll('td'))
    })).toBe(true)
    const after = await pinGeometry(table)
    expect(after.scrollTop).toBe(before.scrollTop)
    expect(Math.abs(after.cardTop)).toBeLessThan(1)
    expect(await headerIsOnTop(table)).toBe(true)
    await expectNoHorizontalScroll(page)
    await expectNoViolations(page)
  })

  test(`mortgages chart card scrolls with the page, and the schedule stops again [${theme}]`, async ({ page }) => {
    await open(page)
    await scrollListToMiddle(page, scheduleList)

    await timelineGroup(page).getByRole('button', { name: 'Show Burndown Chart' }).click()
    await expect(timelineGroup(page).getByRole('img', { name: /balance over time/i })).toBeVisible()
    const chartCard = () => timelineGroup(page).evaluate((card) => ({
      position: getComputedStyle(card).position,
      spacer: card.nextElementSibling!.getBoundingClientRect().height,
    }))
    await expect.poll(chartCard).toEqual({ position: 'static', spacer: 0 })

    await timelineGroup(page).getByRole('button', { name: 'Show Amortization Schedule' }).click()
    await scrollListToMiddle(page, scheduleList)
  })

  test(`mortgages schedule that fits scrolls as an ordinary card [${theme}]`, async ({ page }) => {
    await open(page, { mortgages: 'short' })
    const table = scheduleList.table(page)
    await expect(table.getByRole('row')).toHaveCount(7)
    await nextFrames(page)
    const rest = await pinGeometry(table)
    expect(rest.hidden).toBe(0)

    await scrollPanelTo(page, rest.maxScrollTop)

    const end = await pinGeometry(table)
    expect(Math.abs(end.cardTop - (rest.cardTop - rest.maxScrollTop))).toBeLessThan(1.5)
  })

  test(`mortgages longest schedule reaches its middle and last rows [${theme}]`, async ({ page }) => {
    await open(page, { mortgages: 'longest' })
    const table = scheduleList.table(page)
    const { start, end } = await pinnedRange(page, scheduleList)

    for (const position of [Math.round((start + end) / 2), end]) {
      await scrollPanelTo(page, position)
      await expect.poll(async () => {
        const periods = await periodsShowing(table)
        return periods.length > 5 && periods.every((period, index) => period === periods[0]! + index)
      }, { message: `rows rendered at ${position}` }).toBe(true)
      expect(Math.abs((await pinGeometry(table)).cardTop)).toBeLessThan(1)
    }

    await expect(table.locator('tr[aria-rowindex="417001"]')).toBeInViewport({ ratio: 1 })
  })

  test(`mortgages schedule on a short screen scrolls as an ordinary page [${theme}]`, async ({ page }) => {
    await page.setViewportSize({ width: 1024, height: 330 })
    await open(page)
    const table = scheduleList.table(page)
    await nextFrames(page)
    const rest = await pinGeometry(table)
    expect(rest.hidden).toBe(0)

    await scrollPanelTo(page, rest.cardTop + 2000)

    expect(Math.abs((await pinGeometry(table)).cardTop + 2000)).toBeLessThan(1.5)
    await expect.poll(async () => (await table.getByRole('row').count()) > 5).toBe(true)
    await expect(table.locator('tr[aria-rowindex="52"]')).toBeAttached()
  })
}

// The schedule renders only the rows in view; replacing them must never move the content panel by itself.
test('mortgages schedule stays where it is scrolled to', async ({ page }) => {
  await reachState(page, stateNamed('mortgages-timeline-schedule'), 'Light')
  const main = page.locator('main')
  await expect(timelineGroup(page).getByRole('table')).toBeVisible()
  await settle(page)
  await main.evaluate((element) => {
    const positions: number[] = []
    Object.assign(window, { positions })
    element.addEventListener('scroll', () => positions.push(Math.round(element.scrollTop)))
  })
  const positions = () => page.evaluate(() => (window as unknown as { positions: number[] }).positions.splice(0))
  const scrollTop = () => main.evaluate((element) => Math.round(element.scrollTop))

  // Ordinary wheel steps only ever move down, and end where they add up to.
  await main.hover()
  for (let step = 1; step <= 20; step += 1) {
    await page.mouse.wheel(0, 100)
    await expect.poll(scrollTop).toBeGreaterThanOrEqual(step * 100)
    await settle(page)
  }
  await page.waitForTimeout(500)
  const wheeled = await positions()
  expect(wheeled).toEqual([...wheeled].sort((a, b) => a - b))
  expect(await scrollTop()).toBe(2000)

  // A jump well past the rendered rows, as dragging the scrollbar makes, holds its position.
  await main.evaluate((element) => { element.scrollTop = 8000 })
  await page.waitForTimeout(500)
  expect(await positions()).toEqual([8000])
  await expect(timelineGroup(page).locator('tr[aria-rowindex="200"]')).toBeInViewport()
})

for (const theme of ['Light', 'Dark'] as const) {
  test(`surface lightness [${theme}]`, async ({ page }) => {
    await mockApi(page, { theme })
    await gotoAccounts(page)
    await expectTheme(page, theme)
    await expect(page.getByRole('heading', { name: 'Your Accounts' })).toBeVisible()
    await settle(page)
    const lightness = await page.evaluate(() => {
      const luminance = (value: string) => {
        const [r = 0, g = 0, b = 0] = (value.match(/\d+(\.\d+)?/g) ?? []).slice(0, 3).map(Number).map((channel) => {
          const v = channel / 255
          return v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4
        })
        return 0.2126 * r + 0.7152 * g + 0.0722 * b
      }
      const backgroundOf = (element: Element | null | undefined) =>
        element ? luminance(getComputedStyle(element).backgroundColor) : Number.NaN
      const background = (selector: string) => backgroundOf(document.querySelector(selector))
      return {
        // The navigation is transparent; its canvas comes from the backing layer rendered just before it.
        canvas: backgroundOf(document.querySelector('nav[aria-label="Primary"]')?.previousElementSibling),
        content: background('main'),
        card: background('[data-slot="card"]'),
        raised: background('#account-description')
          || luminance(getComputedStyle(document.querySelector('#account-description')!.parentElement!).backgroundColor),
      }
    })
    expect(Object.values(lightness).every((value) => Number.isFinite(value))).toBe(true)
    if (theme === 'Dark') {
      expect(lightness.canvas).toBeLessThan(lightness.content)
      expect(lightness.content).toBeLessThan(lightness.card)
      expect(lightness.card).toBeLessThan(lightness.raised)
    } else {
      expect(lightness.content).toBeLessThan(lightness.canvas)
      expect(lightness.raised).toBeLessThan(lightness.canvas)
      expect(lightness.canvas).toBeCloseTo(lightness.card, 5)
    }
  })
}

// 033: one box holds the description and, on the line beneath, the available balance date, amount
// and Save; the Available Balances list takes a third of the row beside the transactions. On a
// narrow screen they stack in reading order.
for (const theme of ['Light', 'Dark'] as const) {
  const boxes = async (page: Page) => {
    const [section, form, description, date, amount, save, transactions, balances] = await Promise.all([
      page.getByRole('region', { name: 'Account Details' }),
      balanceForm(page),
      page.getByLabel('Account Description'),
      balanceForm(page).getByLabel('Available Balance Date'),
      balanceAmount(page),
      saveAccount(page),
      transactionsTable(page).locator('xpath=ancestor::*[@data-slot="card"]'),
      balancesTable(page).locator('xpath=ancestor::*[@data-slot="card"]'),
    ].map(async (locator) => (await locator.boundingBox())!))
    return {
      section: section!, form: form!, description: description!, date: date!, amount: amount!, save: save!,
      transactions: transactions!, balances: balances!,
    }
  }
  const expectOneBox = async (page: Page) => {
    const { section, form, description, date, amount, save } = await boxes(page)
    expect(Math.abs(form.width - section.width)).toBeLessThan(1)
    // The description on top; date, amount and Save beneath it on one line, Save at the right.
    expect(date.y).toBeGreaterThanOrEqual(description.y + description.height)
    for (const field of [amount, save]) expect(Math.abs(field.y - date.y)).toBeLessThan(1)
    expect(amount.x).toBeGreaterThan(date.x + date.width)
    expect(save.x).toBeGreaterThan(amount.x + amount.width)
  }
  const open = async (page: Page, width: number) => {
    await page.setViewportSize({ width, height: 900 })
    await mockApi(page, { theme })
    await gotoAccounts(page)
    await openAccountDetails(page)
    await expectTheme(page, theme)
    await settle(page)
  }

  test(`available balances stack under the transactions at 1024 px, so those keep their width [${theme}]`, async ({ page }) => {
    await open(page, 1024)
    const { section, transactions, balances } = await boxes(page)

    await expectOneBox(page)
    expect(Math.abs(transactions.width - section.width)).toBeLessThan(1)
    expect(balances.y).toBeGreaterThanOrEqual(transactions.y + transactions.height)
    await expectNoHorizontalScroll(page)
  })

  for (const width of [1280, 1440, 1920]) {
    test(`one account box, and the available balances list takes a third of the row at ${width} px [${theme}]`, async ({ page }) => {
      await open(page, width)
      const { section, transactions, balances } = await boxes(page)

      await expectOneBox(page)
      expect(Math.abs(transactions.y - balances.y)).toBeLessThan(1)
      expect(balances.x).toBeGreaterThan(transactions.x + transactions.width)
      // Together they fill the row: the transactions take what the balances' third leaves.
      expect(Math.abs(transactions.x - section.x)).toBeLessThan(1)
      expect(Math.abs(balances.x + balances.width - section.x - section.width)).toBeLessThan(1)
      expect(Math.abs(balances.width - section.width / 3)).toBeLessThan(1)
      // No cell is squeezed onto a second line, and nothing scrolls sideways.
      const rows = await balancesTable(page).locator('tbody tr').evaluateAll(
        (elements) => elements.map((element) => element.getBoundingClientRect().height),
      )
      for (const height of rows) expect(height).toBeLessThan(60)
      await expectNoHorizontalScroll(page)
    })
  }

  test(`account box and lists stack in reading order at 320 px [${theme}]`, async ({ page }) => {
    await open(page, 320)
    const { form, description, date, amount, save, transactions, balances } = await boxes(page)

    // The date, amount and Save wrap under each other inside the box.
    expect(date.y).toBeGreaterThanOrEqual(description.y + description.height)
    expect(amount.y).toBeGreaterThanOrEqual(date.y + date.height)
    expect(save.y).toBeGreaterThanOrEqual(amount.y + amount.height)
    for (const field of [description, date, amount, save]) {
      expect(field.x + field.width).toBeLessThanOrEqual(form.x + form.width)
    }
    expect(transactions.y).toBeGreaterThanOrEqual(form.y + form.height)
    expect(balances.y).toBeGreaterThanOrEqual(transactions.y + transactions.height)
    // 044: the wrapped Delete Account stays right aligned inside the box.
    const line = (await page.getByTestId('available-balance-line').boundingBox())!
    const remove = (await page.getByRole('button', { name: 'Delete Account' }).boundingBox())!
    expect(remove.y).toBeGreaterThanOrEqual(amount.y + amount.height)
    expect(Math.abs(remove.x + remove.width - (line.x + line.width))).toBeLessThanOrEqual(1)
    expect(remove.x).toBeGreaterThanOrEqual(line.x)
    await expectNoHorizontalScroll(page)
    await expectNoViolations(page)
  })
}

test('account screens are left aligned: accounts capped, details and import full width', async ({ page }) => {
  await page.setViewportSize({ width: 1920, height: 900 })
  await mockApi(page)
  await gotoAccounts(page)

  const expectLeftAligned = async (name: string, width: 'readable' | 'full') => {
    const panel = page.getByRole('main')
    const section = panel.getByRole('region', { name })
    await expect(section).toBeVisible()
    await settle(page)
    const sectionBox = (await section.boundingBox())!
    // The panel's inner edges: clientWidth leaves out any scrollbar.
    const inner = await panel.evaluate((element) => {
      const style = getComputedStyle(element)
      const left = parseFloat(style.paddingLeft)
      return {
        x: element.getBoundingClientRect().x + left,
        width: element.clientWidth - left - parseFloat(style.paddingRight),
      }
    })
    expect(sectionBox.x).toBeCloseTo(inner.x, 0)
    expect(sectionBox.width).toBeCloseTo(width === 'full' ? inner.width : 1024, 0)
  }

  await expectLeftAligned('Your Accounts', 'readable')
  await openAccountDetails(page)
  await expectLeftAligned('Account Details', 'full')
  await page.getByRole('button', { name: 'Import Transactions' }).click()
  await expectLeftAligned('Import Transactions', 'full')
})

// WEB-001 reflow (WCAG 2.2 SC 1.4.10): the logo and the header controls never cover each other.
for (const theme of ['Light', 'Dark'] as const) {
  // The last case makes the header taller and wider with the theme load error.
  for (const { width, themeLoadFails } of [
    ...[320, 480, 768, 1024].map((width) => ({ width, themeLoadFails: false })),
    { width: 1024, themeLoadFails: true },
  ]) {
    const suffix = themeLoadFails ? ' with a theme error' : ''
    test(`header logo and controls do not overlap at ${width} px${suffix} [${theme}]`, async ({ page }) => {
      await page.setViewportSize({ width, height: 800 })
      await mockApi(page, { theme, themeLoadFails })
      await gotoAccounts(page)
      if (themeLoadFails) {
        // A failed load leaves Light active, so Dark is applied by hand.
        await expect(page.getByText('Your saved theme could not be loaded.')).toBeVisible()
        if (theme === 'Dark') await forceDark(page)
      } else {
        await expectTheme(page, theme)
      }
      await expect(page.getByRole('heading', { name: 'Your Accounts' })).toBeVisible()
      await settle(page)

      const parts: Array<[string, Locator]> = [
        ['logo', page.getByRole('img', { name: 'Clutch' })],
        ['Theme', page.getByRole('combobox', { name: 'Theme' })],
        ['Import Limits', page.getByRole('button', { name: 'Import Limits' })],
        ['Sign Out', page.getByRole('button', { name: 'Sign Out' })],
        ['Toggle navigation', page.getByRole('button', { name: 'Toggle navigation' })],
      ]
      const boxes = await Promise.all(parts.map(async ([name, locator]) => ({ name, ...(await locator.boundingBox())! })))
      const contentTop = (await page.getByRole('main').boundingBox())!.y

      const problems = boxes.flatMap((box, index) => [
        ...(box.x < 0 || box.x + box.width > width + 0.5 ? [`${box.name} is cut off sideways`] : []),
        ...(box.name !== 'Toggle navigation' && box.y + box.height > contentTop + 0.5 ? [`${box.name} covers the content panel`] : []),
        ...boxes.slice(index + 1)
          .filter((other) => box.x < other.x + other.width - 0.5 && other.x < box.x + box.width - 0.5
            && box.y < other.y + other.height - 0.5 && other.y < box.y + box.height - 0.5)
          .map((other) => `${box.name} overlaps ${other.name}`),
      ])
      expect(problems).toEqual([])
      await expectNoHorizontalScroll(page)
    })
  }
}

test('switching theme while the delete dialog is open updates its surface', async ({ page }) => {
  const state = states.find((candidate) => candidate.name === 'delete-transaction-dialog')!
  await reachState(page, state, 'Light')
  const popup = page.locator('[data-slot="dialog-popup"]')
  const before = await popup.evaluate((element) => getComputedStyle(element).backgroundColor)
  await page.evaluate(() => document.documentElement.classList.add('dark'))
  await expect.poll(() => popup.evaluate((element) => getComputedStyle(element).backgroundColor)).not.toBe(before)
})

function firstDurationMs(value: string): number {
  const first = value.split(',')[0]?.trim() ?? '0s'
  return first.endsWith('ms') ? parseFloat(first) : parseFloat(first) * 1000
}

test('navigation and dialog transitions are short with reduced motion', async ({ page }) => {
  const state = states.find((candidate) => candidate.name === 'delete-transaction-dialog')!
  await reachState(page, state, 'Light')
  const nav = page.locator('nav[aria-label="Primary"]')
  const popup = page.locator('[data-slot="dialog-popup"]')
  expect(firstDurationMs(await nav.evaluate((element) => getComputedStyle(element).transitionDuration))).toBeLessThan(50)
  expect(firstDurationMs(await popup.evaluate((element) => getComputedStyle(element).transitionDuration))).toBeLessThan(50)
})

test('navigation and dialog transitions last 150 to 250ms without reduced motion', async ({ browser }, testInfo) => {
  const viewport = testInfo.project.use.viewport ?? { width: 1280, height: 720 }
  const context = await browser.newContext({ reducedMotion: 'no-preference', viewport, baseURL: testInfo.project.use.baseURL })
  const page = await context.newPage()
  try {
    const state = states.find((candidate) => candidate.name === 'delete-transaction-dialog')!
    await reachState(page, state, 'Light')
    const nav = page.locator('nav[aria-label="Primary"]')
    const popup = page.locator('[data-slot="dialog-popup"]')
    for (const duration of [
      firstDurationMs(await nav.evaluate((element) => getComputedStyle(element).transitionDuration)),
      firstDurationMs(await popup.evaluate((element) => getComputedStyle(element).transitionDuration)),
    ]) {
      expect(duration).toBeGreaterThanOrEqual(150)
      expect(duration).toBeLessThanOrEqual(250)
    }
  } finally {
    await context.close()
  }
})

test.describe('Persistent toasts (029)', () => {
  for (const width of [320, 1280]) {
    test(`regular toasts sit above the persistent one at the toast edge at ${width} px`, async ({ page }) => {
      await page.setViewportSize({ width, height: 800 })
      await mockApi(page, { theme: 'Light', asset: 'expiring' })
      await gotoAccounts(page)
      await showBothToastStacks(page)

      const regular = (await regularToasts(page).getByRole('status').boundingBox())!
      const persistent = (await persistentToasts(page).getByRole('status').boundingBox())!
      expect(regular.y + regular.height).toBeLessThanOrEqual(persistent.y)
      expect(persistent.y + persistent.height).toBeGreaterThan(800 * 0.8)
      expect(persistent.y + persistent.height).toBeLessThanOrEqual(800)
      const centre = (persistent.x + persistent.width / 2) / width
      if (width >= 768) expect(centre).toBeGreaterThan(0.7)
      else expect(Math.abs(centre - 0.5)).toBeLessThan(0.05)
      await expectNoHorizontalScroll(page)

      // The regular toast leaves on its own; the persistent one stays until dismissed.
      await page.mouse.move(5, 5)
      await expect(regularToasts(page).getByRole('status')).toHaveCount(0, { timeout: 10_000 })
      await expect(persistentToasts(page).getByRole('status')).toBeVisible()
      await persistentToasts(page).getByRole('button', { name: 'Dismiss' }).click()
      await expect(persistentToasts(page).getByRole('status')).toHaveCount(0)
    })
  }
})

test.describe('Mortgages layout and motion', () => {
  test('the toast is bottom-right on desktop and bottom-centre at 320 px, with no animation under reduced motion', async ({ page }) => {
    await mockApi(page, { theme: 'Light', mortgages: 'empty' })
    for (const width of [1280, 320]) {
      await page.setViewportSize({ width, height: 800 })
      await gotoAccounts(page)
      await openAccountMortgage(page)
      await fillNewMortgage(page)
      await mortgageForm(page).getByRole('button', { name: 'Save', exact: true }).click()
      const toast = page.getByRole('status').filter({ hasText: 'Mortgage saved' })
      await expect(toast).toBeVisible()
      const box = await toast.boundingBox()
      expect(box).not.toBeNull()
      const viewport = page.viewportSize()!
      const centre = (box!.x + box!.width / 2) / viewport.width
      if (width >= 768) {
        expect(box!.x + box!.width).toBeGreaterThan(viewport.width * 0.8)
        expect(centre).toBeGreaterThan(0.7)
      } else {
        expect(Math.abs(centre - 0.5)).toBeLessThan(0.05)
      }
      expect(box!.y + box!.height).toBeGreaterThan(viewport.height * 0.8)
      const styles = await toast.evaluate((element) => {
        const style = getComputedStyle(element)
        return { transition: style.transitionDuration, animation: style.animationName }
      })
      expect(firstDurationMs(styles.transition)).toBeLessThan(50)
      expect(styles.animation).toBe('none')
      expect(await page.evaluate(() => document.querySelectorAll('.animate-spin').length)).toBe(0)
    }
  })

  for (const width of [320, 1280]) {
    test(`with 10 mortgages the cards stack and the page does not scroll sideways at ${width} px`, async ({ page }) => {
      await page.setViewportSize({ width, height: 800 })
      await mockApi(page, { theme: 'Light', mortgages: 'many' })
      await gotoAccounts(page)
      await openMortgages(page)
      await expect(timelineGroup(page)).toHaveCount(10)
      await expect(page.getByRole('navigation', { name: 'Mortgages' })).toHaveCount(0)
      await expectNoHorizontalScroll(page)
    })
  }

  test('each Amortization Schedule card spans the content width with its switch top right at 320 px and 1280 px (019 FR-001, FR-003, SC-001)', async ({ page }) => {
    await mockApi(page, { theme: 'Light', mortgages: 'two' })
    for (const width of [320, 1280]) {
      await page.setViewportSize({ width, height: 1000 })
      await gotoAccounts(page)
      await openMortgages(page)
      const cards = timelineGroup(page)
      await expect(cards).toHaveCount(2)
      await expect(page.getByRole('heading', { name: 'Mortgage Burndown' })).toHaveCount(0)

      // Titled by account, stacked at the same width, one below the other.
      const group = cards.first()
      await expect(group.getByRole('heading')).toHaveText(`${longMortgageName} Amortization Schedule`)
      await expect(cards.nth(1).getByRole('heading')).toHaveText('Mortgage 2 Amortization Schedule')
      const groupBox = (await group.boundingBox())!
      const nextBox = (await cards.nth(1).boundingBox())!
      expect(Math.abs(groupBox.width - nextBox.width)).toBeLessThan(2)
      expect(Math.abs(groupBox.x - nextBox.x)).toBeLessThan(2)
      expect(nextBox.y).toBeGreaterThan(groupBox.y + groupBox.height - 1)

      // The switch is at the group's top right, level with the title's top (card standard, style guide §2).
      for (const name of ['Show Amortization Schedule', 'Show Burndown Chart']) {
        const button = group.getByRole('button', { name })
        await expect(button).toBeInViewport()
        const groupBox = (await group.boundingBox())!
        const buttonBox = (await button.boundingBox())!
        const titleBox = (await group.getByRole('heading').boundingBox())!
        expect(buttonBox.width).toBeCloseTo(buttonBox.height, 0)
        expect(groupBox.x + groupBox.width - (buttonBox.x + buttonBox.width)).toBeLessThanOrEqual(24)
        expect(Math.abs(buttonBox.y - titleBox.y)).toBeLessThan(2)
        // The title starts at the card's padding, as on every other card.
        expect(titleBox.y - groupBox.y).toBeLessThanOrEqual(21)

        // Never both views.
        const charts = await group.getByRole('img', { name: /balance over time/i }).count()
        const tables = await group.getByRole('table').count()
        expect(charts + tables).toBe(1)
        await expectNoHorizontalScroll(page)
        await button.click()
      }
    }
  })

  test('the switch tooltip stays while the pointer is over it and Escape dismisses it (SC 1.4.13)', async ({ page }) => {
    await mockApi(page, { theme: 'Light' })
    await gotoAccounts(page)
    await openMortgages(page)
    const button = page.getByRole('button', { name: 'Show Amortization Schedule' })
    await button.hover()
    const tooltip = timelineTooltip(page)
    await expect(tooltip).toHaveText('Show Amortization Schedule')

    const box = (await tooltip.boundingBox())!
    await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2, { steps: 5 })
    await page.waitForTimeout(500)
    await expect(tooltip).toBeVisible()

    await page.keyboard.press('Escape')
    await expect(tooltip).toHaveCount(0)
  })

  test('the tooltip has no motion under reduced motion', async ({ page }) => {
    await mockApi(page, { theme: 'Light' })
    await gotoAccounts(page)
    await openMortgages(page)
    await page.getByRole('button', { name: 'Show Amortization Schedule' }).hover()
    const tooltip = timelineTooltip(page)
    await expect(tooltip).toBeVisible()
    expect(firstDurationMs(await tooltip.evaluate((element) => getComputedStyle(element).transitionDuration))).toBeLessThan(50)
  })

  test('waits 2 s for a saved view that does not answer, then shows Burndown within 250 ms (019 SC-006)', async ({ page }) => {
    const mock = await mockApi(page, { theme: 'Light', loanPayoffTimeline: 'delay' })
    await page.addInitScript(() => {
      const record = () => {
        if (!('timelineShownAt' in window) && document.querySelector('svg[aria-label^="Line chart of the mortgage balance"]')) {
          Object.assign(window, { timelineShownAt: Date.now() })
        }
      }
      new MutationObserver(record).observe(document, { childList: true, subtree: true })
    })
    await gotoAccounts(page)
    await openMortgages(page)

    await expect(timelineGroup(page).getByRole('img', { name: /balance over time/i })).toBeVisible({ timeout: 4000 })
    const shownAt = await page.evaluate(() => (window as unknown as { timelineShownAt: number }).timelineShownAt)
    expect(mock.loanPayoffTimelineRequestedAt).toBeDefined()
    // The request is abandoned 2,000 ms after it starts (it reaches the route a few ms later);
    // the chart then renders within the 250 ms allowance.
    const elapsed = shownAt - mock.loanPayoffTimelineRequestedAt!
    expect(elapsed).toBeGreaterThanOrEqual(1950)
    expect(elapsed).toBeLessThanOrEqual(2250)
    await expect(timelineGroup(page).getByRole('table')).toHaveCount(0)
  })

  for (const width of [320, 1280]) {
    test(`Interest Rates: value and button layout, 60-row dialog scrolling and focus at ${width} px`, async ({ page }) => {
      await page.setViewportSize({ width, height: 700 })
      const mock = await mockApi(page, { theme: 'Light', mortgages: 'one-rate' })
      await gotoAccounts(page)
      await openAccountMortgage(page)
      const form = mortgageForm(page)

      // SC-001: the Mortgage Details group is the same height with 1 and 60 changes.
      const oneHeight = (await form.boundingBox())!.height
      mock.mortgages = 'rates'
      await gotoAccounts(page)
      await openAccountMortgage(page)
      expect((await form.boundingBox())!.height).toBeCloseTo(oneHeight, 0)

      // The Interest Rates and Save buttons share a line; neither is clipped.
      const button = page.getByRole('button', { name: 'Interest Rates' })
      const save = form.getByRole('button', { name: 'Save' })
      const buttonBox = (await button.boundingBox())!
      const saveBox = (await save.boundingBox())!
      for (const box of [buttonBox, saveBox]) {
        expect(box.x).toBeGreaterThanOrEqual(0)
        expect(box.x + box.width).toBeLessThanOrEqual(width)
      }
      expect(Math.abs(saveBox.y - buttonBox.y)).toBeLessThan(1)
      expect(saveBox.x).toBeGreaterThanOrEqual(buttonBox.x + buttonBox.width)
      expect(await button.evaluate((element) => element.scrollWidth <= element.clientWidth)).toBe(true)

      // 60 rows: the list scrolls inside the dialog and the add inputs stay visible.
      await button.click()
      const dialog = rateDialog(page)
      await expect(dialog).toBeVisible()
      const list = dialog.getByRole('region', { name: 'Interest Rate Changes' })
      expect(await list.evaluate((element) => element.scrollHeight > element.clientHeight)).toBe(true)
      const header = list.locator('thead')
      const headerTop = (await header.boundingBox())!.y
      await list.evaluate((element) => { element.scrollTop = element.scrollHeight })
      // 031: the column header is held while the rows move.
      expect((await header.boundingBox())!.y).toBeCloseTo(headerTop, 0)
      await expect(dialog.getByLabel('New Interest Rate')).toBeInViewport()
      await expect(dialog.getByRole('button', { name: 'Add', exact: true })).toBeInViewport()
      await expect(dialog.getByRole('button', { name: 'Close' })).toBeInViewport()
      await expectNoHorizontalScroll(page)

      // Focus trap wraps both ways (FR-004).
      const close = dialog.getByRole('button', { name: 'Close' })
      const removes = dialog.getByRole('button', { name: /^Remove / })
      await removes.last().focus()
      await page.keyboard.press('Tab')
      await expect(close).toBeFocused()
      await page.keyboard.press('Shift+Tab')
      await expect(removes.last()).toBeFocused()

      // After a remove focus is on the dialog itself; the next Tab reaches Close (FR-005).
      // The Opening Rate (first row) cannot be removed while other rows exist.
      await removes.nth(1).click()
      await expect(dialog).toBeFocused()
      await page.keyboard.press('Tab')
      await expect(close).toBeFocused()

      // Escape closes and returns focus to Interest Rates.
      await page.keyboard.press('Escape')
      await expect(dialog).toHaveCount(0)
      await expect(button).toBeFocused()
    })
  }

  for (const scheme of ['light', 'dark'] as const) {
    test(`System theme: the Interest Rates dialog passes the checks with an emulated ${scheme} scheme`, async ({ page }) => {
      await page.emulateMedia({ colorScheme: scheme })
      await mockApi(page, { theme: 'System' })
      await gotoAccounts(page)
      await openAccountMortgage(page)
      await openRateDialog(page)
      await expectTheme(page, scheme === 'dark' ? 'Dark' : 'Light')
      await runChecks(page, `mortgages-rate-dialog-system-${scheme}`, scheme === 'dark' ? 'Dark' : 'Light')
    })
  }

  for (const scheme of ['light', 'dark'] as const) {
    test(`System theme follows an emulated ${scheme} colour scheme on the Mortgages screen`, async ({ page }) => {
      await page.emulateMedia({ colorScheme: scheme })
      await mockApi(page, { theme: 'System' })
      await gotoAccounts(page)
      await openMortgages(page)
      await expect(timelineGroup(page)).toBeVisible()
      await expectTheme(page, scheme === 'dark' ? 'Dark' : 'Light')
      await runChecks(page, `mortgages-system-${scheme}`, scheme === 'dark' ? 'Dark' : 'Light')
    })
  }
})

// 053: the name column is as wide as its names, until the description is down to its 12rem minimum.
for (const theme of ['Light', 'Dark'] as const) {
  const stem = 'Employee Stock Purchase Plan shares held with the Registry for the Family Trust, Grant Number '
  const longNames = [`${stem}One 2024`, `${stem}Two 2025`].map((name) => name.padEnd(100, 's').slice(0, 100))
  const longList = {
    ...assetList,
    assets: [
      savingsRow,
      ...longNames.map((name, index) => ({
        ...assetList.assets[1]!, id: `550e8400-e29b-41d4-a716-44665544060${index}`, name,
        description: 'Held for the long term. '.repeat(21).slice(0, 500),
      })),
    ],
  }
  const shortList = { ...assetList, assets: [savingsRow, ...assetList.assets.slice(2)] }

  const open = async (page: Page, width: number, list: typeof assetList) => {
    await page.setViewportSize({ width, height: 900 })
    await mockApi(page, { theme })
    await page.route((url) => url.pathname === '/api/assets', (route) => route.fulfill({ json: list }))
    // The navigation is collapsed on a narrow screen, so the width is set before and kept after opening.
    await page.setViewportSize({ width: 1280, height: 900 })
    await gotoAccounts(page)
    await openAssets(page)
    await page.setViewportSize({ width, height: 900 })
    await expectTheme(page, theme)
    await expect(page.getByRole('row', { name: /^Total / })).toBeAttached()
    await settle(page)
  }
  const measure = (name: Locator) => name.evaluate((element) => ({
    width: element.getBoundingClientRect().width,
    height: element.getBoundingClientRect().height,
    cut: element.scrollWidth > element.clientWidth,
    overflow: getComputedStyle(element).textOverflow,
  }))
  const expectRowsIntact = async (page: Page, name: string) => {
    const row = page.getByTitle(name, { exact: true }).locator('xpath=ancestor::tr')
    const valuation = row.getByRole('cell').nth(2).locator('span').first()
    expect((await valuation.boundingBox())!.height).toBeLessThan(30)
    expect(await row.getByRole('cell').nth(2).evaluate((element) => getComputedStyle(element).textAlign)).toBe('right')
    const edit = (await row.getByRole('button', { name: /^Edit / }).boundingBox())!
    const remove = (await row.getByRole('button', { name: /^Delete / }).boundingBox())!
    expect(Math.abs(edit.y - remove.y)).toBeLessThan(1)
    expect(remove.x).toBeGreaterThan(edit.x)
  }
  /** The name column is its padding and its widest name (with any label): spare width goes elsewhere. */
  const expectNameColumnFits = async (page: Page, names: string[]) => {
    const content = await Promise.all(names.map((name) => page.getByTitle(name, { exact: true }).evaluate((element) => {
      const range = document.createRange()
      range.selectNodeContents(element)
      const label = element.nextElementSibling
      return range.getBoundingClientRect().width + (label ? label.getBoundingClientRect().width + 8 : 0)
    })))
    const cell = page.getByTitle(names[0]!, { exact: true }).locator('xpath=ancestor::td')
    expect((await cell.boundingBox())!.width - Math.max(...content)).toBeLessThan(28)
  }
  const expectSystemLabel = async (page: Page) => {
    const name = (await page.getByTitle('Savings', { exact: true }).boundingBox())!
    const label = (await page.getByRole('table').getByText('System', { exact: true }).boundingBox())!
    expect(label.height).toBeLessThan(30)
    expect(label.x).toBeGreaterThanOrEqual(name.x + name.width)
    expect(label.x - (name.x + name.width)).toBeLessThan(12)
    expect(Math.abs((label.y + label.height / 2) - (name.y + name.height / 2))).toBeLessThan(2)
    expect((await measure(page.getByTitle('Savings', { exact: true }))).cut).toBe(false)
  }

  test(`assets long names are shown in full at 1920 px [${theme}]`, async ({ page }) => {
    await open(page, 1920, longList)

    for (const name of longNames) {
      expect(name).toHaveLength(100)
      const box = await measure(page.getByTitle(name, { exact: true }))
      expect(box.cut).toBe(false)
      expect(box.height).toBeLessThan(30)
      await expectRowsIntact(page, name)
      await expect(page.getByRole('button', { name: `Delete ${name}`, exact: true })).toBeInViewport({ ratio: 1 })
    }
    await expectNameColumnFits(page, [...longNames, 'Savings'])
    await expectSystemLabel(page)
    await expectNoHorizontalScroll(page)
  })

  test(`assets long names grow until the description is at its minimum at 1280 px [${theme}]`, async ({ page }) => {
    await open(page, 1280, longList)

    for (const name of longNames) {
      const box = await measure(page.getByTitle(name, { exact: true }))
      expect(box.width).toBeGreaterThan(260)
      expect(box.cut).toBe(true)
      await expectRowsIntact(page, name)
    }
    const description = page.getByTitle(longList.assets[1]!.description!, { exact: true }).first()
    expect((await measure(description)).width).toBeGreaterThanOrEqual(191.5)
    const region = page.locator('div[role="region"][aria-label="Assets"]')
    expect(await region.evaluate((element) => element.scrollWidth - element.clientWidth)).toBeLessThanOrEqual(0)
    await expectSystemLabel(page)
  })

  for (const width of [1024, 320]) {
    test(`assets long names keep at least their old width on one line at ${width} px [${theme}]`, async ({ page }) => {
      await open(page, width, longList)

      for (const name of longNames) {
        const box = await measure(page.getByTitle(name, { exact: true }))
        expect(box.width).toBeGreaterThanOrEqual(223.5)
        expect(box.height).toBeLessThan(30)
        expect(box.cut).toBe(true)
        expect(box.overflow).toBe('ellipsis')
        await expectRowsIntact(page, name)
      }
      await expectSystemLabel(page)
      await expectNoHorizontalScroll(page)
    })
  }

  for (const width of [1024, 1920]) {
    test(`assets short names keep the actions in view without sideways scroll at ${width} px [${theme}]`, async ({ page }) => {
      await open(page, width, shortList)

      const region = page.locator('div[role="region"][aria-label="Assets"]')
      expect(await region.evaluate((element) => element.scrollWidth - element.clientWidth)).toBeLessThanOrEqual(0)
      await expectRowsIntact(page, 'Car')
      await expectNameColumnFits(page, ['Savings', 'Car', 'Shares'])
      await expect(page.getByRole('button', { name: 'Delete Car' })).toBeInViewport({ ratio: 1 })
      await expectSystemLabel(page)
      await expectNoHorizontalScroll(page)
    })
  }
}
