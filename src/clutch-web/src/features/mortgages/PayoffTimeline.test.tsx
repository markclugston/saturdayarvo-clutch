import { render, screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { PayoffTimeline } from './PayoffTimeline'
import type { PayoffSummary } from './payoffSummary'
import { daysBetween } from './repaymentDates'

const disbursalDate = '2023-11-29'

const ahead: PayoffSummary = {
  status: 'ahead',
  bankPayoffDate: '2053-12-01',
  forecastPayoffDate: '2032-08-30',
  paidOff: false,
  monthsSaved: 256,
  yearsSaved: 21,
  interestSavedCents: 31234567,
}

const behind: PayoffSummary = {
  ...ahead,
  status: 'behind',
  forecastPayoffDate: null,
  monthsSaved: null,
  yearsSaved: null,
  interestSavedCents: null,
}

const row = (name: 'bank' | 'forecast') => document.querySelector(`[data-row="${name}"]`) as HTMLElement
const bar = (name: 'bank' | 'forecast') => row(name).querySelector('[data-part="bar"]') as HTMLElement | null
const dot = (name: 'bank' | 'forecast') => row(name).querySelector('[data-part="end-dot"]') as HTMLElement | null
const difference = () => document.querySelector('[data-part="difference"]') as HTMLElement
const dates = () => Array.from(document.querySelectorAll('[data-part="end-date"]')).map((date) => date.textContent)
const percent = (value: string | undefined) => Number((value ?? '').replace('%', ''))
/** The percentage inside a `calc()` position, which the browser may round. */
const calcPercent = (value: string) => Number(/([\d.]+)%/.exec(value)?.[1])
const scale = (date: string, end: string) => (100 * daysBetween(disbursalDate, date)) / daysBetween(disbursalDate, end)

describe('PayoffTimeline', () => {
  it('is a figure naming both rows with their payoff months (FR-009, FR-013)', () => {
    render(<PayoffTimeline disbursalDate={disbursalDate} summary={ahead} />)

    const figure = screen.getByRole('figure', { name: 'Payoff Timeline' })
    expect(within(figure).getAllByRole('term').map((term) => term.textContent)).toEqual(['Bank Schedule', 'Your Forecast'])
    // The forecast row has a second definition: how much earlier it ends.
    expect(within(figure).getAllByRole('definition').map((value) => value.textContent))
      .toEqual(['Dec 2053', 'Aug 2032', '21 years earlier'])
  })

  it('draws both bars on one scale from the Disbursal Date, ending in dots in their colours (FR-009)', () => {
    render(<PayoffTimeline disbursalDate={disbursalDate} summary={ahead} />)

    expect(percent(bar('bank')?.style.width)).toBe(100)
    expect(percent(bar('forecast')?.style.width)).toBeCloseTo(scale('2032-08-30', '2053-12-01'), 5)
    expect(percent(dot('forecast')?.style.left)).toBe(percent(bar('forecast')?.style.width))
    expect(dot('bank')).toHaveClass('bg-chart-schedule', 'rounded-full')
    expect(dot('forecast')).toHaveClass('bg-chart-actual', 'rounded-full')
    expect(bar('bank')).toHaveClass('bg-chart-track')
    expect(bar('forecast')).toHaveClass('bg-linear-to-r', 'from-chart-bar', 'to-chart-bar/80')
    // Each date follows its own end.
    for (const name of ['bank', 'forecast'] as const) {
      const date = row(name).querySelector('[data-part="end-date"]') as HTMLElement
      expect(calcPercent(date.style.left)).toBeCloseTo(percent(bar(name)?.style.width), 3)
    }
    for (const part of [bar('bank'), bar('forecast'), dot('bank'), dot('forecast')]) {
      expect(part?.closest('[aria-hidden="true"]')).not.toBeNull()
    }
  })

  it('puts the difference in green between the two ends, framed by thin lines (US3 scenario 3)', () => {
    render(<PayoffTimeline disbursalDate={disbursalDate} summary={ahead} />)

    expect(difference()).toHaveClass('text-chart-actual-text')
    expect(difference().querySelectorAll('[data-part="frame"]')).toHaveLength(2)
    expect(difference().querySelectorAll('[data-part="upright"]')).toHaveLength(2)
    // It starts past the forecast's end and date, on the forecast's row.
    const offset = difference().querySelector('[data-part="offset"]') as HTMLElement
    expect(calcPercent(offset.style.width)).toBeCloseTo(percent(bar('forecast')?.style.width), 3)
    expect(row('forecast').contains(difference())).toBe(true)
  })

  it('shows "0 years earlier" for a payoff in the Bank Payoff month', () => {
    const summary = { ...ahead, forecastPayoffDate: '2053-12-01', monthsSaved: 0, yearsSaved: 0 }
    render(<PayoffTimeline disbursalDate={disbursalDate} summary={summary} />)

    expect(difference()).toHaveTextContent('0 years earlier')
    expect(percent(bar('forecast')?.style.width)).toBe(100)
  })

  it('shows dashes and no forecast bar without a Forecast Payoff (FR-010)', () => {
    render(<PayoffTimeline disbursalDate={disbursalDate} summary={behind} />)

    expect(dates()).toEqual(['Dec 2053', '-'])
    expect(bar('bank')).not.toBeNull()
    expect(bar('forecast')).toBeNull()
    expect(dot('forecast')).toBeNull()
    expect(difference()).toHaveTextContent('-')
    expect(difference()).not.toHaveTextContent('earlier')
  })

  it('scales to a Forecast Payoff later than the Bank Payoff, still showing its date', () => {
    render(
      <PayoffTimeline disbursalDate={disbursalDate} summary={{ ...behind, forecastPayoffDate: '2060-01-05' }} />,
    )

    expect(dates()[1]).toBe('Jan 2060')
    expect(percent(bar('forecast')?.style.width)).toBe(100)
    expect(percent(bar('bank')?.style.width)).toBeCloseTo(scale('2053-12-01', '2060-01-05'), 5)
    expect(difference()).toHaveTextContent('-')
  })

  it('ends the forecast bar at a paid off date (FR-015)', () => {
    const summary = { ...ahead, paidOff: true, forecastPayoffDate: '2024-03-29' }
    render(<PayoffTimeline disbursalDate={disbursalDate} summary={summary} />)

    expect(dates()[1]).toBe('Mar 2024')
    expect(percent(bar('forecast')?.style.width)).toBeCloseTo(scale('2024-03-29', '2053-12-01'), 5)
  })

  it('shows dashes and no bars without a schedule (FR-011)', () => {
    render(<PayoffTimeline summary={null} />)

    expect(dates()).toEqual(['-', '-'])
    expect(document.querySelector('[data-part="bar"]')).toBeNull()
    expect(difference()).toHaveTextContent('-')
  })
})
