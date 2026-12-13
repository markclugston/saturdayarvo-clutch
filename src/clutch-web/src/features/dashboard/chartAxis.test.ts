import { describe, expect, it } from 'vitest'
import { amountAxis, MONTH_WIDTH_CLASS, PLOT_HEIGHT, signedAmount, tickFormat } from './chartAxis'

describe('amountAxis', () => {
  it('includes zero when every value is above it', () => {
    const { ticks, y } = amountAxis([900, 1000], 24)

    expect(ticks[0]).toBe(0)
    expect(ticks.at(-1)).toBeGreaterThanOrEqual(1000)
    expect(y(0)).toBe(24 + PLOT_HEIGHT)
  })

  it('extends below zero for negative values', () => {
    const { ticks, y } = amountAxis([-300, 100], 24)

    expect(ticks[0]).toBeLessThanOrEqual(-300)
    expect(ticks).toContain(0)
    expect(y(-300)).toBeGreaterThan(y(0))
  })

  it('still has a range when every value is zero', () => {
    const { ticks, y } = amountAxis([0], 24)

    expect(ticks.length).toBeGreaterThan(1)
    expect(Number.isFinite(y(0))).toBe(true)
  })
})

describe('chart text and month width', () => {
  it('writes short currency ticks', () => {
    expect(tickFormat().format(1000)).toBe('$1K')
    expect(tickFormat().format(-1000)).toBe('-$1K')
  })

  it('signs increases and decreases but not zero', () => {
    expect(['50.00', '-30.00', '0.00'].map((amount) => signedAmount(amount)))
      .toEqual(['+$50.00', '−$30.00', '$0.00'])
  })

  it('gives a month a twelfth of the plot, never narrower than its label', () => {
    expect(MONTH_WIDTH_CLASS).toBe('shrink-0 basis-[max(calc(100%/12),var(--month-width))]')
  })
})
