import { render, screen } from '@testing-library/react'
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

describe('CashAtBankDeltaChart without a hover panel', () => {
  it('shows nothing on hover or keyboard focus', async () => {
    const user = userEvent.setup()
    render(<CashAtBankDeltaChart chart={chartOf(['50.00'])} />)

    await user.hover(bars()[0]!)
    await user.tab()

    expect(bars()[0]).toHaveFocus()
    expect(screen.queryByRole('tooltip')).not.toBeInTheDocument()
    expect(bars()[0]).not.toHaveAttribute('aria-describedby')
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
