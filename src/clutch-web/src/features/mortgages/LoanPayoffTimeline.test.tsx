import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { LoanPayoffTimeline } from './LoanPayoffTimeline'
import { installFakeApi, renderWithProviders } from './testSupport'

vi.mock('@/lib/api/client', async (importOriginal) => ({
  ...(await importOriginal<typeof import('@/lib/api/client')>()),
  apiRequest: vi.fn(),
}))
// What the hook does with the elements is covered by its own tests.
const pinned = vi.hoisted(() => ({ trackRef: vi.fn(), listRef: vi.fn(), spacerRef: vi.fn() }))
vi.mock('@/lib/usePinnedList', () => ({ usePinnedList: () => pinned }))

describe('LoanPayoffTimeline', () => {
  it('is a section labelled by its Amortization Schedule heading', () => {
    render(<LoanPayoffTimeline duration={12} onSwitch={vi.fn()} saved view="Burndown" />)

    const group = screen.getByRole('region', { name: 'Amortization Schedule' })
    expect(group.tagName).toBe('SECTION')
    expect(screen.getByRole('heading', { level: 2, name: 'Amortization Schedule' })).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Mortgage Burndown' })).not.toBeInTheDocument()
  })

  it('uses the title it is given as its heading, and each card has its own heading id', () => {
    render(
      <>
        <LoanPayoffTimeline duration={12} onSwitch={vi.fn()} saved title="Home Amortization Schedule" view="Burndown" />
        <LoanPayoffTimeline duration={12} onSwitch={vi.fn()} saved title="Beach House Amortization Schedule" view="Burndown" />
      </>,
    )

    const headings = screen.getAllByRole('heading', { level: 2 })
    expect(headings.map((heading) => heading.textContent))
      .toEqual(['Home Amortization Schedule', 'Beach House Amortization Schedule'])
    expect(new Set(headings.map((heading) => heading.id)).size).toBe(2)
    expect(screen.getByRole('region', { name: 'Beach House Amortization Schedule' })).toBeInTheDocument()
  })

  it('shows only the burndown chart with a switch to the schedule', () => {
    render(<LoanPayoffTimeline duration={12} onSwitch={vi.fn()} saved view="Burndown" />)

    expect(screen.getByRole('img', { name: /balance over time/i })).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
    const button = screen.getByRole('button', { name: 'Show Amortization Schedule' })
    expect(button).not.toHaveAttribute('aria-pressed')
    expect(button.querySelector('svg')).toHaveAttribute('aria-hidden', 'true')
    expect(screen.getByRole('status')).toHaveTextContent('Showing Burndown Chart')
  })

  it('shows only the schedule with a switch to the chart', () => {
    render(<LoanPayoffTimeline duration={12} onSwitch={vi.fn()} saved view="Schedule" />)

    expect(screen.getByRole('table')).toBeInTheDocument()
    expect(screen.queryByRole('img', { name: /balance over time/i })).not.toBeInTheDocument()
    const button = screen.getByRole('button', { name: 'Show Burndown Chart' })
    expect(button).not.toHaveAttribute('aria-pressed')
    expect(screen.getByRole('status')).toHaveTextContent('Showing Amortization Schedule')
  })

  it('stops its card while the schedule list scrolls', () => {
    pinned.listRef.mockClear()
    render(<LoanPayoffTimeline duration={12} onSwitch={vi.fn()} saved view="Schedule" />)

    const card = screen.getByRole('region', { name: 'Amortization Schedule' })
    const track = card.parentElement!
    const spacer = card.nextElementSibling!
    expect(card).toHaveClass('sticky', 'top-0')
    expect(track.firstElementChild).toBe(card)
    expect(track).toHaveClass('flex', 'flex-1', 'flex-col', '[overflow-anchor:none]')
    expect(spacer).toHaveAttribute('aria-hidden', 'true')
    expect(spacer).toHaveClass('shrink-0')
    expect(pinned.trackRef).toHaveBeenCalledWith(track)
    expect(pinned.spacerRef).toHaveBeenCalledWith(spacer)
    expect(pinned.listRef).toHaveBeenCalledWith(screen.getByRole('region', { name: 'Schedule Rows' }))
  })

  it('leaves the burndown chart card scrolling with the page', () => {
    pinned.listRef.mockClear()
    render(<LoanPayoffTimeline duration={12} onSwitch={vi.fn()} saved view="Burndown" />)

    expect(screen.getByRole('region', { name: 'Amortization Schedule' })).not.toHaveClass('sticky')
    expect(pinned.listRef).not.toHaveBeenCalled()
  })

  it('keeps the status line visually hidden', () => {
    render(<LoanPayoffTimeline duration={12} onSwitch={vi.fn()} saved view="Burndown" />)

    expect(screen.getByRole('status')).toHaveClass('sr-only')
  })

  it('shows a tooltip with the same wording as the button on hover', async () => {
    const user = userEvent.setup()
    render(<LoanPayoffTimeline duration={12} onSwitch={vi.fn()} saved view="Burndown" />)

    await user.hover(screen.getByRole('button', { name: 'Show Amortization Schedule' }))

    expect(await screen.findByText('Show Amortization Schedule', { selector: '[data-slot="tooltip-popup"]' }))
      .toBeInTheDocument()
  })

  it('calls onSwitch from a click, Enter and Space', async () => {
    const user = userEvent.setup()
    const onSwitch = vi.fn()
    render(<LoanPayoffTimeline duration={12} onSwitch={onSwitch} saved view="Burndown" />)
    const button = screen.getByRole('button', { name: 'Show Amortization Schedule' })

    await user.click(button)
    button.focus()
    await user.keyboard('{Enter}')
    await user.keyboard(' ')

    expect(onSwitch).toHaveBeenCalledTimes(3)
  })

  it('shows the enter-details prompt in both views for an unsaved mortgage', () => {
    const { rerender } = render(<LoanPayoffTimeline onSwitch={vi.fn()} saved={false} view="Burndown" />)
    expect(screen.getByText('Please enter your mortgage details')).toBeInTheDocument()

    rerender(<LoanPayoffTimeline onSwitch={vi.fn()} saved={false} view="Schedule" />)
    expect(screen.getByText('Please enter your mortgage details')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Show Burndown Chart' })).toBeEnabled()
  })
})

describe('LoanPayoffTimeline calculation', () => {
  const calculation = {
    openingBalanceCents: 50000000,
    disbursalDate: '2023-11-29',
    duration: 360,
    paymentFrequency: 'Monthly' as const,
    rateChanges: [{ annualRatePercent: 6, effectiveDate: '2023-11-29' }],
  }

  it('shows the calculated balances in the table', () => {
    render(
      <LoanPayoffTimeline
        calculation={calculation}
        disbursalDate="2023-11-29"
        duration={360}
        onSwitch={vi.fn()}
        paymentFrequency="Monthly"
        saved
        view="Schedule"
      />,
    )

    expect(screen.getByText('$499,502.25')).toBeInTheDocument()
    expect(screen.getByText('$499,002.01')).toBeInTheDocument()
  })

  it('shows Not yet calculated for the table and the existing message for the chart without inputs', () => {
    const { rerender } = render(<LoanPayoffTimeline duration={12} onSwitch={vi.fn()} saved view="Schedule" />)
    expect(screen.getAllByText('Not yet calculated').length).toBeGreaterThan(0)

    rerender(<LoanPayoffTimeline duration={12} onSwitch={vi.fn()} saved view="Burndown" />)
    expect(screen.getByText('The burn down will appear once the schedule is calculated.')).toBeInTheDocument()
  })

  it('draws the same schedule on the chart and redraws when the inputs change', () => {
    const { rerender } = render(<LoanPayoffTimeline calculation={calculation} onSwitch={vi.fn()} saved view="Burndown" />)
    const points = () => screen.getByRole('img').querySelector('path[data-series="schedule"][data-part="line"]')?.getAttribute('d') ?? ''
    // One vertex at the start plus one per segment.
    const vertexCount = () => points().split(/ [CL] /).length
    expect(vertexCount()).toBe(361)
    const before = points()

    rerender(<LoanPayoffTimeline calculation={{ ...calculation, duration: 12 }} onSwitch={vi.fn()} saved view="Burndown" />)

    expect(vertexCount()).toBe(13)
    expect(points()).not.toBe(before)
    expect(screen.queryByText('The burn down will appear once the schedule is calculated.')).not.toBeInTheDocument()
  })
})

describe('LoanPayoffTimeline Actual Balance', () => {
  const account = { id: '11111111-1111-4111-8111-111111111111', description: 'Offset Account', currencyCode: 'AUD' }
  const calculation = {
    openingBalanceCents: 50000000,
    disbursalDate: '2023-11-29',
    duration: 12,
    paymentFrequency: 'Monthly' as const,
    rateChanges: [{ annualRatePercent: 6, effectiveDate: '2023-11-29' }],
  }

  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('gives the chart the account and the calculation, and draws the Actual Balance line', async () => {
    const server = installFakeApi([])
    server.accounts = [account]
    server.balances = {
      currencyCode: 'AUD',
      periodCount: 12,
      balances: ['480000.00', '470000.00'],
      payments: ['0.00', '10000.00'],
    }
    renderWithProviders(
      <LoanPayoffTimeline accountId={account.id} calculation={calculation} onSwitch={vi.fn()} saved view="Burndown" />,
    )

    // Bank Schedule, Actual Balance and the Forecast Balance the falling balances give.
    await waitFor(() => expect(screen.getByRole('img').querySelectorAll('path[data-part="line"]')).toHaveLength(3))
    expect(screen.getByRole('img')).toHaveTextContent('Actual Balance')
    expect(screen.getByRole('img')).toHaveTextContent('Forecast Balance')
    const params = new URLSearchParams(server.balanceRequests[0])
    expect(params.get('accountId')).toBe(account.id)
    expect(params.get('disbursalDate')).toBe('2023-11-29')
    expect(params.get('frequency')).toBe('Monthly')
    expect(params.get('duration')).toBe('12')
  })

  // 042 FR-005: 6% a year on 470,000.00 is 2,350.00 a month.
  it('gives the schedule table the rate changes for its Forecast Balance without a calculation', async () => {
    const server = installFakeApi([])
    server.accounts = [account]
    server.balances = {
      currencyCode: 'AUD',
      periodCount: 12,
      balances: ['480000.00', '470000.00'],
      payments: ['0.00', '10000.00'],
    }
    renderWithProviders(
      <LoanPayoffTimeline
        accountId={account.id}
        disbursalDate={calculation.disbursalDate}
        duration={calculation.duration}
        onSwitch={vi.fn()}
        paymentFrequency={calculation.paymentFrequency}
        rateChanges={calculation.rateChanges}
        saved
        view="Schedule"
      />,
    )

    expect(await screen.findByRole('cell', { name: '$462,350.00' })).toBeInTheDocument()
  })
})

describe('LoanPayoffTimeline Burndown layout', () => {
  const account = { id: '11111111-1111-4111-8111-111111111111', description: 'Offset Account', currencyCode: 'AUD' }
  const calculation = {
    openingBalanceCents: 50000000,
    disbursalDate: '2023-11-29',
    duration: 360,
    paymentFrequency: 'Monthly' as const,
    rateChanges: [{ annualRatePercent: 6, effectiveDate: '2023-11-29' }],
  }

  beforeEach(() => {
    vi.resetAllMocks()
  })

  function renderWithBalances(balances: string[], payments: string[]) {
    const server = installFakeApi([])
    server.accounts = [account]
    server.balances = { currencyCode: 'AUD', periodCount: 360, balances, payments }
    renderWithProviders(
      <LoanPayoffTimeline
        accountId={account.id}
        calculation={calculation}
        currentRate="6"
        onSwitch={vi.fn()}
        saved
        view="Burndown"
      />,
    )
    return server
  }

  const values = () => Array.from(document.querySelectorAll('[data-slot="payoff-box"] dd')).map((cell) => cell.textContent)
  const timeline = () => screen.getByRole('figure', { name: 'Payoff Timeline' })

  it('shows the subtitle, the boxes, the chart and the timeline in order (043 FR-001, FR-012)', () => {
    render(<LoanPayoffTimeline calculation={calculation} onSwitch={vi.fn()} saved view="Burndown" />)

    const parts = [
      screen.getByRole('heading', { level: 2, name: 'Amortization Schedule' }),
      screen.getByText('Your Mortgage Balance Over Time'),
      screen.getByText('Forecast Payoff'),
      screen.getByText('Estimated Interest Saved'),
      screen.getByText('Forecast Assumptions'),
      screen.getByRole('img', { name: /balance over time/i }),
      timeline(),
    ]
    parts.slice(1).forEach((part, index) => {
      expect(parts[index]?.compareDocumentPosition(part)).toBe(Node.DOCUMENT_POSITION_FOLLOWING)
    })
    expect(screen.getByRole('button', { name: 'Show Amortization Schedule' })).toBeInTheDocument()
  })

  it('shows dashes in the boxes and the Bank Schedule only in the timeline without an account (043 FR-011)', () => {
    render(<LoanPayoffTimeline calculation={calculation} onSwitch={vi.fn()} saved view="Burndown" />)

    expect(values()).toEqual(['-', '-', '-', 'vs. Bank Schedule', '-', '-'])
    expect(timeline()).toHaveTextContent('Dec 2053')
    expect(timeline().querySelectorAll('[data-part="bar"]')).toHaveLength(1)
  })

  it('shows dashes everywhere without a calculation (043 Edge Cases)', () => {
    render(<LoanPayoffTimeline duration={12} onSwitch={vi.fn()} saved view="Burndown" />)

    expect(values()).toEqual(['-', '-', '-', 'vs. Bank Schedule', '-', '-'])
    expect(timeline().querySelector('[data-part="bar"]')).toBeNull()
  })

  it('shows only the prompt for an unsaved mortgage without details', () => {
    render(<LoanPayoffTimeline onSwitch={vi.fn()} saved={false} view="Burndown" />)

    expect(screen.getByText('Please enter your mortgage details')).toBeInTheDocument()
    expect(document.querySelector('[data-slot="payoff-box"]')).toBeNull()
    expect(screen.queryByRole('figure')).not.toBeInTheDocument()
  })

  it('keeps the Schedule view free of the subtitle, boxes and timeline, with its smaller heading', () => {
    render(<LoanPayoffTimeline calculation={calculation} duration={360} onSwitch={vi.fn()} saved view="Schedule" />)

    expect(screen.getByRole('heading', { level: 2 })).toHaveClass('text-base')

    expect(screen.queryByText('Your Mortgage Balance Over Time')).not.toBeInTheDocument()
    expect(document.querySelector('[data-slot="payoff-box"]')).toBeNull()
    expect(screen.queryByRole('figure')).not.toBeInTheDocument()
  })

  it('feeds the boxes, chart and timeline from one balances request, with the current rate', async () => {
    // 6% on 480,000.00 is 2,400.00, so $20,000.00 payments pay it off well before December 2053.
    const server = renderWithBalances(['500000.00', '480000.00'], ['0.00', '20000.00'])

    await waitFor(() => expect(values()[0]).toMatch(/^[A-Z][a-z]{2} 20\d\d$/))
    const [payoff, earlier, interest, , rate, payment] = values()
    expect(earlier).toMatch(/^2\d years earlier$/)
    expect(interest).toMatch(/^\$[\d,]+$/)
    expect(rate).toBe('6.00% p.a.')
    expect(payment).toMatch(/20,000\.00 Repayment$/)
    expect(timeline()).toHaveTextContent(payoff ?? '')
    expect(timeline()).toHaveTextContent(earlier ?? '')
    const chart = screen.getByRole('img', { name: /balance over time/i })
    expect(chart.querySelector('[data-part="callout"][data-series="forecast-payoff"]')).toHaveTextContent(payoff ?? '')
    expect(chart.querySelector('[data-part="callout"][data-series="today"]')).toHaveTextContent('(6.00% p.a.)')
    expect(chart.querySelector('[data-part="interest-saved"]')).toHaveTextContent(interest ?? '')
    expect(server.balanceRequests).toHaveLength(1)
  })

  // A later positive balance would give a forecast rate and payment, which a paid off mortgage must not show.
  it('shows dashes for the forecast assumptions of a paid off mortgage (043 FR-002, FR-015)', async () => {
    renderWithBalances(['10000.00', '0.00', '5000.00'], ['0.00', '10000.00', '1000.00'])

    await waitFor(() => expect(values()[0]).toBe('Jan 2024'))
    expect(values().slice(4)).toEqual(['-', '-'])
  })

  it('shows the savings as dashes when behind, keeping dates and balances (043 SC-003)', async () => {
    renderWithBalances(['500100.00', '500000.00'], ['0.00', '100.00'])

    await waitFor(() => expect(screen.getByRole('img')).toHaveTextContent('Today'))
    expect(values()).toEqual(['-', '-', '-', 'vs. Bank Schedule', '-', '-'])
    expect(screen.getByRole('img')).toHaveTextContent('$500,000')
    expect(screen.getByRole('img')).toHaveTextContent('(6.00% p.a.)')
    expect(timeline()).toHaveTextContent('Dec 2053')
  })
})
