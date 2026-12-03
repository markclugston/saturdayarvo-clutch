import { fireEvent, render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { CashAtBankDeltaChart } from './CashAtBankDeltaChart'
import { chartOf } from './testSupport'

const bars = () => screen.getAllByRole('img', { name: /\d{4}:/ })
const part = (bar: HTMLElement, name: string) => bar.querySelector(`[data-part="${name}"]`)

describe('CashAtBankDeltaChart bars', () => {
  it('draws one focusable bar per month with its month and signed amount', async () => {
    render(<CashAtBankDeltaChart chart={chartOf(['50.00', '-30.00', '0.00'])} />)

    expect(bars().map((bar) => bar.getAttribute('aria-label')))
      .toEqual(['Mar 2024: $0.00', 'Feb 2024: −$30.00', 'Jan 2024: +$50.00'])
    expect(screen.getByText('+$50.00')).toBeInTheDocument()
    expect(screen.getByText('−$30.00')).toBeInTheDocument()
    expect(screen.getByText('Mar 2024')).toBeInTheDocument()
    await userEvent.tab()
    expect(bars()[0]).toHaveFocus()
  })

  it('puts increases above the zero line, decreases below it and gives zero no height', () => {
    render(<CashAtBankDeltaChart chart={chartOf(['50.00', '-30.00', '0.00'])} />)

    const [flat, down, up] = bars() as [HTMLElement, HTMLElement, HTMLElement]
    const zero = Number(document.querySelector('[data-part="zero"]')?.getAttribute('y1'))
    const edge = (bar: HTMLElement) => {
      const rect = part(bar, 'bar')
      const y = Number(rect?.getAttribute('y'))
      return { top: y, bottom: y + Number(rect?.getAttribute('height')) }
    }
    expect(edge(up).bottom).toBeCloseTo(zero)
    expect(edge(up).top).toBeLessThan(zero)
    expect(part(up, 'bar')).toHaveClass('fill-primary')
    expect(edge(down).top).toBeCloseTo(zero)
    expect(edge(down).bottom).toBeGreaterThan(zero)
    expect(part(down, 'bar')).toHaveClass('fill-accent-navy')
    expect(edge(flat).bottom - edge(flat).top).toBe(0)
    expect(document.querySelectorAll('[data-part="guide"]').length).toBeGreaterThan(1)
  })
})

describe('CashAtBankDeltaChart long amounts', () => {
  const label = (text: string) => screen.getByText(text)

  it('turns the amounts upright rather than widening the months', () => {
    render(<CashAtBankDeltaChart chart={chartOf(['100000.00', '-30.00'])} />)

    expect(label('+$100,000.00')).toHaveAttribute('transform', 'rotate(-90)')
    expect(label('−$30.00')).toHaveAttribute('transform', 'rotate(-90)')
    expect(bars()[0]!.style.getPropertyValue('--month-width')).toBe('64px')
  })

  it('keeps short amounts level', () => {
    render(<CashAtBankDeltaChart chart={chartOf(['50.00'])} />)

    expect(label('+$50.00')).not.toHaveAttribute('transform')
  })
})

describe('CashAtBankDeltaChart hover panel', () => {
  const panel = () => screen.queryByRole('tooltip')

  it('shows the month, delta and a line per account on hover, with "-" for a missing value', async () => {
    const user = userEvent.setup()
    render(<CashAtBankDeltaChart chart={chartOf(['50.00'])} />)

    await user.hover(bars()[0]!)

    const shown = within(panel()!)
    expect(shown.getByText('Jan 2024')).toBeInTheDocument()
    expect(shown.getByText('+$50.00')).toBeInTheDocument()
    expect(shown.getAllByRole('group').map((line) => line.textContent)).toEqual([
      'Everyday Available Balance - Balance $100.00',
      'Home Loan Available Balance $50.00 Balance -$500.00',
    ])
    expect(bars()[0]).toHaveAccessibleDescription(/Home Loan/)

    await user.unhover(bars()[0]!)
    expect(panel()).not.toBeInTheDocument()
  })

  it('shows on keyboard focus and is dismissed with Escape or by moving away', async () => {
    const user = userEvent.setup()
    render(<CashAtBankDeltaChart chart={chartOf(['50.00', '10.00'])} />)

    await user.tab()
    expect(panel()).toHaveTextContent('Feb 2024')
    await user.keyboard('{Escape}')
    expect(panel()).not.toBeInTheDocument()
    await user.tab()
    expect(panel()).toHaveTextContent('Jan 2024')
    await user.tab()
    expect(panel()).not.toBeInTheDocument()
  })

  it('stays for the focused bar when focusing it scrolls the plot', async () => {
    const user = userEvent.setup()
    render(<CashAtBankDeltaChart chart={chartOf(['50.00', '10.00'])} />)

    await user.tab()
    fireEvent.scroll(document.querySelector('[data-part="scroller"]')!)

    expect(panel()).toHaveTextContent('Feb 2024')
  })

  it('scrolls a long panel with the arrow keys while its bar has focus', async () => {
    const user = userEvent.setup()
    render(<CashAtBankDeltaChart chart={chartOf(['50.00'])} />)
    await user.tab()

    await user.keyboard('{ArrowDown}{ArrowDown}')
    expect(panel()!.scrollTop).toBe(80)
    await user.keyboard('{ArrowUp}')
    expect(panel()!.scrollTop).toBe(40)
  })

  it('lets a panel that scrolls take focus, and returns to its bar on Escape', async () => {
    const height = Object.getOwnPropertyDescriptor(Element.prototype, 'scrollHeight')!
    Object.defineProperty(Element.prototype, 'scrollHeight', { configurable: true, get: () => 500 })
    try {
      const user = userEvent.setup()
      render(<CashAtBankDeltaChart chart={chartOf(['50.00'])} />)
      await user.tab()

      await user.tab()
      expect(panel()).toHaveFocus()
      await user.keyboard('{Escape}')

      expect(bars()[0]).toHaveFocus()
    } finally {
      Object.defineProperty(Element.prototype, 'scrollHeight', height)
    }
  })

  it('is dismissed with Escape while only hovered', async () => {
    const user = userEvent.setup()
    render(<CashAtBankDeltaChart chart={chartOf(['50.00'])} />)

    await user.hover(bars()[0]!)
    fireEvent.keyDown(document, { key: 'Escape' })

    expect(panel()).not.toBeInTheDocument()
  })
})

describe('CashAtBankDeltaChart scrolling', () => {
  const scroller = () => document.querySelector<HTMLElement>('[data-part="scroller"]')!

  it('gives each month a twelfth of the plot, newest on the left, and opens there', () => {
    render(<CashAtBankDeltaChart chart={chartOf(Array.from({ length: 30 }, () => '1.00'))} />)

    expect(bars()).toHaveLength(30)
    expect(bars()[0]).toHaveAccessibleName('Jun 2026: +$1.00')
    expect(bars()[29]).toHaveAccessibleName('Jan 2024: +$1.00')
    expect(scroller()).toHaveClass('overflow-x-auto')
    expect(scroller().scrollLeft).toBe(0)
    // 100% / 12 of the scroll viewport per month, so 12 are in view and 18 scroll.
    expect(bars().every((bar) => bar.classList.contains('basis-[max(calc(100%/12),var(--month-width))]')
      && bar.classList.contains('shrink-0'))).toBe(true)
  })

  it('keeps the amount axis outside the scrolling area', () => {
    render(<CashAtBankDeltaChart chart={chartOf(['1000.00', '-200.00'])} />)

    const axis = document.querySelector('[data-part="amount-axis"]')!
    expect(scroller().contains(axis)).toBe(false)
    expect(axis).toHaveTextContent('$1K')
    expect(axis).toHaveTextContent('$0')
  })
})
