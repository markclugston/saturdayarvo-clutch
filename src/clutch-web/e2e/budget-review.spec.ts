import AxeBuilder from '@axe-core/playwright'
import { expect, test, type Locator, type Page } from '@playwright/test'

// 071 Budget Review & Manual Transaction Allocation against a mocked API that keeps its own state.

type Node = { id: string, parentId: string | null, name: string, depth: number }
type Tx = {
  id: string, date: string, description: string, amount: number, categoryId: string | null,
  /** The confidence percent of an automatic allocation; a categorised row without it is the user's own. */
  automatic?: number
  notes?: Note[]
}

type Note = { id: string, coverage: string, text: string, version: number }

type Relearn = {
  relearnId: string, state: string, phase: string | null, mlSkipped: boolean,
  done: number, total: number, skipped: number, endedAtUtc: string | null
}

const NODES: Node[] = [
  { id: 'food', parentId: null, name: 'Food', depth: 0 },
  { id: 'groceries', parentId: 'food', name: 'Groceries', depth: 1 },
  { id: 'produce', parentId: 'groceries', name: 'Produce', depth: 2 },
  { id: 'transport', parentId: null, name: 'Transport', depth: 0 },
  { id: 'fuel', parentId: 'transport', name: 'Fuel', depth: 1 },
]

const MONTH = '2026-11'

function fixtures(): Tx[] {
  return [
    { id: 't1', date: '2026-11-14', description: 'WOOLWORTHS 1234', amount: 56.4, categoryId: 'groceries', automatic: 100 },
    { id: 't2', date: '2026-11-12', description: 'FARM STAND', amount: 12.5, categoryId: 'produce' },
    { id: 't3', date: '2026-11-10', description: 'SERVO 4412', amount: 80, categoryId: null },
    { id: 't4', date: '2026-11-09', description: 'UNKNOWN SHOP', amount: 30, categoryId: null },
    { id: 't5', date: '2026-11-08', description: 'LUNCH', amount: 20, categoryId: 'food' },
  ]
}

const money = (value: number) => value.toFixed(2)

type Model = {
  transactions: Tx[]
  budgets: Map<string, string>
  delayAllocationMs: number
  /** The view revision the event stream reports; the engine raises it when it saves changes. */
  revision?: number
  /** Stands in for the engine after a manual move (074). */
  onAllocated?: (ids: string[], categoryId: string | null) => void
  /** The caller's relearn; none until one is started. */
  relearn?: Relearn
  /** Refuses the next note save as changed elsewhere (077). */
  noteConflict?: boolean
}

function subtree(id: string): string[] {
  const ids = [id]
  for (let index = 0; index < ids.length; index += 1) {
    ids.push(...NODES.filter((node) => node.parentId === ids[index]).map((node) => node.id))
  }
  return ids
}

function summary(model: Model, month: string) {
  const inMonth = model.transactions.filter((item) => item.date.startsWith(month))
  const totalOf = (items: Tx[]) => money(items.reduce((sum, item) => sum + item.amount, 0))
  const unallocated = inMonth.filter((item) => item.categoryId === null)
  return {
    month,
    unallocated: { total: totalOf(unallocated), count: unallocated.length },
    categories: NODES.map((node) => {
      const own = inMonth.filter((item) => item.categoryId === node.id)
      const all = inMonth.filter((item) => item.categoryId !== null && subtree(node.id).includes(item.categoryId))
      return {
        ...node,
        ownTotal: totalOf(own), ownCount: own.length, total: totalOf(all), count: all.length,
        budget: model.budgets.get(node.id) ?? null,
      }
    }),
  }
}

async function mockApi(page: Page, model: Model) {
  await page.route((url) => url.pathname.startsWith('/api/'), async (route) => {
    const request = route.request()
    const url = new URL(request.url())
    const path = url.pathname
    if (path === '/api/security/session') await route.fulfill({ json: { id: 'browser-user', roles: [] } })
    else if (path === '/api/preferences/navigation') await route.fulfill({ json: { state: 'Unpinned' } })
    else if (path === '/api/preferences/theme') await route.fulfill({ json: { mode: 'Light' } })
    else if (path === '/api/security/csrf-token') await route.fulfill({ json: { requestToken: 'test-token' } })
    else if (path === '/api/accounts') await route.fulfill({ json: [] })
    else if (path === '/api/dashboard/cash-at-bank-delta') await route.fulfill({ json: { months: [] } })
    else if (path === '/api/dashboard/properties') await route.fulfill({ json: { assets: [] } })
    else if (path === '/api/budget-review') {
      await route.fulfill({ json: summary(model, url.searchParams.get('month') ?? MONTH) })
    } else if (path === '/api/budget-review/events') {
      // One event per connection; the short retry reconnects as a long-lived stream would deliver.
      const revision = model.revision ?? 0
      await route.fulfill({
        contentType: 'text/event-stream',
        body: `retry: 200\nid: ${revision}\nevent: categorised\ndata: ${revision}\n\n${model.relearn ? `event: relearn\ndata: ${model.relearn.state.length}\n\n` : ''}`,
      })
    } else if (path === '/api/budget-review/relearn/cancel') {
      if (!model.relearn) await route.fulfill({ status: 409, json: { title: 'No Relearn In Progress' } })
      else {
        model.relearn = { ...model.relearn, state: 'Cancelling' }
        await route.fulfill({ status: 202, json: model.relearn })
      }
    } else if (path === '/api/budget-review/relearn') {
      if (request.method() === 'POST') {
        model.relearn = {
          relearnId: 'r1', state: 'Waiting', phase: null, mlSkipped: false, done: 0, total: 0, skipped: 0, endedAtUtc: null,
        }
        await route.fulfill({ status: 202, json: model.relearn })
      } else if (model.relearn) await route.fulfill({ json: model.relearn })
      else await route.fulfill({ status: 204 })
    } else if (path === '/api/budget-review/transactions') {
      const month = url.searchParams.get('month') ?? MONTH
      const category = url.searchParams.get('category')
      const items = model.transactions
        .filter((item) => item.date.startsWith(month))
        .filter((item) => item.categoryId === (category === 'unallocated' ? null : category))
        .sort((left, right) => right.date.localeCompare(left.date))
        .map((item) => ({
          id: item.id, transactionDate: item.date, description: item.description,
          amount: money(item.amount), accountDescription: 'Everyday', categoryId: item.categoryId,
          allocation: item.categoryId === null ? null : item.automatic === undefined ? 'Manual' : 'Automatic',
          confidencePercent: item.automatic ?? null,
          notes: item.notes ?? [], noteCoverages: ['Description', 'Merchant'],
        }))
      await route.fulfill({ json: { items } })
    } else if (path.startsWith('/api/budget-review/notes')) {
      if (model.noteConflict) {
        await route.fulfill({ status: 409, json: { title: 'This note was changed elsewhere', status: 409 } })
      } else if (request.method() === 'POST') {
        const body = request.postDataJSON() as { transactionId: string, coverage: string, text: string }
        const item = model.transactions.find((candidate) => candidate.id === body.transactionId)!
        const note = { id: `note-${body.coverage}`, coverage: body.coverage, text: body.text, version: 1 }
        item.notes = [...(item.notes ?? []), note]
        await route.fulfill({ status: 201, json: note })
      } else {
        const id = path.split('/').at(-1)
        const { text } = request.postDataJSON() as { text: string, version: number }
        const item = model.transactions.find((candidate) => candidate.notes?.some((note) => note.id === id))!
        const note = item.notes!.find((candidate) => candidate.id === id)!
        if (text === '') {
          item.notes = item.notes!.filter((candidate) => candidate.id !== id)
          await route.fulfill({ status: 204 })
        } else {
          Object.assign(note, { text, version: note.version + 1 })
          await route.fulfill({ json: note })
        }
      }
    } else if (path === '/api/budget-review/allocations') {
      const body = request.postDataJSON() as { transactionIds: string[], categoryId: string | null }
      await new Promise((resolve) => setTimeout(resolve, model.delayAllocationMs))
      let changed = 0
      for (const item of model.transactions.filter((candidate) => body.transactionIds.includes(candidate.id))) {
        if (item.categoryId !== body.categoryId) {
          item.categoryId = body.categoryId
          changed += 1
        }
      }
      model.onAllocated?.(body.transactionIds, body.categoryId)
      await route.fulfill({ json: { changed, unchanged: body.transactionIds.length - changed } })
    } else if (path.startsWith('/api/budget-review/budgets/')) {
      const categoryId = path.split('/').at(-1) ?? ''
      if (request.method() === 'PUT') {
        const { amount } = request.postDataJSON() as { amount: string }
        model.budgets.set(categoryId, money(Number(amount)))
        await route.fulfill({ json: { categoryId, amount: money(Number(amount)) } })
      } else {
        model.budgets.delete(categoryId)
        await route.fulfill({ status: 204 })
      }
    } else await route.fulfill({ status: 404, json: { title: `Unexpected request: ${path}` } })
  })
}

async function openBudget(page: Page, model: Model = { transactions: fixtures(), budgets: new Map(), delayAllocationMs: 0 }) {
  await mockApi(page, model)
  // The page opens on the last complete month, so the test pins "today" into December 2026 to open on November.
  await page.clock.install({ time: new Date(2026, 11, 10, 10, 0, 0) })
  await page.goto('/')
  await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Budget', exact: true }).click()
  await expect(page.getByRole('region', { name: 'Budget' })).toBeVisible()
  await page.mouse.move(600, 400)
  return model
}

const overview = (page: Page) => page.getByRole('table', { name: 'Category Overview' })

test('lists the month\'s categories and Unallocated with totals, and the navigation shows Budget current', async ({ page }) => {
  await openBudget(page)

  await expect(page.getByTestId('budget-month')).toHaveText('November 2026')
  await expect(page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Budget' }))
    .toHaveAttribute('aria-current', 'page')
  await expect(overview(page).getByRole('row', { name: /Food/ })).toContainText('$88.90')
  await expect(overview(page).getByRole('row', { name: /Transport/ })).toContainText('$0.00')
  await expect(overview(page).getByRole('row', { name: /Unallocated/ })).toContainText('$110.00')
  await expect(overview(page).getByRole('row', { name: /^Total/ })).toContainText('$198.90')
})

test('changes month and shows that month\'s figures only', async ({ page }) => {
  await openBudget(page)

  // By position: the left arrow goes to the later month, the right arrow to the earlier one (073).
  const arrows = page.getByRole('group', { name: 'Month' }).getByRole('button')
  const left = arrows.first()
  const right = arrows.last()
  await expect(left).toHaveAccessibleName('Next Month')
  await expect(right).toHaveAccessibleName('Previous Month')
  await expect(left).toBeDisabled()

  await right.click()

  await expect(page.getByTestId('budget-month')).toHaveText('October 2026')
  await expect(overview(page).getByRole('row', { name: /Food/ })).toContainText('$0.00')
  await left.click()
  await expect(page.getByTestId('budget-month')).toHaveText('November 2026')
  await expect(overview(page).getByRole('row', { name: /Food/ })).toContainText('$88.90')
  await expect(left).toBeDisabled()
})

test('puts the breadcrumb under the heading at the Accounts description\'s gap', async ({ page }) => {
  await openBudget(page)
  const heading = page.getByRole('heading', { level: 1, name: 'Budget' })
  const bottomOf = async (target: Locator) => {
    const box = await target.boundingBox()
    return box!.y + box!.height
  }
  // Where the text's line box starts: a breadcrumb link's pressable box is taller than its line.
  const lineTop = (target: Locator) => target.evaluate((element) => {
    const box = element.getBoundingClientRect()
    return box.top + box.height / 2 - parseFloat(getComputedStyle(element).lineHeight) / 2
  })

  await page.getByRole('button', { name: 'Review Food' }).click()
  const link = page.getByRole('navigation', { name: 'Category Path' }).getByRole('button', { name: 'Budget' })
  await expect(page.getByRole('row', { name: /LUNCH/ })).toBeVisible()
  const textTop = await lineTop(link)
  const gap = textTop - await bottomOf(heading)
  // The cards follow the breadcrumb's text line (20px) at the page's usual block gap.
  const contentGap = (await page.getByTestId('budget-detail').boundingBox())!.y - (textTop + 20)
  expect((await link.boundingBox())!.height).toBeGreaterThanOrEqual(40)
  expect(contentGap).toBeCloseTo(16, 0)

  await page.getByRole('navigation', { name: 'Primary' }).getByRole('button', { name: 'Accounts', exact: true }).click()
  const description = page.getByText('Each account keeps its own transactions.')
  await expect(description).toBeVisible()
  const accountsGap = (await description.boundingBox())!.y
    - await bottomOf(page.getByRole('heading', { level: 1, name: 'Your Accounts' }))

  expect(gap).toBeCloseTo(accountsGap, 0)
})

test('drills down three levels in three selections and returns by breadcrumb', async ({ page }) => {
  await openBudget(page)

  await page.getByRole('button', { name: 'Review Food' }).click()
  await page.getByRole('button', { name: 'Review Groceries' }).click()
  await page.getByRole('button', { name: 'Review Produce' }).click()

  const path = page.getByRole('navigation', { name: 'Category Path' })
  await expect(path).toContainText('Budget')
  await expect(path.getByText('Produce')).toHaveAttribute('aria-current', 'page')
  await expect(page.getByTestId('budget-total-spend')).toContainText('$12.50')
  await expect(page.getByRole('row', { name: /FARM STAND/ })).toBeVisible()
  // A transaction is listed only under the category it is allocated to.
  await path.getByRole('button', { name: 'Groceries' }).click()
  await expect(page.getByRole('row', { name: /WOOLWORTHS 1234/ })).toBeVisible()
  await expect(page.getByRole('row', { name: /FARM STAND/ })).toHaveCount(0)

  await path.getByRole('button', { name: 'Food' }).click()
  await expect(page.getByRole('table', { name: 'Subcategory Breakdown' })).toContainText('Food (Direct)')
  await page.getByRole('navigation', { name: 'Category Path' }).getByRole('button', { name: 'Budget' }).click()
  await expect(overview(page)).toBeVisible()
})

test('sets, changes and clears the monthly budget, which every month shows', async ({ page }) => {
  await openBudget(page)
  await page.getByRole('button', { name: 'Review Food' }).click()
  await expect(page.getByTestId('budget-budget')).toContainText('$0.00')
  await expect(page.getByText('0% of budget')).toBeVisible()

  await page.getByRole('button', { name: 'Set Budget' }).click()
  await page.getByLabel('Monthly Budget').fill('100')
  await page.getByRole('button', { name: 'Save Budget' }).click()

  await expect(page.getByTestId('budget-budget')).toContainText('$100.00')
  await expect(page.getByTestId('budget-variance')).toContainText('-$11.10')
  await expect(page.getByTestId('budget-variance')).toContainText('under budget')
  await page.getByRole('button', { name: 'Previous Month' }).click()
  await expect(page.getByTestId('budget-budget')).toContainText('$100.00')
  await page.getByRole('button', { name: 'Next Month' }).click()

  await page.getByRole('button', { name: 'Edit Budget' }).click()
  await page.getByLabel('Monthly Budget').fill('50')
  await page.getByRole('button', { name: 'Save Budget' }).click()
  await expect(page.getByTestId('budget-variance')).toContainText('+$38.90')
  await expect(page.getByTestId('budget-variance')).toContainText('over budget')

  await page.getByRole('button', { name: 'Edit Budget' }).click()
  await page.getByRole('button', { name: 'Clear Budget' }).click()
  await expect(page.getByText('0% of budget')).toBeVisible()
})

test('moves a transaction from Unallocated to Transport > Fuel, and the totals and list follow', async ({ page }) => {
  await openBudget(page)
  await page.getByRole('button', { name: 'Review Unallocated' }).click()
  await expect(page.getByRole('row', { name: /SERVO 4412/ })).toBeVisible()

  await page.getByRole('button', { name: /^Category For SERVO 4412/ }).click()
  await page.getByRole('option', { name: 'Fuel' }).click()

  await expect(page.getByText('Moved 1 transaction to Fuel')).toBeVisible()
  await expect(page.getByRole('row', { name: /SERVO 4412/ })).toHaveCount(0)
  await expect(page.getByTestId('budget-total-spend')).toContainText('$30.00')
  await page.getByRole('navigation', { name: 'Category Path' }).getByRole('button', { name: 'Budget' }).click()
  await expect(overview(page).getByRole('row', { name: /Transport/ })).toContainText('$80.00')
})

test('shows progress within 500 ms while a move is saved', async ({ page }) => {
  await openBudget(page, { transactions: fixtures(), budgets: new Map(), delayAllocationMs: 1500 })
  await page.getByRole('button', { name: 'Review Unallocated' }).click()
  await page.getByRole('button', { name: /^Category For SERVO 4412/ }).click()

  await page.getByRole('option', { name: 'Fuel' }).click()

  await expect(page.getByRole('status').filter({ hasText: 'Moving transactions…' })).toBeVisible({ timeout: 500 })
  await expect(page.getByRole('option', { name: 'Home' })).toHaveCount(0)
})

test('moves several selected transactions at once and clears the selection with the month', async ({ page }) => {
  await openBudget(page)
  await page.getByRole('button', { name: 'Review Unallocated' }).click()

  await page.getByRole('checkbox', { name: 'Select All Transactions' }).check()
  await expect(page.getByText('2 Selected')).toBeVisible()
  await page.getByRole('button', { name: 'Category For 2 Selected Transactions: Unallocated' }).click()
  await page.getByRole('option', { name: 'Groceries' }).click()

  await expect(page.getByText('Moved 2 transactions to Groceries')).toBeVisible()
  await expect(page.getByText('Choose another month or category to review its transactions.')).toBeVisible()
  await page.getByRole('navigation', { name: 'Category Path' }).getByRole('button', { name: 'Budget' }).click()
  await expect(overview(page).getByRole('row', { name: /Food/ })).toContainText('$198.90')
  await expect(overview(page).getByRole('row', { name: /Unallocated/ })).toContainText('$0.00')
})

// 076 FR-006: a search lists each match beneath its parents, wherever the picker opens.
test('shows a searched category beneath its parents from a row and from the selection bar', async ({ page }) => {
  await openBudget(page)
  await page.getByRole('button', { name: 'Review Unallocated' }).click()
  const search = page.getByRole('combobox', { name: 'Filter Categories' })
  const options = page.getByRole('listbox', { name: 'Categories' }).getByRole('option')
  const indents = () => options.evaluateAll((all) => all.map((option) => getComputedStyle(option).paddingLeft))
  const showsChain = async () => {
    await search.fill('prod')
    await expect(options).toHaveText(['Food', 'Groceries', 'Produce'])
    expect(await indents()).toEqual(['12px', '32px', '52px'])
    await expect(search).toHaveAttribute('aria-activedescendant', (await options.last().getAttribute('id'))!)
  }

  await page.getByRole('button', { name: /^Category For SERVO 4412/ }).click()
  await showsChain()
  await page.keyboard.press('Escape')
  await expect(search).toHaveCount(0)

  await page.getByRole('checkbox', { name: 'Select All Transactions' }).check()
  await page.getByRole('button', { name: 'Category For 2 Selected Transactions: Unallocated' }).click()
  await showsChain()
  await search.press('Enter')
  await expect(page.getByText('Moved 2 transactions to Produce')).toBeVisible()
})

// 074 FR-070, FR-071: what the engine categorises appears while the page is open, with nothing new on it.
test('shows automatic categorisations without a reload', async ({ page }) => {
  const identical: Tx[] = ['a1', 'a2', 'a3'].map((id, index) => (
    { id, date: `2026-11-0${index + 1}`, description: 'SNAP FITNESS', amount: 30, categoryId: null }))
  const model: Model = { transactions: identical, budgets: new Map(), delayAllocationMs: 0 }
  model.onAllocated = (_ids, categoryId) => setTimeout(() => {
    for (const item of model.transactions) item.categoryId = categoryId
    model.revision = 1
  }, 500)
  await openBudget(page, model)
  await page.getByRole('button', { name: 'Review Unallocated' }).click()

  await page.getByRole('button', { name: /^Category For SNAP FITNESS/ }).first().click()
  await page.getByRole('option', { name: 'Fuel' }).click()

  await expect(page.getByRole('row', { name: /SNAP FITNESS/ })).toHaveCount(0)
  await page.getByRole('navigation', { name: 'Category Path' }).getByRole('button', { name: 'Budget' }).click()
  await expect(overview(page).getByRole('row', { name: /Transport/ })).toContainText('$90.00')
})

// Style guide §5: touch targets are at least 40x40px.
test('gives every control at least a 40px touch target', async ({ page }) => {
  await openBudget(page)
  const atLeast40 = async (name: string, target: Locator) => {
    const box = await target.boundingBox()
    expect(Math.min(box!.width, box!.height), name).toBeGreaterThanOrEqual(40)
  }

  await atLeast40('previous month', page.getByRole('button', { name: 'Previous Month' }))
  await atLeast40('overview row', page.getByRole('button', { name: 'Review Food' }))
  await page.getByRole('button', { name: 'Review Food' }).click()
  await atLeast40('breadcrumb', page.getByRole('navigation', { name: 'Category Path' }).getByRole('button', { name: 'Budget' }))
  await atLeast40('breakdown row', page.getByRole('button', { name: 'Review Groceries' }))
  await atLeast40('set budget', page.getByRole('button', { name: 'Set Budget' }))
  await atLeast40('select all', page.getByRole('checkbox', { name: 'Select All Transactions' }))
  await atLeast40('row checkbox', page.getByRole('checkbox', { name: 'Select LUNCH' }))
  const pill = page.getByRole('button', { name: /^Category For LUNCH/ })
  await atLeast40('category pill', pill)
  await pill.click()
  await atLeast40('picker option', page.getByRole('option', { name: 'Transport' }))
})

test('has no axe violations on the overview and the detail', async ({ page }) => {
  await openBudget(page)
  expect((await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag22aa']).analyze()).violations).toEqual([])

  await page.getByRole('button', { name: 'Review Food' }).click()
  await expect(page.getByRole('row', { name: /LUNCH/ })).toBeVisible()
  expect((await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag22aa']).analyze()).violations).toEqual([])
})

// 075 FR-020–FR-024: the Confidence column.
test('shows an automatic allocation as a percentage and the user\'s own as a mark', async ({ page }) => {
  await openBudget(page)

  await page.getByRole('button', { name: 'Review Food' }).click()
  await page.getByRole('button', { name: 'Review Groceries' }).click()
  await expect(page.getByRole('columnheader', { name: 'Confidence' })).toBeVisible()
  await expect(page.getByRole('row', { name: /WOOLWORTHS 1234/ })).toContainText('100%')
  await page.getByRole('navigation', { name: 'Category Path' }).getByRole('button', { name: 'Food' }).click()
  const manual = page.getByRole('row', { name: /LUNCH/ }).getByRole('img', { name: 'Allocated by you' })
  await expect(manual).toBeVisible()
  await manual.focus()
  await expect(page.getByText('You allocated this transaction yourself.').first()).toBeVisible()
})

// 075 FR-040–FR-047: the Relearn control and its progress, as a second tab would show it.
test('starts a relearn, follows its phases, and says when it ends', async ({ page }) => {
  const model = await openBudget(page)
  const relearn = page.getByRole('button', { name: 'Relearn: retrain and reallocate all transactions' })

  await relearn.click()
  await expect(page.getByText('Waiting To Start')).toBeVisible()

  model.relearn = {
    relearnId: 'r1', state: 'Running', phase: 'Reallocating', mlSkipped: false, done: 500, total: 2000, skipped: 0, endedAtUtc: null,
  }
  await expect(page.getByText(/Reallocating/)).toContainText('500 of 2000')
  await expect(page.getByRole('progressbar')).toHaveAttribute('aria-valuenow', '500')
  await page.getByRole('button', { name: 'Cancel', exact: true }).click()
  await expect(page.getByText('Cancelling')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Cancel', exact: true })).toHaveCount(0)

  model.relearn = { ...model.relearn!, state: 'Cancelled', skipped: 3, endedAtUtc: '2026-12-10T00:00:00Z' }
  await expect(page.getByText('Relearn Cancelled. 3 transactions could not be reallocated.')).toBeVisible()
  await expect(relearn).toBeVisible()
})

// 075 FR-044, FR-047 (US4 scenarios 7 and 8): every open page shows the same run, to its end.
test('shows the same relearn in a second tab and says when it completes', async ({ page, context }) => {
  const model = await openBudget(page)
  await page.getByRole('button', { name: 'Relearn: retrain and reallocate all transactions' }).click()
  // The start request sets the run to Waiting when it lands, so it must land before the run moves on.
  await expect(page.getByText('Waiting To Start')).toBeVisible()
  model.relearn = {
    relearnId: 'r1', state: 'Running', phase: 'Reallocating', mlSkipped: false, done: 1000, total: 2000, skipped: 0, endedAtUtc: null,
  }

  const second = await context.newPage()
  await openBudget(second, model)

  for (const tab of [page, second]) {
    await expect(tab.getByText(/Reallocating/)).toContainText('1000 of 2000')
  }

  model.relearn = { ...model.relearn, state: 'Completed', done: 2000, endedAtUtc: '2026-12-10T00:00:00Z' }

  for (const tab of [page, second]) {
    await expect(tab.getByText('Relearn Completed')).toBeVisible()
    await expect(tab.getByRole('button', { name: 'Relearn: retrain and reallocate all transactions' })).toBeVisible()
  }
})

// 077: notes on transaction rows (quickstart.md Expected).
const noteLine = (page: Page, text: string) => page.getByRole('button', { name: `Edit Note: ${text}`, exact: true })

test('adds, edits and clears a note from a row', async ({ page }) => {
  await openBudget(page)
  await page.getByRole('button', { name: 'Review Unallocated' }).click()

  await page.getByRole('button', { name: 'Add Note to SERVO 4412' }).click()
  await page.getByRole('textbox', { name: 'Note' }).fill('End of week treats')
  await page.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByRole('dialog')).toHaveCount(0)
  await expect(noteLine(page, 'End of week treats')).toBeVisible()

  await page.getByRole('button', { name: 'Edit Note for SERVO 4412' }).click()
  await expect(page.getByRole('textbox', { name: 'Note' })).toHaveValue('End of week treats')
  await page.getByRole('button', { name: 'Cancel' }).click()
  await expect(page.getByRole('dialog')).toHaveCount(0)

  await noteLine(page, 'End of week treats').click()
  await expect(page.getByRole('textbox', { name: 'Note' })).toHaveValue('End of week treats')
  await page.getByRole('textbox', { name: 'Note' }).fill('Fuel and treats')
  await page.getByRole('button', { name: 'Save' }).click()
  await expect(noteLine(page, 'Fuel and treats')).toBeVisible()

  await noteLine(page, 'Fuel and treats').click()
  await page.getByRole('textbox', { name: 'Note' }).fill('')
  await page.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByRole('dialog')).toHaveCount(0)
  await expect(page.getByRole('button', { name: /^Edit Note/ })).toHaveCount(0)
})

test('shows the reload message and overwrites nothing when a note was changed elsewhere', async ({ page }) => {
  const transactions = fixtures()
  transactions[2]!.notes = [{ id: 'n1', coverage: 'Description', text: 'Treats', version: 1 }]
  await openBudget(page, { transactions, budgets: new Map(), delayAllocationMs: 0, noteConflict: true })
  await page.getByRole('button', { name: 'Review Unallocated' }).click()

  await noteLine(page, 'Treats').click()
  await page.getByRole('textbox', { name: 'Note' }).fill('Mine')
  await page.getByRole('button', { name: 'Save' }).click()

  await expect(page.getByRole('dialog').getByRole('alert'))
    .toHaveText('This note was changed elsewhere; reload to see the latest')
  await expect(page.getByRole('textbox', { name: 'Note' })).toHaveValue('Mine')
  expect(transactions[2]!.notes![0]!.text).toBe('Treats')
})

test('shows a long note in italics on one line under the account name', async ({ page }) => {
  const transactions = fixtures()
  const long = 'A very long explanation of this description '.repeat(10).trim()
  transactions[2]!.notes = [{ id: 'n1', coverage: 'Description', text: long, version: 1 }]
  await openBudget(page, { transactions, budgets: new Map(), delayAllocationMs: 0 })
  await page.getByRole('button', { name: 'Review Unallocated' }).click()

  const line = noteLine(page, long)
  await expect(line).toHaveCSS('font-style', 'italic')
  const text = line.locator('span')
  await expect(text).toHaveCSS('text-overflow', 'ellipsis')
  expect(await text.evaluate((element) => element.scrollWidth > element.clientWidth)).toBe(true)
  const account = page.getByRole('row', { name: /SERVO 4412/ }).getByText('Everyday')
  // The note follows the account as closely as the account follows the description.
  const above = (await account.boundingBox())!
  const box = (await line.boundingBox())!
  expect(box.y).toBeCloseTo(above.y + above.height, 0)
  expect(box.height).toBeCloseTo(above.height, 0)

  // All three lines take the Description column's full width.
  const cell = page.getByRole('row', { name: /SERVO 4412/ }).getByRole('cell').nth(2)
  const content = await cell.evaluate((element) => {
    const style = getComputedStyle(element)
    return element.clientWidth - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight)
  })
  expect(content).toBeGreaterThan(288)
  for (const target of [cell.getByText('SERVO 4412'), account, line]) {
    expect((await target.boundingBox())!.width).toBeCloseTo(content, 0)
  }
})

test('shows the whole of a 500 character note in the dialog', async ({ page }) => {
  const transactions = fixtures()
  const long = 'Explains this description. '.repeat(20).slice(0, 500).trim()
  transactions[2]!.notes = [{ id: 'n1', coverage: 'Description', text: long, version: 1 }]
  await openBudget(page, { transactions, budgets: new Map(), delayAllocationMs: 0 })
  await page.getByRole('button', { name: 'Review Unallocated' }).click()

  await noteLine(page, long).click()

  const box = page.getByRole('textbox', { name: 'Note' })
  await expect(box).toHaveValue(long)
  // Nothing is scrolled out of sight either way.
  expect(await box.evaluate((element) =>
    element.scrollHeight <= element.clientHeight && element.scrollWidth <= element.clientWidth)).toBe(true)
  expect((await box.boundingBox())!.height).toBeGreaterThan(100)
})
