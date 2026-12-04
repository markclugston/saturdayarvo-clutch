import { fireEvent, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { CashAtBankBalanceChart } from './CashAtBankBalanceChart'
import { chartOf } from './testSupport'

/** A chart with one month per total, oldest first, from Jan 2024. */
function totalsOf(totals: string[]) {
  const chart = chartOf(totals.map(() => '1.00'))
  chart.months.forEach((month, index) => { month.total = totals[index]! })
  return chart
}

const months = () => screen.getAllByRole('img', { name: /\d{4}:/ })
const marker = (month: HTMLElement) => month.querySelector('[data-part="point"]')!
const pointY = (month: HTMLElement) => Number(marker(month).getAttribute('cy'))
const zeroY = () => Number(document.querySelector('[data-part="zero"]')!.getAttribute('y1'))
const panel = () => screen.queryByRole('tooltip')
const scroller = () => document.querySelector<HTMLElement>('[data-part="scroller"]')!

describe('CashAtBankBalanceChart points', () => {
  it('plots each month at its total, not its change, newest on the left', async () => {
    render(<CashAtBankBalanceChart chart={totalsOf(['100.00', '150.00'])} />)

    expect(months().map((month) => month.getAttribute('aria-label')))
      .toEqual(['Feb 2024: $150.00', 'Jan 2024: $100.00'])
    const [newest, older] = months() as [HTMLElement, HTMLElement]
    // Heights above zero are in proportion to the totals.
    expect((zeroY() - pointY(newest)) / (zeroY() - pointY(older))).toBeCloseTo(1.5)
    expect(marker(newest)).toHaveClass('fill-primary')
    expect(screen.getByText('Feb 2024')).toBeInTheDocument()
    // No amount labels on points.
    expect(screen.queryByText('$150.00')).not.toBeInTheDocument()
    await userEvent.tab()
    expect(newest).toHaveFocus()
  })

  it('joins neighbouring points with a line that meets between the months', () => {
    render(<CashAtBankBalanceChart chart={totalsOf(['100.00', '150.00'])} />)

    const [newest, older] = months() as [HTMLElement, HTMLElement]
    const segment = (month: HTMLElement) => {
      const lines = month.querySelectorAll('[data-part="line"]')
      expect(lines).toHaveLength(1)
      expect(lines[0]).toHaveClass('stroke-primary')
      return lines[0]!
    }
    const middle = (pointY(newest) + pointY(older)) / 2
    expect(segment(newest).getAttribute('x2')).toBe('100%')
    expect(Number(segment(newest).getAttribute('y2'))).toBeCloseTo(middle)
    expect(segment(older).getAttribute('x1')).toBe('0')
    expect(Number(segment(older).getAttribute('y1'))).toBeCloseTo(middle)
  })

  it('carries a month with no new data at the previous value', () => {
    render(<CashAtBankBalanceChart chart={totalsOf(['100.00', '100.00'])} />)

    const [newest, older] = months() as [HTMLElement, HTMLElement]
    expect(pointY(newest)).toBe(pointY(older))
    expect(newest).toHaveAccessibleName('Feb 2024: $100.00')
  })

  it('plots zero on the zero line and a negative total below it with its sign', () => {
    render(<CashAtBankBalanceChart chart={totalsOf(['0.00', '-30.00'])} />)

    const [negative, zero] = months() as [HTMLElement, HTMLElement]
    expect(negative).toHaveAccessibleName('Feb 2024: −$30.00')
    expect(zero).toHaveAccessibleName('Jan 2024: $0.00')
    expect(pointY(zero)).toBe(zeroY())
    expect(pointY(negative)).toBeGreaterThan(zeroY())
  })

  it('keeps zero on the axis when every total is well above it', () => {
    render(<CashAtBankBalanceChart chart={totalsOf(['90000.00', '91000.00'])} />)

    expect(document.querySelector('[data-part="amount-axis"]')).toHaveTextContent('$0')
    expect(document.querySelectorAll('[data-part="guide"]').length).toBeGreaterThan(1)
  })

  it('draws a single hoverable point with no line for one month', async () => {
    render(<CashAtBankBalanceChart chart={totalsOf(['80.00'])} />)

    expect(months()).toHaveLength(1)
    expect(document.querySelector('[data-part="line"]')).not.toBeInTheDocument()
    await userEvent.hover(months()[0]!)
    expect(panel()).toHaveTextContent('Jan 2024$80.00')
  })
})

describe('CashAtBankBalanceChart hover panel', () => {
  it('shows only the month and value on hover', async () => {
    const user = userEvent.setup()
    render(<CashAtBankBalanceChart chart={totalsOf(['-30.00'])} />)

    await user.hover(months()[0]!)
    expect(panel()!.textContent).toBe('Jan 2024−$30.00')
    expect(months()[0]).toHaveAccessibleDescription(/\$30\.00/)

    await user.unhover(months()[0]!)
    expect(panel()).not.toBeInTheDocument()
  })

  it('shows on keyboard focus and is dismissed with Escape or by moving away', async () => {
    const user = userEvent.setup()
    render(<CashAtBankBalanceChart chart={totalsOf(['100.00', '150.00'])} />)

    await user.tab()
    expect(panel()).toHaveTextContent('Feb 2024$150.00')
    await user.keyboard('{Escape}')
    expect(panel()).not.toBeInTheDocument()
    await user.tab()
    expect(panel()).toHaveTextContent('Jan 2024$100.00')
    await user.tab()
    expect(panel()).not.toBeInTheDocument()
  })

  it('stays for the focused month when focusing it scrolls the plot', async () => {
    const user = userEvent.setup()
    render(<CashAtBankBalanceChart chart={totalsOf(['100.00', '150.00'])} />)

    await user.tab()
    fireEvent.scroll(scroller())

    expect(panel()).toHaveTextContent('Feb 2024')
  })

  it('holds under the pointer and switches on a neighbour outside it', () => {
    render(<CashAtBankBalanceChart chart={totalsOf(['100.00', '150.00'])} />)
    const [newest, older] = months() as [HTMLElement, HTMLElement]
    // `relatedTarget` says where the pointer went, which user-event leaves out: without it, React sees it leave the chart.
    const move = (from: Element, to: Element) => {
      fireEvent.pointerOut(from, { relatedTarget: to })
      fireEvent.pointerOver(to, { relatedTarget: from })
    }

    fireEvent.pointerOver(newest)
    move(newest, panel()!)
    expect(panel()).toHaveTextContent('Feb 2024$150.00')

    move(panel()!, older)
    expect(panel()).toHaveTextContent('Jan 2024$100.00')
  })

  it('shows each of 12 months as the pointer crosses them in turn', async () => {
    const user = userEvent.setup()
    render(<CashAtBankBalanceChart chart={totalsOf(Array.from({ length: 12 }, () => '1.00'))} />)

    for (const month of months()) {
      await user.hover(month)
      expect(screen.getAllByRole('tooltip')).toHaveLength(1)
      expect(month).toHaveAccessibleDescription(`${month.getAttribute('aria-label')!.split(':')[0]} $1.00`)
    }
  })

  it('closes when the plot scrolls under a hovered month', async () => {
    render(<CashAtBankBalanceChart chart={totalsOf(['100.00'])} />)

    await userEvent.hover(months()[0]!)
    fireEvent.scroll(scroller())

    expect(panel()).not.toBeInTheDocument()
  })
})

describe('CashAtBankBalanceChart scrolling', () => {
  const eachTwelfth = () => months().every((month) =>
    month.classList.contains('basis-[max(calc(100%/12),var(--month-width))]') && month.classList.contains('shrink-0'))

  it('gives each of 30 months a twelfth of the plot and opens at the newest', () => {
    render(<CashAtBankBalanceChart chart={totalsOf(Array.from({ length: 30 }, () => '1.00'))} />)

    expect(months()).toHaveLength(30)
    expect(months()[0]).toHaveAccessibleName('Jun 2026: $1.00')
    expect(months()[29]).toHaveAccessibleName('Jan 2024: $1.00')
    expect(scroller()).toHaveClass('overflow-x-auto')
    expect(scroller().scrollLeft).toBe(0)
    expect(eachTwelfth()).toBe(true)
  })

  it('keeps 12 months at a twelfth each, so none scroll', () => {
    render(<CashAtBankBalanceChart chart={totalsOf(Array.from({ length: 12 }, () => '1.00'))} />)

    expect(months()).toHaveLength(12)
    expect(eachTwelfth()).toBe(true)
  })

  it('keeps the amount axis outside the scrolling area', () => {
    render(<CashAtBankBalanceChart chart={totalsOf(['1000.00', '-200.00'])} />)

    const axis = document.querySelector('[data-part="amount-axis"]')!
    expect(scroller().contains(axis)).toBe(false)
    expect(axis).toHaveTextContent('$1K')
  })
})
