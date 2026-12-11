import { act, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState, type ReactNode } from 'react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import {
  installFakeApi,
  makeMortgage,
  paymentsFor,
  problem,
  renderWithProviders,
  type FakeServer,
} from './testSupport'
import { periodBalancesQueryKey } from './api'
import { EMPTY_MESSAGE, LOAD_FAILED_MESSAGE, MortgagesPage } from './MortgagesPage'

vi.mock('@/lib/api/client', async (importOriginal) => ({
  ...(await importOriginal<typeof import('@/lib/api/client')>()),
  apiRequest: vi.fn(),
  clearCsrfToken: vi.fn(),
}))

/** Unmounts and remounts its children, like leaving Mortgages and returning. */
function LeaveAndReturn({ children }: { children: ReactNode }) {
  const [shown, setShown] = useState(true)
  return (
    <>
      <button onClick={() => setShown((current) => !current)} type="button">Toggle Page</button>
      {shown && children}
    </>
  )
}

// No timer wait between simulated keystrokes.
function setupUser() {
  return userEvent.setup({ delay: null })
}

const home = (overrides = {}) => makeMortgage({ accountName: 'Home', ...overrides })
const accountFor = (mortgage: { accountId: string; accountName: string }) =>
  ({ id: mortgage.accountId, description: mortgage.accountName, currencyCode: 'AUD' })
const timeline = (name = 'Home') => screen.getByRole('region', { name: `${name} Amortization Schedule` })

// The timeline's own view announcer, not the chart's hover announcer inside "Burndown Values".
const timelineStatus = (name = 'Home') => {
  const [status] = within(timeline(name)).getAllByRole('status').filter((element) => !element.closest('[aria-label="Burndown Values"]'))
  if (!status) throw new Error('No timeline status')
  return status
}

function expectOnlyChart(name = 'Home') {
  expect(within(timeline(name)).getByRole('img', { name: /balance over time/i })).toBeInTheDocument()
  expect(within(timeline(name)).queryByRole('table')).not.toBeInTheDocument()
}

function expectOnlySchedule(name = 'Home') {
  expect(within(timeline(name)).getByRole('table')).toBeInTheDocument()
  expect(within(timeline(name)).queryByRole('img', { name: /balance over time/i })).not.toBeInTheDocument()
}

describe('MortgagesPage', () => {
  let server: FakeServer

  beforeEach(() => {
    vi.resetAllMocks()
  })

  describe('loading states', () => {
    it('shows a loading status with the spinner and "Loading..." while loading', async () => {
      server = installFakeApi([home()])
      const release = server.hold('GET')
      renderWithProviders(<MortgagesPage userId="user-1" />)

      const status = screen.getByRole('status')
      expect(status).toHaveTextContent('Loading...')
      expect(status.querySelector('svg')).not.toBeNull()
      await act(async () => release())
      expect(await screen.findByRole('region', { name: 'Home Amortization Schedule' })).toBeInTheDocument()
    })

    it('shows a generic alert with Retry when loading fails, and Retry shows Loading... at once', async () => {
      server = installFakeApi([home()])
      server.failNext('GET', new Error('internal details'))
      const user = setupUser()
      renderWithProviders(<MortgagesPage userId="user-1" />)

      const alert = await screen.findByRole('alert')
      expect(alert).toHaveTextContent(LOAD_FAILED_MESSAGE)
      expect(alert).not.toHaveTextContent('internal details')
      expect(screen.queryByRole('region', { name: /Amortization Schedule$/ })).not.toBeInTheDocument()

      const release = server.hold('GET')
      await user.click(screen.getByRole('button', { name: 'Retry' }))
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
      expect(screen.getByRole('status')).toHaveTextContent('Loading...')
      await act(async () => release())
      expect(await screen.findByRole('region', { name: 'Home Amortization Schedule' })).toBeInTheDocument()
    })

    it('returns to the sign-in screen without an alert when loading returns 401', async () => {
      server = installFakeApi([])
      server.failNext('GET', problem(401))
      const { queryClient } = renderWithProviders(<MortgagesPage userId="user-1" />)
      const reset = vi.spyOn(queryClient, 'resetQueries')

      await waitFor(() => expect(reset).toHaveBeenCalledWith({ queryKey: ['session'], exact: true }))
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    })
  })

  describe('cards', () => {
    it('shows one titled card per account, in list order, with no tabs, form or Add Mortgage', async () => {
      server = installFakeApi([home(), makeMortgage({ accountName: 'Beach House' })])
      renderWithProviders(<MortgagesPage userId="user-1" />)

      const cards = await screen.findAllByRole('region', { name: /Amortization Schedule$/ })
      expect(cards.map((card) => card.getAttribute('aria-labelledby'))).toHaveLength(2)
      expect(screen.getAllByRole('heading', { level: 2 }).map((heading) => heading.textContent))
        .toEqual(['Home Amortization Schedule', 'Beach House Amortization Schedule'])
      const ids = screen.getAllByRole('heading', { level: 2 }).map((heading) => heading.id)
      expect(new Set(ids).size).toBe(2)
      expect(screen.queryByRole('navigation', { name: 'Mortgages' })).not.toBeInTheDocument()
      expect(screen.queryByRole('heading', { name: 'Details' })).not.toBeInTheDocument()
      expect(screen.queryByRole('heading', { name: 'Mortgage Details' })).not.toBeInTheDocument()
      expect(screen.queryByLabelText('Opening Balance')).not.toBeInTheDocument()
      expect(screen.queryByRole('button', { name: /Add Mortgage/i })).not.toBeInTheDocument()
      expectOnlyChart('Home')
      expectOnlyChart('Beach House')
    })

    it('shows the empty-state card when no account has complete details', async () => {
      server = installFakeApi([])
      renderWithProviders(<MortgagesPage userId="user-1" />)

      expect(await screen.findByText(EMPTY_MESSAGE)).toBeInTheDocument()
      expect(screen.queryByRole('region', { name: /Amortization Schedule$/ })).not.toBeInTheDocument()
    })
  })

  describe('Amortization Schedule view', () => {
    it('switches between the chart and the schedule within 500 ms, never showing both, and announces each view', async () => {
      server = installFakeApi([home()])
      const user = setupUser()
      renderWithProviders(<MortgagesPage userId="user-1" />)
      await screen.findByRole('region', { name: 'Home Amortization Schedule' })
      expect(timelineStatus()).toHaveTextContent('Showing Burndown Chart')

      act(() => { screen.getByRole('button', { name: 'Show Amortization Schedule' }).click() })
      await within(timeline()).findByRole('table', undefined, { timeout: 500 })
      expectOnlySchedule()
      expect(timelineStatus()).toHaveTextContent('Showing Amortization Schedule')

      await user.click(screen.getByRole('button', { name: 'Show Burndown Chart' }))
      expectOnlyChart()
      expect(timelineStatus()).toHaveTextContent('Showing Burndown Chart')
    })

    it('switching one card switches every card', async () => {
      server = installFakeApi([home(), makeMortgage({ accountName: 'Beach House' })])
      const user = setupUser()
      renderWithProviders(<MortgagesPage userId="user-1" />)
      await screen.findByRole('region', { name: 'Home Amortization Schedule' })

      await user.click(screen.getAllByRole('button', { name: 'Show Amortization Schedule' })[1] as HTMLElement)

      expectOnlySchedule('Home')
      expectOnlySchedule('Beach House')
      expect(server.preferenceRequests.filter((request) => request.method === 'PUT')).toHaveLength(1)
    })
  })

  describe('saved Amortization Schedule view', () => {
    afterEach(() => {
      vi.useRealTimers()
    })

    /** Records whether the burndown chart was ever added to the page. */
    function watchForChart() {
      const seen = { chart: false, loading: false }
      const check = () => {
        if (document.querySelector('svg[aria-label^="Line chart of the mortgage balance"]')) {
          seen.chart = true
        }
        if (screen.queryByText('Loading...')) {
          seen.loading = true
        }
      }
      const observer = new MutationObserver(check)
      observer.observe(document.body, { childList: true, subtree: true })
      return { seen, stop: () => observer.disconnect() }
    }

    it('stays in Loading... until the saved view arrives, then shows the saved schedule without the chart first', async () => {
      server = installFakeApi([home()], 'Schedule')
      const release = server.holdPreference('GET')
      const watcher = watchForChart()
      renderWithProviders(<MortgagesPage userId="user-1" />)

      await waitFor(() => expect(server.requests.some((request) => request.method === 'GET')).toBe(true))
      expect(server.preferenceRequests).toHaveLength(1)
      await new Promise((resolve) => setTimeout(resolve, 20))
      expect(screen.getByRole('status')).toHaveTextContent('Loading...')
      expect(screen.queryByRole('region', { name: 'Home Amortization Schedule' })).not.toBeInTheDocument()

      await act(async () => release())

      await screen.findByRole('region', { name: 'Home Amortization Schedule' })
      expectOnlySchedule()
      watcher.stop()
      expect(watcher.seen.chart).toBe(false)
    })

    it('shows the chart when loading the saved view fails', async () => {
      server = installFakeApi([home()], 'Schedule')
      server.failPreference('GET', new Error('boom'))
      renderWithProviders(<MortgagesPage userId="user-1" />)

      await screen.findByRole('region', { name: 'Home Amortization Schedule' })
      expectOnlyChart()
    })

    it('shows the chart 2 s after the saved view was requested when it does not answer, and ignores a late answer', async () => {
      vi.useFakeTimers({ shouldAdvanceTime: true })
      server = installFakeApi([home()], 'Schedule')
      const release = server.holdPreference('GET')
      renderWithProviders(<MortgagesPage userId="user-1" />)

      await waitFor(() => expect(server.preferenceRequests).toHaveLength(1))
      await act(async () => { await vi.advanceTimersByTimeAsync(1900) })
      expect(screen.queryByRole('region', { name: 'Home Amortization Schedule' })).not.toBeInTheDocument()
      await act(async () => { await vi.advanceTimersByTimeAsync(150) })

      expect(await screen.findByRole('region', { name: 'Home Amortization Schedule' })).toBeInTheDocument()
      expectOnlyChart()
      expect(server.preferenceRequests[0]?.signal?.aborted).toBe(true)

      await act(async () => release())
      expectOnlyChart()
    })

    it('shows the view last chosen at once when returning to the page in the same visit', async () => {
      server = installFakeApi([home()])
      const user = setupUser()
      renderWithProviders(<LeaveAndReturn><MortgagesPage userId="user-1" /></LeaveAndReturn>)
      await screen.findByRole('region', { name: 'Home Amortization Schedule' })
      await user.click(screen.getByRole('button', { name: 'Show Amortization Schedule' }))

      await user.click(screen.getByRole('button', { name: 'Toggle Page' }))
      expect(screen.queryByRole('region', { name: 'Home Amortization Schedule' })).not.toBeInTheDocument()
      const watcher = watchForChart()
      await user.click(screen.getByRole('button', { name: 'Toggle Page' }))

      await screen.findByRole('region', { name: 'Home Amortization Schedule' })
      expectOnlySchedule()
      watcher.stop()
      expect(watcher.seen.chart).toBe(false)
      expect(watcher.seen.loading).toBe(false)
      expect(server.preferenceRequests.filter((request) => request.method === 'GET')).toHaveLength(1)
    })

    it('a switch updates the cache at once and saves with an increasing sequence', async () => {
      server = installFakeApi([home()])
      const user = setupUser()
      const { queryClient } = renderWithProviders(<MortgagesPage userId="user-1" />)
      await screen.findByRole('region', { name: 'Home Amortization Schedule' })

      await user.click(screen.getByRole('button', { name: 'Show Amortization Schedule' }))
      expect(queryClient.getQueryData(['loanPayoffTimelinePreference', 'user-1'])).toEqual({ view: 'Schedule' })
      await user.click(screen.getByRole('button', { name: 'Show Burndown Chart' }))

      await waitFor(() => expect(server.preferenceRequests.filter((request) => request.method === 'PUT')).toHaveLength(2))
      const [first, second] = server.preferenceRequests
        .filter((request) => request.method === 'PUT')
        .map((request) => request.body as { view: string; clientId: string; clientSequence: number })
      expect(first?.view).toBe('Schedule')
      expect(second?.view).toBe('Burndown')
      expect(second?.clientId).toBe(first?.clientId)
      expect(second?.clientSequence).toBe((first?.clientSequence ?? 0) + 1)
    })

    it('an older save answering last does not change the view', async () => {
      server = installFakeApi([home()])
      const releases = server.holdAllPreference('PUT')
      const user = setupUser()
      renderWithProviders(<MortgagesPage userId="user-1" />)
      await screen.findByRole('region', { name: 'Home Amortization Schedule' })

      await user.click(screen.getByRole('button', { name: 'Show Amortization Schedule' }))
      await user.click(screen.getByRole('button', { name: 'Show Burndown Chart' }))
      await waitFor(() => expect(releases).toHaveLength(2))

      await act(async () => {
        releases[1]?.()
        releases[0]?.()
      })

      expectOnlyChart()
    })

    it('a save that never answers still switches the view within 500 ms', async () => {
      server = installFakeApi([home()])
      server.holdPreference('PUT')
      renderWithProviders(<MortgagesPage userId="user-1" />)
      await screen.findByRole('region', { name: 'Home Amortization Schedule' })

      act(() => { screen.getByRole('button', { name: 'Show Amortization Schedule' }).click() })

      await within(timeline()).findByRole('table', undefined, { timeout: 500 })
      expectOnlySchedule()
    })

    it('a failed save shows no toast and keeps the chosen view', async () => {
      server = installFakeApi([home()])
      server.failPreference('PUT', problem(500))
      const user = setupUser()
      renderWithProviders(<MortgagesPage userId="user-1" />)
      await screen.findByRole('region', { name: 'Home Amortization Schedule' })

      await user.click(screen.getByRole('button', { name: 'Show Amortization Schedule' }))
      await waitFor(() => expect(server.preferenceRequests.some((request) => request.method === 'PUT')).toBe(true))
      await new Promise((resolve) => setTimeout(resolve, 50))

      expect(screen.queryByText(/couldn.t save/i)).not.toBeInTheDocument()
      expect(screen.getAllByRole('status').map((status) => status.textContent)).toEqual(['Showing Amortization Schedule'])
      expectOnlySchedule()
    })
  })
})

describe('MortgagesPage Bank Schedule values', () => {
  const bankCell = (row: number) => {
    const rows = within(timeline()).getAllByRole('row')
    return within(rows[row] as HTMLElement).getAllByRole('cell')[2]?.textContent ?? ''
  }

  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('shows calculated balances from the saved details', async () => {
    installFakeApi([home({ openingBalance: 100000, duration: 12 })], 'Schedule')
    renderWithProviders(<MortgagesPage userId="user-1" />)

    await screen.findByRole('table')
    await waitFor(() => expect(bankCell(1)).toMatch(/^\$\d{2},\d{3}\.\d{2}$/))
    expect(bankCell(12)).toBe('$0.00')
    expect(within(timeline()).getByRole('table')).toHaveAttribute('aria-rowcount', '13')
  })

  it('has no schedule values for saved details that no longer pass the rules', async () => {
    installFakeApi([home({ openingBalance: 100000, duration: 12, interestRateChanges: [] })], 'Schedule')
    renderWithProviders(<MortgagesPage userId="user-1" />)

    await screen.findByRole('region', { name: 'Home Amortization Schedule' })
    expect(within(timeline()).queryByRole('cell', { name: /^\$\d{2},\d{3}\.\d{2}$/ })).not.toBeInTheDocument()
  })
})

describe('MortgagesPage Forecast Balance values', () => {
  // 15 balances. The last 12 reductions have median 15.00 (Monthly).
  const reductions = [...Array<number>(8).fill(10), ...Array<number>(6).fill(20)]
  const history = reductions.reduce((list, reduction) => [...list, (list.at(-1) as number) - reduction], [1000])
    .map((balance) => balance.toFixed(2))

  /** The Forecast Balance cell of period 16, the first after the history. */
  const firstForecast = () => {
    const row = within(timeline()).getAllByRole('row')[16]
    return row ? within(row).getAllByRole('cell')[4]?.textContent : undefined
  }

  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('recalculates when the period balances are invalidated', async () => {
    const mortgage = home({ openingBalance: 100000, duration: 18 })
    const server = installFakeApi([mortgage], 'Schedule')
    server.accounts = [accountFor(mortgage)]
    server.balances = { currencyCode: 'AUD', periodCount: 18, balances: history, payments: paymentsFor(history) }
    const { queryClient } = renderWithProviders(<MortgagesPage userId="user-1" />)
    // 800.00 is left; 5.25% a year adds 3.50 and the median payment of 15.00 comes off.
    await waitFor(() => expect(firstForecast()).toBe('$788.50'))
    expect(server.balanceRequests).toHaveLength(1)

    const balances = [...history.slice(0, -1), '790.00']
    server.balances = { currencyCode: 'AUD', periodCount: 18, balances, payments: paymentsFor(balances) }
    await act(async () => {
      await queryClient.invalidateQueries({ queryKey: periodBalancesQueryKey })
    })

    await waitFor(() => expect(firstForecast()).toBe('$778.46'))
    expect(server.balanceRequests).toHaveLength(2)
  })
})

describe('MortgagesPage Actual Balance line', () => {
  const chart = () => within(timeline()).getByRole('img', { name: /balance over time/i })
  const actualLine = () => chart().querySelector('path[data-series="actual"][data-part="line"]')
  const lastActualY = () => Number((actualLine()?.getAttribute('d') ?? '').trim().split(' ').at(-1)?.split(',')[1])

  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('requests the balances of the card’s own account and updates the line when they are invalidated', async () => {
    const mortgage = home({ openingBalance: 100000, duration: 12 })
    const server = installFakeApi([mortgage])
    server.accounts = [accountFor(mortgage)]
    server.balances = { currencyCode: 'AUD', periodCount: 12, balances: ['90000.00', '80000.00'], payments: [] }
    const { queryClient } = renderWithProviders(<MortgagesPage userId="user-1" />)
    await waitFor(() => expect(actualLine()).not.toBeNull())
    expect(server.balanceRequests[0]).toContain(`accountId=${mortgage.accountId}`)
    const before = lastActualY()

    server.balances = { currencyCode: 'AUD', periodCount: 12, balances: ['90000.00', '50000.00'], payments: [] }
    await act(async () => {
      await queryClient.invalidateQueries({ queryKey: periodBalancesQueryKey })
    })

    await waitFor(() => expect(lastActualY()).not.toBe(before))
  })

  it('shows the Current Interest Rate of the mortgage details on the Today callout (043 FR-006)', async () => {
    const mortgage = home({
      openingBalance: 100000,
      duration: 12,
      interestRateChanges: [
        { newInterestRate: 5.25, effectiveDate: '2000-01-01' },
        { newInterestRate: 6.74, effectiveDate: '2000-03-01' },
      ],
    })
    const server = installFakeApi([mortgage])
    server.accounts = [accountFor(mortgage)]
    server.balances = { currencyCode: 'AUD', periodCount: 12, balances: ['90000.00', '80000.00'], payments: [] }
    renderWithProviders(<MortgagesPage userId="user-1" />)

    await waitFor(() => expect(chart().querySelector('[data-part="callout"][data-series="today"]'))
      .toHaveTextContent('(6.74% p.a.)'))
  })
})
