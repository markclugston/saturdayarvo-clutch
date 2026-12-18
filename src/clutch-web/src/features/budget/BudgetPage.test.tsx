import { act, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ToastProvider } from '@/components/ui/toast'
import { apiRequest } from '@/lib/api/client'
import type { BudgetReview } from '@/lib/api/schemas'
import { renderWithQueryClient } from '@/test/renderWithQueryClient'
import { BudgetPage } from './BudgetPage'
import { addMonths, lastCompleteMonth, monthLabel } from './months'
import { sampleSummary, sampleTransactions } from './testSupport'

vi.mock('@/lib/api/client', async (importActual) => ({
  ...await importActual<typeof import('@/lib/api/client')>(),
  apiRequest: vi.fn(),
}))

// The page opens on the last complete month: the current month is still open.
const THIS_MONTH = lastCompleteMonth(new Date())

function summaryFor(month: string, overrides: Partial<BudgetReview> = {}): BudgetReview {
  return { ...sampleSummary, month, ...overrides }
}

function mockApi(onSummary: (month: string) => BudgetReview = (month) => summaryFor(month)) {
  vi.mocked(apiRequest).mockImplementation(async (path: string, _schema: unknown, init?: RequestInit) => {
    if (path.startsWith('/api/budget-review/transactions')) {
      const category = new URL(path, 'http://localhost').searchParams.get('category')
      return {
        items: category === 'unallocated'
          ? [{ ...sampleTransactions[0]!, id: 'u1', description: 'LOOSE CHANGE', categoryId: null }]
          : sampleTransactions.map((item) => ({ ...item, categoryId: category })),
      } as never
    }
    if (path === '/api/budget-review/relearn') {
      return undefined as never
    }
    if (path === '/api/budget-review/allocations') {
      return { changed: 1, unchanged: 0 } as never
    }
    if (init?.method) {
      return undefined as never
    }
    return onSummary(new URL(path, 'http://localhost').searchParams.get('month') ?? '') as never
  })
}

function renderPage() {
  return renderWithQueryClient(<ToastProvider><BudgetPage /></ToastProvider>)
}

/** Stands in for the browser's event stream, which the test environment does not have. */
class FakeEventSource {
  static open: FakeEventSource[] = []
  static readonly CLOSED = 2

  readyState = 0


  private listener: (event: MessageEvent) => void = () => {}

  private failed: () => void = () => {}

  private relearned: () => void = () => {}

  url: string

  constructor(url: string) {
    this.url = url
    FakeEventSource.open.push(this)
  }

  addEventListener(type: string, listener: (event: MessageEvent) => void) {
    if (type === 'error') {
      this.failed = () => listener(new MessageEvent('error'))
    } else if (type === 'categorised') {
      this.listener = listener
    } else if (type === 'relearn') {
      this.relearned = () => listener(new MessageEvent('relearn'))
    }
  }

  sendRelearn() {
    act(() => this.relearned())
  }

  /** Drops the stream; `gaveUp` is what an error response does: the browser never reconnects. */
  fail(gaveUp: boolean) {
    this.readyState = gaveUp ? FakeEventSource.CLOSED : 0
    act(() => this.failed())
  }

  close() {
    FakeEventSource.open = FakeEventSource.open.filter((source) => source !== this)
  }

  send(data: string) {
    act(() => this.listener(new MessageEvent('categorised', { data })))
  }
}

const summaryFetches = () => vi.mocked(apiRequest).mock.calls
  .filter(([path]) => String(path).startsWith('/api/budget-review?month=')).length

describe('BudgetPage', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    FakeEventSource.open = []
    vi.stubGlobal('EventSource', FakeEventSource)
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  async function openFood() {
    mockApi()
    const view = renderPage()
    await userEvent.click(await screen.findByRole('button', { name: 'Review Food' }))
    await screen.findByRole('checkbox', { name: 'Select WOOLWORTHS 1234' })
    return view
  }

  const relearnFetches = () => vi.mocked(apiRequest).mock.calls
    .filter(([path]) => path === '/api/budget-review/relearn').length

  it('places Relearn immediately after the month selector', async () => {
    await openFood()

    const months = screen.getByRole('group', { name: 'Month' })
    const relearn = screen.getByRole('button', { name: /^Relearn:/ })
    expect(months.parentElement).toContainElement(relearn)
    expect(months.nextElementSibling).toBe(relearn)
  })

  it('reads the relearn status when the page opens and again on each relearn event', async () => {
    await openFood()
    expect(relearnFetches()).toBe(1)

    FakeEventSource.open[0]!.sendRelearn()

    await vi.waitFor(() => expect(relearnFetches()).toBe(2))
  })

  it('opens one event stream and closes it when the page goes', async () => {
    const view = await openFood()

    expect(FakeEventSource.open.map((source) => source.url)).toEqual(['/api/budget-review/events'])
    view.unmount()
    expect(FakeEventSource.open).toEqual([])
  })

  it('refetches on the first event and on each newer revision only', async () => {
    await openFood()
    const source = FakeEventSource.open[0]!
    const before = summaryFetches()

    source.send('3')
    await vi.waitFor(() => expect(summaryFetches()).toBeGreaterThan(before))
    const baseline = summaryFetches()
    source.send('3')
    source.send('not a number')
    expect(summaryFetches()).toBe(baseline)
    source.send('4')

    await vi.waitFor(() => expect(summaryFetches()).toBeGreaterThan(baseline))
  })

  it('holds the refetch while transactions are selected', async () => {
    await openFood()
    await userEvent.click(screen.getByRole('checkbox', { name: 'Select WOOLWORTHS 1234' }))
    const before = summaryFetches()

    FakeEventSource.open[0]!.send('1')
    expect(summaryFetches()).toBe(before)
    await userEvent.click(screen.getByRole('checkbox', { name: 'Select WOOLWORTHS 1234' }))

    await vi.waitFor(() => expect(summaryFetches()).toBeGreaterThan(before))
  })

  it('holds every newer revision for as long as anything is selected, then refetches once', async () => {
    await openFood()
    await userEvent.click(screen.getByRole('checkbox', { name: 'Select WOOLWORTHS 1234' }))
    const before = summaryFetches()

    FakeEventSource.open[0]!.send('1')
    FakeEventSource.open[0]!.send('2')
    expect(summaryFetches()).toBe(before)
    await userEvent.click(screen.getByRole('checkbox', { name: 'Select WOOLWORTHS 1234' }))

    await vi.waitFor(() => expect(summaryFetches()).toBeGreaterThan(before))
    await screen.findByRole('checkbox', { name: 'Select WOOLWORTHS 1234' })
    const released = summaryFetches()
    // The held revisions were refetched together; the latest is not refetched again.
    FakeEventSource.open[0]!.send('2')
    FakeEventSource.open[0]!.send('1')
    expect(summaryFetches()).toBe(released)
  })

  it('opens the stream again, after a delay, when the browser gives up on it', async () => {
    const view = await openFood()
    vi.useFakeTimers()
    try {
      const first = FakeEventSource.open[0]!

      first.fail(false)
      act(() => vi.advanceTimersByTime(60_000))
      expect(FakeEventSource.open).toEqual([first])

      first.fail(true)
      expect(FakeEventSource.open).toEqual([])
      act(() => vi.advanceTimersByTime(5_000))
      expect(FakeEventSource.open).toHaveLength(1)

      // The wait doubles while it keeps failing.
      FakeEventSource.open[0]!.fail(true)
      act(() => vi.advanceTimersByTime(5_000))
      expect(FakeEventSource.open).toEqual([])
      act(() => vi.advanceTimersByTime(5_000))
      expect(FakeEventSource.open).toHaveLength(1)

      FakeEventSource.open[0]!.fail(true)
      view.unmount()
      act(() => vi.advanceTimersByTime(60_000))
      expect(FakeEventSource.open).toEqual([])
    } finally {
      vi.useRealTimers()
    }
  })

  it('keeps the figures on screen, with no error, when a background refetch fails', async () => {
    await openFood()
    vi.mocked(apiRequest).mockRejectedValue(new Error('offline'))
    const before = summaryFetches()

    FakeEventSource.open[0]!.send('1')

    await vi.waitFor(() => expect(summaryFetches()).toBeGreaterThan(before))
    expect(screen.getByRole('checkbox', { name: 'Select WOOLWORTHS 1234' })).toBeInTheDocument()
    expect(screen.queryByText(/Unable to load/)).not.toBeInTheDocument()
  })

  it('opens on the current month with every top-level category and Unallocated, with a Total footer', async () => {
    mockApi()
    renderPage()

    expect(screen.getByRole('status')).toHaveTextContent('Loading Budget…')
    expect(await screen.findByRole('button', { name: 'Review Food' })).toBeInTheDocument()
    expect(vi.mocked(apiRequest).mock.calls.map(([path]) => path)).toContain(`/api/budget-review?month=${THIS_MONTH}`)
    expect(screen.getByRole('heading', { level: 1, name: 'Budget' })).toBeInTheDocument()
    const table = screen.getByRole('table', { name: 'Category Overview' })
    const rows = within(table).getAllByRole('row').map((row) => row.textContent)
    expect(rows[1]).toContain('Food')
    expect(rows[1]).toContain('$135.50')
    expect(rows[2]).toContain('Home')
    expect(rows[2]).toContain('$0.00')
    expect(rows[3]).toContain('Unallocated')
    expect(rows[3]).toContain('$210.00')
    expect(rows[4]).toContain('Total')
    expect(rows[4]).toContain('$345.50')
  })

  it('fetches the new month on change and shows progress instead of the previous month\'s figures', async () => {
    mockApi()
    renderPage()
    await screen.findByRole('button', { name: 'Review Food' })
    const next = summaryFor(addMonths(THIS_MONTH, -1), { unallocated: { total: '5.00', count: 1 } })
    let release: (value: BudgetReview) => void = () => {}
    const original = vi.mocked(apiRequest).getMockImplementation()!
    vi.mocked(apiRequest).mockImplementation(async (path, schema, init) =>
      String(path).includes('month=') && !String(path).includes('transactions') && !String(path).includes(THIS_MONTH)
        ? await new Promise<BudgetReview>((resolve) => { release = resolve }) as never
        : original(path, schema, init))

    await userEvent.click(screen.getByRole('button', { name: 'Previous Month' }))

    expect(screen.queryByRole('button', { name: 'Review Food' })).not.toBeInTheDocument()
    expect(screen.getByRole('status')).toHaveTextContent('Loading Budget…')
    release({ ...next, month: addMonths(THIS_MONTH, -1) })
    expect(await screen.findByText('$5.00')).toBeInTheDocument()
    expect(vi.mocked(apiRequest).mock.calls.some(([path]) => String(path).includes('month=') && !String(path).includes(THIS_MONTH))).toBe(true)
  })

  it('opens on the last complete month and cannot move into the current one', async () => {
    mockApi()
    renderPage()
    await screen.findByRole('button', { name: 'Review Food' })

    expect(screen.getByRole('button', { name: 'Next Month' })).toBeDisabled()
    expect(screen.getByTestId('budget-month')).toHaveTextContent(monthLabel(THIS_MONTH))
  })

  it('names a failed load and retries it', async () => {
    mockApi()
    const working = vi.mocked(apiRequest).getMockImplementation()!
    let failed = false
    vi.mocked(apiRequest).mockImplementation(async (path, schema, init) => {
      if (!failed && String(path).startsWith('/api/budget-review?')) {
        failed = true
        throw new Error('down')
      }
      return working(path, schema, init)
    })
    renderPage()

    expect(await screen.findByText('Unable to load the Budget. Please try again.')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByRole('button', { name: 'Review Food' })).toBeInTheDocument()
  })

  it('drills down in order, and a breadcrumb part returns to its level', async () => {
    mockApi()
    renderPage()
    await userEvent.click(await screen.findByRole('button', { name: 'Review Food' }))

    const detail = await screen.findByTestId('budget-detail')
    // Path, then one group of summary, breakdown, transactions: in that order (FR-007).
    const positions = [
      screen.getByRole('navigation', { name: 'Category Path' }),
      within(detail).getByTestId('budget-total-spend'),
      within(detail).getByRole('table', { name: 'Subcategory Breakdown' }),
      within(detail).getByRole('heading', { level: 2, name: 'Transactions' }),
    ]
    positions.slice(1).forEach((node, index) => {
      expect(positions[index]!.compareDocumentPosition(node) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
    })
    const group = within(detail).getByTestId('budget-group')
    positions.slice(1).forEach((node) => expect(group).toContainElement(node))
    // The parent's own spend leads the breakdown and cannot be opened.
    const breakdown = screen.getByRole('table', { name: 'Subcategory Breakdown' })
    expect(within(breakdown).getByText('Food (Direct)')).toBeInTheDocument()
    expect(within(breakdown).queryByRole('button', { name: 'Review Food (Direct)' })).not.toBeInTheDocument()

    await userEvent.click(within(breakdown).getByRole('button', { name: 'Review Groceries' }))
    await userEvent.click(await screen.findByRole('button', { name: 'Review Produce' }))
    const path = screen.getByRole('navigation', { name: 'Category Path' })
    expect(path).toHaveTextContent('Budget')
    expect(path).toHaveTextContent('Food')
    expect(path).toHaveTextContent('Groceries')
    expect(within(path).getByText('Produce')).toHaveAttribute('aria-current', 'page')

    await userEvent.click(within(path).getByRole('button', { name: 'Food' }))
    expect(screen.getByRole('table', { name: 'Subcategory Breakdown' })).toHaveTextContent('Food (Direct)')
    await userEvent.click(within(screen.getByRole('navigation', { name: 'Category Path' })).getByRole('button', { name: 'Budget' }))
    expect(await screen.findByRole('table', { name: 'Category Overview' })).toBeInTheDocument()
  })

  it('reaches the whole Unallocated detail with no breakdown and no budget controls', async () => {
    mockApi()
    renderPage()
    await userEvent.click(await screen.findByRole('button', { name: 'Review Unallocated' }))

    expect(await screen.findByText('LOOSE CHANGE')).toBeInTheDocument()
    expect(screen.queryByRole('table', { name: 'Subcategory Breakdown' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Set Budget' })).not.toBeInTheDocument()
    expect(within(screen.getByTestId('budget-total-spend')).getByText('$210.00')).toBeInTheDocument()
  })

  it('moves one transaction to another category and refetches the month', async () => {
    mockApi()
    renderPage()
    await userEvent.click(await screen.findByRole('button', { name: 'Review Unallocated' }))
    await userEvent.click(await screen.findByRole('button', { name: 'Category For LOOSE CHANGE: Unallocated' }))

    const dialog = await screen.findByRole('listbox', { name: 'Categories' }).then((list) => list.parentElement as HTMLElement)
    const callsBefore = vi.mocked(apiRequest).mock.calls.length
    await userEvent.click(within(dialog).getByRole('option', { name: 'Produce' }))

    expect(await screen.findByText('Moved 1 transaction to Produce')).toBeInTheDocument()
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(apiRequest).toHaveBeenCalledWith(
      '/api/budget-review/allocations',
      expect.anything(),
      { method: 'PUT', body: JSON.stringify({ transactionIds: ['u1'], categoryId: 'produce' }) },
    )
    const refetched = vi.mocked(apiRequest).mock.calls.slice(callsBefore).map(([path]) => String(path))
    expect(refetched.some((path) => path.startsWith('/api/budget-review?month='))).toBe(true)
    expect(refetched.some((path) => path.startsWith('/api/budget-review/transactions'))).toBe(true)
  })

  it('clears the selection when the category changes', async () => {
    mockApi()
    renderPage()
    await userEvent.click(await screen.findByRole('button', { name: 'Review Food' }))
    await userEvent.click(await screen.findByRole('checkbox', { name: 'Select WOOLWORTHS 1234' }))
    expect(screen.getByText('1 Selected')).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Review Groceries' }))

    expect(await screen.findByRole('checkbox', { name: 'Select WOOLWORTHS 1234' })).not.toBeChecked()
    expect(screen.queryByText('1 Selected')).not.toBeInTheDocument()
  })

  it('does not bring the selection back on returning to the category', async () => {
    mockApi()
    renderPage()
    await userEvent.click(await screen.findByRole('button', { name: 'Review Food' }))
    await userEvent.click(await screen.findByRole('checkbox', { name: 'Select WOOLWORTHS 1234' }))

    await userEvent.click(within(screen.getByRole('navigation', { name: 'Category Path' })).getByRole('button', { name: 'Budget' }))
    await userEvent.click(await screen.findByRole('button', { name: 'Review Food' }))

    expect(await screen.findByRole('checkbox', { name: 'Select WOOLWORTHS 1234' })).not.toBeChecked()
  })

  it('confirms a move whose row leaves the list before the month has refetched', async () => {
    mockApi()
    const original = vi.mocked(apiRequest).getMockImplementation()!
    let moved = false
    let release: () => void = () => {}
    vi.mocked(apiRequest).mockImplementation(async (path, schema, init) => {
      if (String(path) === '/api/budget-review/allocations') {
        moved = true
      } else if (moved && String(path).startsWith('/api/budget-review/transactions')) {
        return { items: [] } as never
      } else if (moved) {
        await new Promise<void>((resolve) => { release = resolve })
      }
      return original(path, schema, init)
    })
    renderPage()
    await userEvent.click(await screen.findByRole('button', { name: 'Review Unallocated' }))
    await userEvent.click(await screen.findByRole('button', { name: 'Category For LOOSE CHANGE: Unallocated' }))
    await userEvent.click(await screen.findByRole('option', { name: 'Produce' }))
    await vi.waitFor(() => expect(screen.queryByText('LOOSE CHANGE')).not.toBeInTheDocument())

    release()

    expect(await screen.findByText('Moved 1 transaction to Produce')).toBeInTheDocument()
  })

  it('clears the selection when the month changes', async () => {
    mockApi()
    renderPage()
    await userEvent.click(await screen.findByRole('button', { name: 'Review Food' }))
    await userEvent.click(await screen.findByRole('checkbox', { name: 'Select WOOLWORTHS 1234' }))

    await userEvent.click(screen.getByRole('button', { name: 'Previous Month' }))

    expect(await screen.findByRole('checkbox', { name: 'Select WOOLWORTHS 1234' })).not.toBeChecked()
  })

  it('keeps the heading "Budget" on every view and after a month change (073 FR-005)', async () => {
    mockApi()
    renderPage()
    const heading = () => screen.getByRole('heading', { level: 1 })
    await screen.findByRole('button', { name: 'Review Food' })
    expect(heading()).toHaveTextContent(/^Budget$/)

    await userEvent.click(screen.getByRole('button', { name: 'Review Food' }))
    await screen.findByTestId('budget-detail')
    expect(heading()).toHaveTextContent(/^Budget$/)
    await userEvent.click(screen.getByRole('button', { name: 'Review Groceries' }))
    await screen.findByTestId('budget-detail')
    expect(heading()).toHaveTextContent(/^Budget$/)

    await userEvent.click(screen.getByRole('button', { name: 'Previous Month' }))
    await screen.findByTestId('budget-detail')
    expect(heading()).toHaveTextContent(/^Budget$/)

    await userEvent.click(within(screen.getByRole('navigation', { name: 'Category Path' })).getByRole('button', { name: 'Budget' }))
    await userEvent.click(await screen.findByRole('button', { name: 'Review Unallocated' }))
    await screen.findByTestId('budget-detail')
    expect(heading()).toHaveTextContent(/^Budget$/)
  })

  it('puts the Category Path on the line under the heading, and none on the overview (073 FR-006)', async () => {
    mockApi()
    renderPage()
    await screen.findByRole('button', { name: 'Review Food' })
    expect(screen.queryByRole('navigation', { name: 'Category Path' })).not.toBeInTheDocument()

    for (const [open, current] of [['Review Food', 'Food'], ['Review Unallocated', 'Unallocated']] as const) {
      await userEvent.click(await screen.findByRole('button', { name: open }))
      await screen.findByTestId('budget-detail')
      const path = screen.getByRole('navigation', { name: 'Category Path' })
      expect(screen.getByRole('heading', { level: 1 }).nextElementSibling).toBe(path)
      expect(within(path).getByText(current)).toHaveAttribute('aria-current', 'page')
      await userEvent.click(within(path).getByRole('button', { name: 'Budget' }))
    }
  })
})
