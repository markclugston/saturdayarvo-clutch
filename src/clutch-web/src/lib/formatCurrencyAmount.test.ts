import { describe, expect, it } from 'vitest'
import { formatCurrencyAmount } from './formatCurrencyAmount'

describe('formatCurrencyAmount', () => {
  it('shows a dollar sign and two decimal places', () => {
    expect(formatCurrencyAmount('35', 'en-AU')).toBe('$35.00')
    expect(formatCurrencyAmount('1234.5', 'en-US')).toBe('$1,234.50')
    expect(formatCurrencyAmount('1500', 'en-US')).toBe('$1,500.00')
    expect(formatCurrencyAmount('0', 'en-US')).toBe('$0.00')
    expect(formatCurrencyAmount('0.05', 'en-US')).toBe('$0.05')
  })

  it('uses the number format of the locale', () => {
    expect(formatCurrencyAmount('1234567.5', 'de-DE')).toBe('$1.234.567,50')
  })

  it('formats negative balances with a leading minus', () => {
    expect(formatCurrencyAmount('-20.25', 'en-US')).toBe('-$20.25')
  })

  it('preserves integer precision beyond the JavaScript safe integer range', () => {
    expect(formatCurrencyAmount('9007199254740993.25', 'en-US')).toBe('$9,007,199,254,740,993.25')
  })

  it('refuses more than two decimal places and anything that is not a number', () => {
    expect(() => formatCurrencyAmount('1.005', 'en-US')).toThrow(RangeError)
    expect(() => formatCurrencyAmount('1,00', 'en-US')).toThrow(RangeError)
    expect(() => formatCurrencyAmount('', 'en-US')).toThrow(RangeError)
  })
})
