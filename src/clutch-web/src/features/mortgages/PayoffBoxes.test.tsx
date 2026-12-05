import { render } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { PayoffBoxes } from './PayoffBoxes'
import type { PayoffSummary } from './payoffSummary'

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

const withForecast = {
  terms: { payment: '2500.00', annualRatePercent: 6.1 },
  currencyCode: 'AUD',
}

/** Each box as [label, value, secondary line]. */
function boxes(container: HTMLElement) {
  return Array.from(container.querySelectorAll('dl')).map((list) => [
    list.querySelector('dt')?.textContent,
    ...Array.from(list.querySelectorAll('dd')).map((cell) => cell.textContent),
  ])
}

describe('PayoffBoxes', () => {
  it('shows the payoff month, the interest saved and the forecast terms when ahead (FR-002)', () => {
    const { container } = render(<PayoffBoxes {...withForecast} summary={ahead} />)

    expect(boxes(container)).toEqual([
      ['Forecast Payoff', 'Aug 2032', '21 years earlier'],
      ['Estimated Interest Saved', '$312,346', 'vs. Bank Schedule'],
      ['Forecast Assumptions', '6.10% p.a.', '$2,500.00 Repayment'],
    ])
  })

  it('shows zero savings for a payoff in the Bank Payoff month', () => {
    const summary = { ...ahead, forecastPayoffDate: '2053-12-01', monthsSaved: 0, yearsSaved: 0, interestSavedCents: 0 }
    const { container } = render(<PayoffBoxes {...withForecast} summary={summary} />)

    expect(boxes(container)).toEqual([
      ['Forecast Payoff', 'Dec 2053', '0 years earlier'],
      ['Estimated Interest Saved', '$0', 'vs. Bank Schedule'],
      ['Forecast Assumptions', '6.10% p.a.', '$2,500.00 Repayment'],
    ])
  })

  it('shows a dash for every savings figure when behind (FR-010)', () => {
    const { container } = render(<PayoffBoxes summary={behind} terms={null} />)

    expect(boxes(container)).toEqual([
      ['Forecast Payoff', '-', '-'],
      ['Estimated Interest Saved', '-', 'vs. Bank Schedule'],
      ['Forecast Assumptions', '-', '-'],
    ])
  })

  it('still shows a payoff date that is known when savings are not (FR-010)', () => {
    const { container } = render(<PayoffBoxes {...withForecast} summary={{ ...behind, forecastPayoffDate: '2060-01-04' }} />)

    expect(boxes(container)[0]).toEqual(['Forecast Payoff', 'Jan 2060', '-'])
  })

  it('shows the date of a paid off mortgage', () => {
    const { container } = render(<PayoffBoxes {...withForecast} summary={{ ...ahead, paidOff: true, forecastPayoffDate: '2026-03-02' }} />)

    expect(boxes(container)[0]).toEqual(['Forecast Payoff', 'Mar 2026', '21 years earlier'])
  })

  it('shows dashes without a summary (FR-011)', () => {
    const { container } = render(<PayoffBoxes summary={null} terms={null} />)

    expect(boxes(container)).toEqual([
      ['Forecast Payoff', '-', '-'],
      ['Estimated Interest Saved', '-', 'vs. Bank Schedule'],
      ['Forecast Assumptions', '-', '-'],
    ])
  })

  // Left aligned as in the 043 reference image; displayed values may be (WEB-001).
  it('left aligns each value and secondary line with tabular figures, as the reference image', () => {
    const { container } = render(<PayoffBoxes {...withForecast} summary={ahead} />)

    const cells = Array.from(container.querySelectorAll('dd'))
    expect(cells).toHaveLength(6)
    for (const cell of cells) {
      expect(cell).toHaveClass('tabular-nums')
      expect(cell).not.toHaveClass('text-right')
    }
  })

  it('hides the icon badges from assistive technology and tints each in its figure colour (FR-002, FR-013)', () => {
    const { container } = render(<PayoffBoxes {...withForecast} summary={ahead} />)

    const badges = Array.from(container.querySelectorAll('[data-slot="payoff-badge"]'))
    expect(badges).toHaveLength(3)
    for (const badge of badges) {
      expect(badge).toHaveAttribute('aria-hidden', 'true')
      expect(badge.querySelector('svg')).not.toBeNull()
    }
    expect(badges[0]).toHaveClass('bg-chart-actual-tint', 'text-chart-actual', 'rounded-full')
    expect(badges[1]).toHaveClass('bg-chart-forecast-tint', 'text-chart-forecast')
    expect(badges[2]).toHaveClass('bg-chart-forecast-tint', 'text-chart-forecast')
  })

  it('shows the forecast rate and payment at one size', () => {
    const { container } = render(<PayoffBoxes {...withForecast} summary={ahead} />)

    const cells = Array.from(container.querySelectorAll('dd'))
    expect(cells[4]).toHaveClass('text-lg', 'font-semibold')
    expect(cells[5]).toHaveClass('text-lg', 'font-semibold')
  })

  it('colours the "earlier" line green and groups equal-width boxes from the left (FR-001..003)', () => {
    const { container } = render(<PayoffBoxes {...withForecast} summary={ahead} />)

    expect(container.querySelectorAll('dd')[1]).toHaveClass('text-chart-actual-text')
    expect(container.firstElementChild).toHaveClass('grid', 'gap-3', 'lg:w-fit', 'lg:grid-cols-3')
    expect(container.firstElementChild).not.toHaveClass('md:justify-between')
    const rendered = Array.from(container.querySelectorAll('[data-slot="payoff-box"]'))
    expect(rendered).toHaveLength(3)
    for (const box of rendered) {
      expect(box).toHaveClass('rounded-card', 'bg-chart-panel')
      expect(box).not.toHaveClass('md:flex-nowrap')
    }
  })
})
