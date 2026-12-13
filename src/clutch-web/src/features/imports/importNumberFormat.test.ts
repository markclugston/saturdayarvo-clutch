import { describe, expect, it } from 'vitest'
import { amountFormats, detectNumberFormat, type AmountValue } from './importNumberFormat'

const [dot, comma] = amountFormats

const values = (...texts: string[]): AmountValue[] =>
  texts.map((value, index) => ({ value, rowNumber: index + 2, column: 'signedAmountColumn' }))
const detect = (...texts: string[]) => detectNumberFormat(values(...texts))

describe('detectNumberFormat', () => {
  it.each([
    [['1,234.56', '-12.00'], dot],
    [['1.234,56', '-12,00'], comma],
    [['150', '-42'], dot],
    [['', '12,50'], comma],
    [[], dot],
  ])('determines the format of %j', (texts, format) => {
    expect(detect(...texts)).toEqual({ kind: 'determined', format })
  })

  it('considers the values of every column together', () => {
    expect(detectNumberFormat([
      { value: '150', rowNumber: 2, column: 'incomingAmountColumn' },
      { value: '9,50', rowNumber: 2, column: 'balanceColumn' },
    ])).toEqual({ kind: 'determined', format: comma })
  })

  it.each([
    [['1,23,4'], 2],
    // Each row fits one format only.
    [['1.50', '1,50'], 3],
    // A currency code or symbol is not part of a number.
    [['AUD 12.50'], 2],
    [['1.00', '$2.00'], 3],
    // At most two decimals.
    [['1.5050'], 2],
  ])('names the first row and column that fit no format in %j', (texts, rowNumber) => {
    expect(detect(...texts))
      .toEqual({ kind: 'unreadable', rowNumber, column: 'signedAmountColumn' })
  })
})
