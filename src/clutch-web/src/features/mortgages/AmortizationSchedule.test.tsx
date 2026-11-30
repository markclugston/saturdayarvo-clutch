import { fireEvent, render, screen, within } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { AmortizationSchedule } from './AmortizationSchedule'
import { finalRepaymentDate } from './repaymentDates'

const monthly = { disbursalDate: '2023-11-29', paymentFrequency: 'Monthly' as const }

function cells(row: number): string[] {
  const table = screen.getByRole('table')
  const element = within(table).getAllByRole('row').find((item) => item.getAttribute('aria-rowindex') === String(row + 1))
  return within(element as HTMLElement).getAllByRole('cell').map((cell) => cell.textContent ?? '')
}

/** Puts the window over the last rows of a schedule of `rowCount` rows. */
function scrollToRow(row: number) {
  const scroller = screen.getByTestId('scroller')
  const rect = (top: number) => ({ top }) as DOMRect
  vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockImplementation(function mock(this: HTMLElement) {
    return this === scroller ? rect(0) : rect(-40 * row)
  })
  fireEvent.scroll(scroller)
  vi.restoreAllMocks()
}

/** The list sits `listTop` px down the panel and has itself scrolled `row` rows. */
function scrollListToRow(row: number, listTop: number) {
  const list = screen.getByRole('region', { name: 'Schedule Rows' })
  const scroller = screen.getByTestId('scroller')
  const rect = (top: number) => ({ top }) as DOMRect
  vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockImplementation(function mock(this: HTMLElement) {
    if (this === scroller) return rect(0)
    return this === list ? rect(listTop) : rect(listTop - 40 * row)
  })
  fireEvent.scroll(list)
  vi.restoreAllMocks()
}

describe('AmortizationSchedule', () => {
  it('is a read-only table with Period, Date and Bank Schedule headers and Duration rows', () => {
    render(<AmortizationSchedule duration={360} {...monthly} />)

    const table = screen.getByRole('table')
    expect(table).toHaveAttribute('aria-rowcount', '361')
    expect(within(table).getAllByRole('columnheader').map((header) => header.textContent))
      .toEqual(['Period', 'Date', 'Bank Schedule'])
    expect(cells(1)).toEqual(['1', '29 Dec 2023', 'Not yet calculated'])
    expect(cells(2)).toEqual(['2', '29 Jan 2024', 'Not yet calculated'])
    expect(cells(3)).toEqual(['3', '29 Feb 2024', 'Not yet calculated'])
    expect(within(table).queryAllByRole('textbox')).toHaveLength(0)
    expect(table.querySelectorAll('input, select, textarea, [contenteditable]')).toHaveLength(0)
  })

  it('dates the last row, period Duration, on the final repayment', () => {
    render(
      <div data-testid="scroller" style={{ overflowY: 'auto' }}>
        <AmortizationSchedule duration={360} {...monthly} />
      </div>,
    )

    scrollToRow(350)

    // 29 Nov 2053 is a Saturday.
    expect(cells(360)).toEqual(['360', '1 Dec 2053', 'Not yet calculated'])
    expect(screen.queryByText('361', { selector: 'td' })).not.toBeInTheDocument()
  })

  // 041 FR-008: no month-end clamping; a missing day rolls to the 1st of the next month.
  it('keeps the disbursal day and rolls a day missing from the month to the 1st of the next', () => {
    render(<AmortizationSchedule disbursalDate="2024-01-31" duration={3} paymentFrequency="Monthly" />)

    // No 31 Feb or 31 Apr; 31 Mar 2024 is a Sunday.
    expect([cells(1)[1], cells(2)[1], cells(3)[1]]).toEqual(['1 Mar 2024', '1 Apr 2024', '1 May 2024'])
  })

  // 041 US1 scenario 6, SC-005.
  it('rolls the missing 29 Feb 2025 to Saturday 1 Mar and moves it to Monday 3 Mar', () => {
    render(
      <div data-testid="scroller" style={{ overflowY: 'auto' }}>
        <AmortizationSchedule duration={360} {...monthly} />
      </div>,
    )

    scrollToRow(15)

    // 29 Jan 2025 is a Wednesday; 29 Mar 2025 a Saturday.
    expect([cells(14)[1], cells(15)[1], cells(16)[1]]).toEqual(['29 Jan 2025', '3 Mar 2025', '31 Mar 2025'])
  })

  // 041 US1 scenario 7.
  it('shows 1 May 2025, not 30 Apr 2025, for April when disbursed on the 31st', () => {
    render(<AmortizationSchedule disbursalDate="2025-01-31" duration={3} paymentFrequency="Monthly" />)

    expect(cells(3)[1]).toBe('1 May 2025')
  })

  // 041 US1 scenarios 1 and 5.
  it('moves a weekend date to the following Monday and still counts later dates from the disbursal date', () => {
    render(
      <div data-testid="scroller" style={{ overflowY: 'auto' }}>
        <AmortizationSchedule duration={360} {...monthly} />
      </div>,
    )

    scrollToRow(36)

    // 29 Nov 2026 is a Sunday.
    expect([cells(35)[1], cells(36)[1], cells(37)[1]]).toEqual(['29 Oct 2026', '30 Nov 2026', '29 Dec 2026'])
  })

  // 041 US1 scenario 3.
  it('moves a Saturday date two days to the Monday', () => {
    render(<AmortizationSchedule disbursalDate="2025-10-29" duration={1} paymentFrequency="Monthly" />)

    // 29 Nov 2025 is a Saturday.
    expect(cells(1)[1]).toBe('1 Dec 2025')
  })

  // 041 FR-006, SC-002, SC-003, US1 scenario 4: seven disbursal days cover every day of the week.
  it.each(['Weekly', 'Fortnightly', 'Monthly'] as const)(
    'shows no weekend date for %s and leaves weekday dates unchanged',
    (paymentFrequency) => {
      for (let day = 1; day <= 7; day += 1) {
        const disbursalDate = `2024-01-0${day}`
        const view = render(
          <AmortizationSchedule disbursalDate={disbursalDate} duration={12} paymentFrequency={paymentFrequency} />,
        )
        for (let period = 1; period <= 12; period += 1) {
          const calculated = new Date(`${finalRepaymentDate(disbursalDate, period, paymentFrequency)}T00:00:00Z`)
          const shown = new Date(`${cells(period)[1]} 00:00:00 UTC`)
          expect([0, 6]).not.toContain(shown.getUTCDay())
          const shift = ({ 0: 1, 6: 2 } as Partial<Record<number, number>>)[calculated.getUTCDay()] ?? 0
          expect(shown.getTime()).toBe(calculated.getTime() + shift * 86_400_000)
        }
        view.unmount()
      }
    },
  )

  it.each([
    ['Weekly', ['8 Jan 2024', '15 Jan 2024']],
    ['Fortnightly', ['15 Jan 2024', '29 Jan 2024']],
  ] as const)('steps %s periods by whole weeks from the disbursal date', (paymentFrequency, expected) => {
    render(<AmortizationSchedule disbursalDate="2024-01-01" duration={2} paymentFrequency={paymentFrequency} />)

    expect([cells(1)[1], cells(2)[1]]).toEqual(expected)
  })

  it('follows changes to the form values', () => {
    const { rerender } = render(<AmortizationSchedule duration={2} {...monthly} />)
    expect(cells(1)[1]).toBe('29 Dec 2023')

    rerender(<AmortizationSchedule disbursalDate="2024-03-15" duration={2} paymentFrequency="Weekly" />)

    expect([cells(1)[1], cells(2)[1]]).toEqual(['22 Mar 2024', '29 Mar 2024'])
  })

  it('shows a blank Date for a row whose date would pass 31 Dec 9999', () => {
    render(<AmortizationSchedule disbursalDate="9999-12-10" duration={4} paymentFrequency="Weekly" />)

    expect(cells(3)).toEqual(['3', '31 Dec 9999', 'Not yet calculated'])
    expect(cells(4)).toEqual(['4', '', 'Not yet calculated'])
  })

  it.each([
    ['disbursal date', { paymentFrequency: 'Monthly' as const }],
    ['payment frequency', { disbursalDate: '2023-11-29' }],
  ])('leaves the Date blank but keeps Duration rows without a %s', (_label, props) => {
    render(<AmortizationSchedule duration={3} {...props} />)

    expect(screen.getByRole('table')).toHaveAttribute('aria-rowcount', '4')
    expect(cells(1)).toEqual(['1', '', 'Not yet calculated'])
  })

  it('renders only a small window of a very large schedule', () => {
    render(<AmortizationSchedule duration={522_000} {...monthly} />)

    const table = screen.getByRole('table')
    expect(table).toHaveAttribute('aria-rowcount', '522001')
    expect(within(table).getAllByRole('row').length).toBeLessThan(60)
  })

  it('renders later rows after scrolling and keeps the header', () => {
    // The content area scrolls (not the schedule): 500 rows have moved above its top edge.
    render(
      <div data-testid="scroller" style={{ overflowY: 'auto' }}>
        <AmortizationSchedule duration={1000} {...monthly} />
      </div>,
    )

    scrollToRow(500)

    const rows = within(screen.getByRole('table')).getAllByRole('row')
    expect(rows[0]).toHaveAttribute('aria-rowindex', '1')
    expect(rows[0]?.closest('thead')).toHaveClass('sticky')
    expect(screen.getByText('501')).toBeInTheDocument()
    // 29 Aug 2065 is a Saturday.
    expect(cells(501)[1]).toBe('31 Aug 2065')
    expect(screen.queryByText('2', { selector: 'td' })).not.toBeInTheDocument()
  })

  it('puts its rows in a named, keyboard-focusable list that scrolls sideways', () => {
    const listRef = vi.fn()
    render(<AmortizationSchedule duration={12} listRef={listRef} {...monthly} />)

    const list = screen.getByRole('region', { name: 'Schedule Rows' })
    expect(listRef).toHaveBeenCalledWith(list)
    expect(list.firstElementChild).toBe(screen.getByRole('table'))
    expect(list).toHaveAttribute('tabindex', '0')
    expect(list).toHaveClass('overflow-x-auto', 'overflow-y-hidden', '[overflow-anchor:none]')
    expect(list).not.toHaveClass('flex-1')
  })

  it('gives the space standing in for unrendered rows no transition, so the list keeps its height', () => {
    render(<AmortizationSchedule duration={360} {...monthly} />)

    const spacers = screen.getByRole('table').querySelectorAll('tbody tr[aria-hidden="true"]')

    // The reduced-motion rule would otherwise change their height a frame after the rows.
    expect(spacers).toHaveLength(2)
    for (const spacer of Array.from(spacers)) {
      expect(spacer).toHaveClass('transition-none')
      expect(spacer.firstElementChild).toHaveClass('transition-none', 'p-0')
    }
  })

  it('is a captioned table with a held header and hairline rows of a fixed height', () => {
    render(<AmortizationSchedule duration={12} {...monthly} />)

    const table = screen.getByRole('table', { name: 'Repayment schedule by period' })
    expect(table.tagName).toBe('TABLE')
    expect(table).toHaveClass('table-fixed')
    expect(table.querySelector('thead')).toHaveClass('sticky', 'top-0', 'z-10', 'bg-raised')
    expect(table.querySelector('tbody')).toHaveClass('isolate')
    for (const header of within(table).getAllByRole('columnheader')) {
      expect(header).toHaveAttribute('scope', 'col')
    }
    const row = within(table).getAllByRole('row')[1]!
    expect(row).toHaveClass('hairline-b')
    expect(row).toHaveStyle({ height: '40px' })
  })

  it.each([0, 1000])('renders the rows its own list has scrolled to, %d px down the panel', (listTop) => {
    render(
      <div data-testid="scroller" style={{ overflowY: 'auto' }}>
        <AmortizationSchedule duration={1000} {...monthly} />
      </div>,
    )

    scrollListToRow(500, listTop)

    expect(cells(501)[1]).toBe('31 Aug 2065')
    expect(screen.queryByText('2', { selector: 'td' })).not.toBeInTheDocument()
  })

  it('redraws with the new row count when the saved duration changes', () => {
    const { rerender } = render(<AmortizationSchedule duration={5} {...monthly} />)
    expect(screen.getByRole('table')).toHaveAttribute('aria-rowcount', '6')

    rerender(<AmortizationSchedule duration={12} {...monthly} />)

    expect(screen.getByRole('table')).toHaveAttribute('aria-rowcount', '13')
    expect(screen.getByText('12')).toBeInTheDocument()
    expect(screen.queryByText('13', { selector: 'td' })).not.toBeInTheDocument()
  })

  it('shows the prompt instead of a table for a new mortgage', () => {
    const { container } = render(<AmortizationSchedule />)

    expect(screen.queryByRole('heading')).not.toBeInTheDocument()
    expect(container.querySelector('section')).toBeNull()
    expect(screen.getByText('Please enter your mortgage details')).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })
})

describe('AmortizationSchedule Bank Schedule values', () => {
  const schedule = [
    { period: 1, date: '2023-12-29', openingCents: 50000000, interestCents: 250000, repaymentCents: 299775, closingCents: 49950225 },
    { period: 2, date: '2024-01-29', openingCents: 49950225, interestCents: 249751, repaymentCents: 299775, closingCents: 49900201 },
    { period: 3, date: '2024-02-29', openingCents: 49900201, interestCents: 0, repaymentCents: 49900201, closingCents: 0 },
  ]

  it('shows each period closing balance, right aligned in the default text colour', () => {
    render(<AmortizationSchedule duration={3} schedule={schedule} {...monthly} />)

    expect(cells(1)).toEqual(['1', '29 Dec 2023', '$499,502.25'])
    expect(cells(2)[2]).toBe('$499,002.01')
    expect(cells(3)[2]).toBe('$0.00')
    const cell = screen.getByText('$499,502.25')
    expect(cell).toHaveClass('text-right', 'tabular-nums')
    expect(cell).not.toHaveClass('text-fg-secondary')
    expect(screen.getByRole('table')).toHaveAttribute('aria-rowcount', '4')
  })

  it('shows Not yet calculated without a schedule', () => {
    render(<AmortizationSchedule duration={3} {...monthly} />)

    expect(cells(1)[2]).toBe('Not yet calculated')
    expect(screen.getAllByText('Not yet calculated', { selector: 'td' })[0]).toHaveClass('text-fg-secondary')
  })
})
