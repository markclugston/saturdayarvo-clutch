import { describe, expect, it } from 'vitest'
import { MIN_BAR_PERCENT, barPercent, shareText } from './shareText'

describe('shareText', () => {
  it.each([
    ['2574842.80', '3774354.94', '68%'],
    ['654280.55', '3774354.94', '17%'],
    ['50.00', '100.00', '50%'],
    ['0.49', '100.00', '<1%'],
    ['0.50', '100.00', '1%'],
    ['0.99', '100.00', '1%'],
    ['1.49', '100.00', '1%'],
    ['1.50', '100.00', '2%'],
    ['100.00', '100.00', '100%'],
    ['0.00', '100.00', '0%'],
    ['0.00', '0.00', '0%'],
    ['5', '10', '50%'],
  ])('shows %s of %s as %s', (amount, total, expected) => {
    expect(shareText(amount, total)).toBe(expected)
  })

  it('shows 0% when the total is zero, whatever the amount', () => {
    expect(shareText('5.00', '0.00')).toBe('0%')
  })

  it('shows a whole-unit currency exactly', () => {
    expect(shareText('250', '1000')).toBe('25%')
  })
})

describe('barPercent', () => {
  it('is the exact share of the total', () => {
    expect(barPercent('50.00', '200.00')).toBe(25)
    expect(barPercent('1.00', '3.00')).toBeCloseTo(33.33, 2)
  })

  it('gives a share above zero a visible minimum width', () => {
    expect(barPercent('0.01', '100.00')).toBe(MIN_BAR_PERCENT)
  })

  it('shows no fill for zero or a zero total', () => {
    expect(barPercent('0.00', '100.00')).toBe(0)
    expect(barPercent('0.00', '0.00')).toBe(0)
    expect(barPercent('5.00', '0.00')).toBe(0)
  })
})
