import { render, screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { MonthTotals } from './MonthTotals'
import { chartOf } from './testSupport'

/** The badge and "vs" line of a box, or null when the box has none. */
const change = (testId: string) => within(screen.getByTestId(testId)).queryByTestId('month-change')

describe('MonthTotals layout', () => {
  it('lays the boxes out as a wrapping, left-aligned row of content-width boxes', () => {
    render(<MonthTotals chart={chartOf(['5.00', '28.00'])} />)

    const box = screen.getByTestId('last-month-total')
    const row = box.parentElement!
    expect(row).toHaveClass('flex', 'flex-wrap', 'gap-3')
    expect(row.className).not.toMatch(/grid|justify-|grow/)
    for (const each of [box, screen.getByTestId('prior-month-total')]) {
      expect(each).toHaveClass('flex-wrap', 'min-w-0')
      expect(each.className).not.toMatch(/\b(w-full|grow|flex-1|basis-)/)
    }
    // The badge shares a wrapping row with the amount.
    expect(box.querySelector('dl')).toHaveClass('flex', 'flex-wrap')
  })
})

describe('MonthTotals change badges', () => {
  it('shows each month\'s increase against the month before', () => {
    const chart = chartOf(['5.00', '28.00'])
    chart.months[0]!.total = '105.00'
    chart.months[1]!.total = '133.00'
    render(<MonthTotals chart={chart} />)

    expect(change('last-month-total')).toHaveTextContent('Increase +$28.00vs Jan 2024')
    expect(change('prior-month-total')).toHaveTextContent('Increase +$5.00vs Dec 2023')
  })

  it.each([
    ['28.00', 'Increase +$28.00', 'bg-success-bg', 'lucide-arrow-up'],
    ['-30.00', 'Decrease −$30.00', 'bg-danger-bg', 'lucide-arrow-down'],
    ['0.00', 'No change $0.00', 'bg-warning-bg', 'lucide-minus'],
    ['0.01', 'Increase +$0.01', 'bg-success-bg', 'lucide-arrow-up'],
    ['-1234.56', 'Decrease −$1,234.56', 'bg-danger-bg', 'lucide-arrow-down'],
  ])('shows a change of %s with its colour, icon, sign and direction word', (delta, text, colour, icon) => {
    render(<MonthTotals chart={chartOf([delta])} />)

    const badge = change('last-month-total')!.firstElementChild!
    expect(badge).toHaveTextContent(text)
    expect(badge).toHaveClass(colour)
    const svg = badge.querySelector('svg')!
    expect(svg).toHaveClass(icon)
    expect(svg.closest('[aria-hidden="true"]')).not.toBeNull()
  })

  it('gives the Prior Month box no badge when the chart has one month', () => {
    render(<MonthTotals chart={chartOf(['200.00'])} />)

    expect(change('last-month-total')).toHaveTextContent('vs Dec 2023')
    expect(change('prior-month-total')).toBeNull()
    expect(screen.getByTestId('prior-month-total')).not.toHaveTextContent('vs')
  })

  it('names the badge for screen readers inside the box\'s description list', () => {
    render(<MonthTotals chart={chartOf(['28.00'])} />)

    const box = screen.getByTestId('last-month-total')
    expect(within(box).getByText('Change')).toHaveClass('sr-only')
    expect(within(box).getByText('Increase')).toHaveClass('sr-only')
    expect(change('last-month-total')!.tagName).toBe('DD')
    expect(change('last-month-total')!.closest('dl')).not.toBeNull()
  })
})
