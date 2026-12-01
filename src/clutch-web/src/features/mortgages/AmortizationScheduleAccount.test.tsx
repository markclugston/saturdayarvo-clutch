import { act, fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { apiRequest } from '@/lib/api/client'
import { AmortizationSchedule, BALANCES_FAILED_MESSAGE, ENTER_DETAILS_MESSAGE } from './AmortizationSchedule'
import { installFakeApi, NO_INTEREST, problem, renderWithProviders, type FakeServer } from './testSupport'

vi.mock('@/lib/api/client', async (importOriginal) => ({
  ...(await importOriginal<typeof import('@/lib/api/client')>()),
  apiRequest: vi.fn(),
}))

describe('AmortizationSchedule with a Mortgage Account', () => {
  const account = { id: '11111111-1111-4111-8111-111111111111', description: 'Offset Account', currencyCode: 'AUD' }
  const saved = { disbursalDate: '2026-01-01', paymentFrequency: 'Monthly' as const }
  let server: FakeServer

  beforeEach(() => {
    vi.resetAllMocks()
    server = installFakeApi([])
    server.accounts = [account]
  })

  it('adds a balance column right of Bank Schedule headed with the account description', async () => {
    server.balances = { currencyCode: 'AUD', periodCount: 4, balances: [null, '1000.50', '980.00'], payments: [] }
    renderWithProviders(<AmortizationSchedule accountId={account.id} duration={4} {...saved} />)

    expect(await screen.findByRole('columnheader', { name: 'Actual Balance' })).toBeInTheDocument()
    const table = screen.getByRole('table')
    expect(within(table).getAllByRole('columnheader').map((header) => header.textContent))
      .toEqual(['Period', 'Date', 'Bank Schedule', 'Actual Balance', 'Forecast Balance'])
    await waitFor(() => expect(within(table).getAllByRole('row')[2]).toHaveTextContent('$1,000.50'))
    const rows = within(table).getAllByRole('row').slice(1)
    expect(rows).toHaveLength(4)
    expect(within(rows[0] as HTMLElement).getAllByRole('cell')[3]).toHaveTextContent('')
    expect(within(rows[2] as HTMLElement).getAllByRole('cell')[3]).toHaveTextContent('$980.00')
    // Rows after the last returned balance are blank (FR-005).
    expect(within(rows[3] as HTMLElement).getAllByRole('cell')[3]).toHaveTextContent('')
    expect(table.querySelectorAll('input, select, textarea')).toHaveLength(0)
  })

  it('shows Duration rows with each period date beside its balance, mapping balances[k - 1] to period k', async () => {
    server.balances = { currencyCode: 'AUD', periodCount: 3, balances: ['1000.00', '990.00', '980.00'], payments: [] }
    renderWithProviders(<AmortizationSchedule accountId={account.id} duration={3} {...saved} />)

    expect(await screen.findByRole('columnheader', { name: 'Actual Balance' })).toBeInTheDocument()
    const table = screen.getByRole('table')
    await waitFor(() => expect(within(table).getAllByRole('row')[3]).toHaveTextContent('$980.00'))
    expect(table).toHaveAttribute('aria-rowcount', '4')
    const rows = within(table).getAllByRole('row').slice(1)
      .map((row) => within(row).getAllByRole('cell').map((cell) => cell.textContent))
    // 1 Feb 2026 and 1 Mar 2026 are Sundays (041 FR-003).
    expect(rows).toEqual([
      ['1', '2 Feb 2026', 'Not yet calculated', '$1,000.00', ''],
      ['2', '2 Mar 2026', 'Not yet calculated', '$990.00', ''],
      ['3', '1 Apr 2026', 'Not yet calculated', '$980.00', ''],
    ])
  })

  // 041 US1 scenario 2, SC-001: the balances are the server's for the moved dates; period 36 is 30 Nov 2026.
  it('shows the Monday balance beside the moved date of period 36 and none for period 37', async () => {
    server.balances = {
      currencyCode: 'AUD',
      periodCount: 360,
      balances: [...Array<null>(35).fill(null), '341841.51'],
      payments: [],
    }
    renderWithProviders(
      <div data-testid="scroller" style={{ overflowY: 'auto' }}>
        <AmortizationSchedule
          accountId={account.id}
          disbursalDate="2023-11-29"
          duration={360}
          paymentFrequency="Monthly"
        />
      </div>,
    )
    await screen.findByRole('columnheader', { name: 'Actual Balance' })
    const rowOf = (period: number) => {
      const row = within(screen.getByRole('table')).getAllByRole('row')
        .find((item) => item.getAttribute('aria-rowindex') === String(period + 1))
      return within(row as HTMLElement).getAllByRole('cell').map((cell) => cell.textContent)
    }
    const scroller = screen.getByTestId('scroller')
    vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockImplementation(function mock(this: HTMLElement) {
      return { top: this === scroller ? 0 : -40 * 36 } as DOMRect
    })
    fireEvent.scroll(scroller)
    vi.restoreAllMocks()

    await waitFor(() => expect(rowOf(36)[3]).toBe('$341,841.51'))
    expect(rowOf(36).slice(0, 2)).toEqual(['36', '30 Nov 2026'])
    expect(rowOf(37).slice(0, 2)).toEqual(['37', '29 Dec 2026'])
    expect(rowOf(37)[3]).toBe('')
  })

  it('keeps the dates and shows the balance error when the request is refused for a mortgage past 31 Dec 9999', async () => {
    server.balancesError = problem(400, {
      errors: { duration: ['The final repayment date would be later than 31 Dec 9999'] },
    })
    renderWithProviders(
      <AmortizationSchedule
        accountId={account.id}
        disbursalDate="9999-12-10"
        duration={4}
        paymentFrequency="Weekly"
      />,
    )

    expect(await screen.findByText(BALANCES_FAILED_MESSAGE)).toBeInTheDocument()
    const rows = within(screen.getByRole('table')).getAllByRole('row').slice(1)
      .map((row) => within(row).getAllByRole('cell').map((cell) => cell.textContent))
    expect(rows[0]?.slice(0, 2)).toEqual(['1', '17 Dec 9999'])
    expect(rows[2]?.slice(0, 2)).toEqual(['3', '31 Dec 9999'])
    expect(rows[3]?.slice(0, 2)).toEqual(['4', ''])
  })

  it('sends all three of disbursal date, frequency and duration', async () => {
    renderWithProviders(<AmortizationSchedule accountId={account.id} duration={3} {...saved} />)

    await waitFor(() => expect(server.balanceRequests).toHaveLength(1))
    const params = new URLSearchParams(server.balanceRequests[0])
    expect(params.get('accountId')).toBe(account.id)
    expect(params.get('disbursalDate')).toBe('2026-01-01')
    expect(params.get('frequency')).toBe('Monthly')
    expect(params.get('duration')).toBe('3')
  })

  it('has no column and no balances request without an account, and still shows dates and Duration rows', () => {
    renderWithProviders(<AmortizationSchedule duration={3} {...saved} />)

    expect(screen.getAllByRole('columnheader')).toHaveLength(3)
    expect(screen.getByRole('table')).toHaveAttribute('aria-rowcount', '4')
    expect(within(screen.getAllByRole('row')[1] as HTMLElement).getAllByRole('cell')[1]).toHaveTextContent('2 Feb 2026')
    expect(server.balanceRequests).toHaveLength(0)
  })

  it('treats an account missing from the list as none', async () => {
    renderWithProviders(
      <AmortizationSchedule accountId="99999999-9999-4999-8999-999999999999" duration={3} {...saved} />,
    )

    await waitFor(() => expect(vi.mocked(apiRequest)).toHaveBeenCalled())
    expect(screen.getAllByRole('columnheader')).toHaveLength(3)
    expect(server.balanceRequests).toHaveLength(0)
  })

  it('shows a spinner and a busy table with its rows while the balances load', async () => {
    const release = server.holdBalances()
    renderWithProviders(<AmortizationSchedule accountId={account.id} duration={3} {...saved} />)

    await waitFor(() => expect(screen.getByRole('table')).toHaveAttribute('aria-busy', 'true'))
    const status = screen.getByRole('status')
    expect(status).toHaveTextContent('Loading account balances…')
    expect(status).not.toHaveClass('sr-only')
    expect(status.querySelector('svg')).toHaveClass('animate-spin')
    expect(screen.getByRole('table')).toHaveAttribute('aria-rowcount', '4')
    await act(async () => release())
    await waitFor(() => expect(screen.getByRole('table')).not.toHaveAttribute('aria-busy'))
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
  })

  it('loads the balances again on Retry, keeping the schedule rows meanwhile', async () => {
    server.balancesError = problem(500)
    const user = userEvent.setup()
    renderWithProviders(<AmortizationSchedule accountId={account.id} duration={3} {...saved} />)
    expect(await screen.findByText(BALANCES_FAILED_MESSAGE)).toBeInTheDocument()
    expect(screen.getByRole('table')).toHaveAttribute('aria-rowcount', '4')

    server.balancesError = undefined
    server.balances = { currencyCode: 'AUD', periodCount: 3, balances: ['1000.00', '990.00', '980.00'], payments: [] }
    await user.click(screen.getByRole('button', { name: 'Retry' }))

    await waitFor(() => expect(within(screen.getByRole('table')).getByText('$980.00')).toBeInTheDocument())
    expect(screen.queryByText(BALANCES_FAILED_MESSAGE)).not.toBeInTheDocument()
    expect(server.balanceRequests).toHaveLength(2)
  })

  it('shows a generic message and blank cells when balances fail to load', async () => {
    server.balancesError = problem(500, { detail: 'secret server detail' })
    renderWithProviders(<AmortizationSchedule accountId={account.id} duration={3} {...saved} />)

    expect(await screen.findByText(BALANCES_FAILED_MESSAGE)).toBeInTheDocument()
    expect(screen.queryByText(/secret server detail/)).not.toBeInTheDocument()
    expect(screen.getByRole('table')).toHaveAttribute('aria-rowcount', '4')
  })

  it('shows monthly fallback rows with only Period and the balance filled when details are incomplete', async () => {
    server.balances = { currencyCode: 'AUD', periodCount: 2, balances: ['500.00', '400.00'], payments: [] }
    renderWithProviders(<AmortizationSchedule accountId={account.id} />)

    const table = await screen.findByRole('table')
    await waitFor(() => expect(within(table).getAllByRole('row')).toHaveLength(3))
    const params = new URLSearchParams(server.balanceRequests[0])
    expect([...params.keys()]).toEqual(['accountId'])
    const first = within(within(table).getAllByRole('row')[1] as HTMLElement).getAllByRole('cell')
    expect(first.map((cell) => cell.textContent)).toEqual(['1', '', '', '$500.00', ''])
    const second = within(within(table).getAllByRole('row')[2] as HTMLElement).getAllByRole('cell')
    expect(second.map((cell) => cell.textContent)).toEqual(['2', '', '', '$400.00', ''])
  })

  it('shows the enter-details prompt when the fallback has no balance-bearing transactions', async () => {
    server.balances = { currencyCode: 'AUD', periodCount: 0, balances: [], payments: [] }
    renderWithProviders(<AmortizationSchedule accountId={account.id} />)

    expect(await screen.findByText(ENTER_DETAILS_MESSAGE)).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })

  it('switches from fallback rows to the mortgage periods once its details are saved', async () => {
    server.balances = { currencyCode: 'AUD', periodCount: 1, balances: ['500.00'], payments: [] }
    function Harness() {
      const [isSaved, setSaved] = useState(false)
      return (
        <>
          <button onClick={() => setSaved(true)} type="button">Save details</button>
          {isSaved
            ? <AmortizationSchedule accountId={account.id} duration={3} {...saved} />
            : <AmortizationSchedule accountId={account.id} />}
        </>
      )
    }
    renderWithProviders(<Harness />)
    await waitFor(() => expect(screen.getByRole('table')).toHaveAttribute('aria-rowcount', '2'))

    server.balances = { currencyCode: 'AUD', periodCount: 4, balances: [null, '1.00'], payments: [] }
    await userEvent.click(screen.getByRole('button', { name: 'Save details' }))

    await waitFor(() => expect(screen.getByRole('table')).toHaveAttribute('aria-rowcount', '4'))
    const firstRow = within(screen.getByRole('table')).getAllByRole('row')[1] as HTMLElement
    expect(within(firstRow).getAllByRole('cell').map((cell) => cell.textContent).slice(0, 3))
      .toEqual(['1', '2 Feb 2026', 'Not yet calculated'])
  })
})

describe('AmortizationSchedule with a Mortgage Account and a calculated schedule', () => {
  it('shows Bank Schedule and Actual Balance side by side', async () => {
    const account = { id: '11111111-1111-4111-8111-111111111111', description: 'Offset Account', currencyCode: 'AUD' }
    vi.resetAllMocks()
    const server = installFakeApi([])
    server.accounts = [account]
    server.balances = { currencyCode: 'AUD', periodCount: 2, balances: ['1000.50', '980.00'], payments: [] }
    const schedule = [
      { period: 1, date: '2026-02-02', openingCents: 100000, interestCents: 500, repaymentCents: 50500, closingCents: 50000 },
      { period: 2, date: '2026-03-02', openingCents: 50000, interestCents: 250, repaymentCents: 50250, closingCents: 0 },
    ]
    renderWithProviders(
      <AmortizationSchedule
        accountId={account.id}
        disbursalDate="2026-01-01"
        duration={2}
        paymentFrequency="Monthly"
        schedule={schedule}
      />,
    )

    await screen.findByRole('columnheader', { name: 'Actual Balance' })
    await screen.findByText('$980.00')
    const table = screen.getByRole('table')
    const rows = within(table).getAllByRole('row').slice(1)
    expect(within(rows[0] as HTMLElement).getAllByRole('cell').map((cell) => cell.textContent))
      .toEqual(['1', '2 Feb 2026', '$500.00', '$1,000.50', ''])
    expect(within(rows[1] as HTMLElement).getAllByRole('cell').map((cell) => cell.textContent))
      .toEqual(['2', '2 Mar 2026', '$0.00', '$980.00', ''])
  })
})

describe('AmortizationSchedule Forecast Balance column', () => {
  const account = { id: '11111111-1111-4111-8111-111111111111', description: 'Offset Account', currencyCode: 'AUD' }
  const saved = { disbursalDate: '2026-01-01', paymentFrequency: 'Monthly' as const }
  let server: FakeServer

  beforeEach(() => {
    vi.resetAllMocks()
    server = installFakeApi([])
    server.accounts = [account]
    server.balances = {
      currencyCode: 'AUD',
      periodCount: 6,
      balances: [null, '300.00', '200.00'],
      payments: ['0.00', '0.00', '100.00'],
    }
  })

  const forecastCells = () => within(screen.getByRole('table')).getAllByRole('row').slice(1)
    .map((row) => within(row).getAllByRole('cell')[4]?.textContent)

  const linked = (rateChanges = NO_INTEREST) => (
    <AmortizationSchedule accountId={account.id} duration={6} rateChanges={rateChanges} {...saved} />
  )

  async function renderLinked() {
    const view = renderWithProviders(linked())
    await screen.findByRole('columnheader', { name: 'Forecast Balance' })
    await waitFor(() => expect(screen.getByRole('table')).not.toHaveAttribute('aria-busy'))
    return view
  }

  it('is immediately right of Actual Balance', async () => {
    await renderLinked()

    expect(screen.getAllByRole('columnheader').map((header) => header.textContent))
      .toEqual(['Period', 'Date', 'Bank Schedule', 'Actual Balance', 'Forecast Balance'])
  })

  it('is blank up to the last Actual Balance, then shows one $0.00 followed by blanks, without a Bank Schedule', async () => {
    await renderLinked()

    expect(forecastCells()).toEqual(['', '', '', '$100.00', '$0.00', ''])
    expect(within(screen.getByRole('table')).getAllByText('Not yet calculated')).toHaveLength(6)
  })

  // 042 SC-001: 1% a month. Interest 2.00 on 200.00, 1.02 on 102.00 and 0.03 on 3.02.
  it('adds each row interest from the rate changes and subtracts the median payment', async () => {
    renderWithProviders(linked([{ annualRatePercent: 12, effectiveDate: '2026-01-01' }]))

    await waitFor(() => expect(forecastCells()).toEqual(['', '', '', '$102.00', '$3.02', '$0.00']))
  })

  it('is blank without rate changes', async () => {
    renderWithProviders(<AmortizationSchedule accountId={account.id} duration={6} {...saved} />)

    await waitFor(() => expect(screen.getByRole('table')).toHaveTextContent('$200.00'))
    expect(forecastCells()).toEqual(Array(6).fill(''))
  })

  // 042 US1 scenario 7.
  it('recalculates for new rate changes without reloading the balances', async () => {
    const changed = [{ annualRatePercent: 12, effectiveDate: '2026-01-01' }]
    function Harness() {
      const [rateChanges, setRateChanges] = useState(NO_INTEREST)
      return (
        <>
          <button onClick={() => setRateChanges(changed)} type="button">Change rate</button>
          {linked(rateChanges)}
        </>
      )
    }
    renderWithProviders(<Harness />)
    await waitFor(() => expect(forecastCells()[3]).toBe('$100.00'))

    await userEvent.click(screen.getByRole('button', { name: 'Change rate' }))

    expect(forecastCells()[3]).toBe('$102.00')
    expect(server.balanceRequests).toHaveLength(1)
  })

  it('right aligns the header and cells with tabular figures', async () => {
    await renderLinked()

    expect(screen.getByRole('columnheader', { name: 'Forecast Balance' })).toHaveClass('text-right')
    expect(screen.getByRole('cell', { name: '$100.00' })).toHaveClass('text-right', 'tabular-nums')
  })

  it('is blank while the balances load', async () => {
    const release = server.holdBalances()
    renderWithProviders(linked())

    await screen.findByRole('columnheader', { name: 'Forecast Balance' })
    expect(forecastCells()).toEqual(Array(6).fill(''))
    await act(async () => release())
    await waitFor(() => expect(forecastCells()[3]).toBe('$100.00'))
  })

  it('is blank when the balances fail to load', async () => {
    server.balancesError = problem(500)
    renderWithProviders(linked())

    expect(await screen.findByText(BALANCES_FAILED_MESSAGE)).toBeInTheDocument()
    expect(screen.getByRole('columnheader', { name: 'Forecast Balance' })).toBeInTheDocument()
    expect(forecastCells()).toEqual(Array(6).fill(''))
  })

  it('is shown blank in the monthly fallback', async () => {
    server.balances = { currencyCode: 'AUD', periodCount: 3, balances: ['300.00', '200.00', null], payments: [] }
    renderWithProviders(<AmortizationSchedule accountId={account.id} />)

    await screen.findByRole('columnheader', { name: 'Forecast Balance' })
    await waitFor(() => expect(forecastCells()).toHaveLength(3))
    expect(forecastCells()).toEqual(['', '', ''])
  })

  it('is shown blank with no Actual Balance data', async () => {
    server.balances = { currencyCode: 'AUD', periodCount: 0, balances: [], payments: [] }
    await renderLinked()

    expect(forecastCells()).toEqual(Array(6).fill(''))
  })

  it('is absent without an account, and only the linked table is wider', async () => {
    const plain = renderWithProviders(<AmortizationSchedule duration={6} {...saved} />)

    expect(screen.queryByRole('columnheader', { name: 'Forecast Balance' })).not.toBeInTheDocument()
    expect(screen.getByRole('table')).toHaveClass('min-w-80')
    expect(screen.getByRole('table')).not.toHaveClass('min-w-140')
    plain.unmount()

    await renderLinked()
    expect(screen.getByRole('table')).toHaveClass('min-w-140')
    expect(screen.getByRole('table')).not.toHaveClass('min-w-80')
  })

  it('shows the forecast for 1,560 periods within 500 ms of the balances', async () => {
    server.balances = {
      currencyCode: 'AUD',
      periodCount: 1560,
      balances: ['100000.00', '99950.00'],
      payments: ['0.00', '50.00'],
    }
    const release = server.holdBalances()
    // 1% a year: interest stays under the payment, so all 1,558 rows after the balances are forecast.
    renderWithProviders(
      <AmortizationSchedule
        accountId={account.id}
        disbursalDate="2026-01-01"
        duration={1560}
        paymentFrequency="Weekly"
        rateChanges={[{ annualRatePercent: 1, effectiveDate: '2026-01-01' }]}
      />,
    )
    await screen.findByRole('columnheader', { name: 'Forecast Balance' })
    await waitFor(() => expect(server.balanceRequests).toHaveLength(1))

    const start = performance.now()
    await act(async () => release())
    // Interest on 99,950.00 is 19.22.
    await waitFor(() => expect(forecastCells()[2]).toBe('$99,919.22'))

    expect(performance.now() - start).toBeLessThan(500)
  })
})
