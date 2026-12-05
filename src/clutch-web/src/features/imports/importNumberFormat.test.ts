import { describe, expect, it } from 'vitest'
import { detectNumberFormat, type AmountValue } from './importNumberFormat'

const dot = { id: 'dot', decimalSeparator: '.', groupSeparator: ',' }
const comma = { id: 'comma', decimalSeparator: ',', groupSeparator: '.' }
const rules = { currency: { code: 'AUD', minorUnits: 2 }, currencyCodes: ['AUD', 'USD'] }

const values = (...texts: string[]): AmountValue[] =>
  texts.map((value, index) => ({ value, rowNumber: index + 2, column: 'signedAmountColumn' }))
const detect = (...texts: string[]) => detectNumberFormat(values(...texts), [dot, comma], rules)

describe('detectNumberFormat', () => {
  it.each([
    [['1,234.56', '-12.00'], dot],
    [['1.234,56', '-12,00'], comma],
    [['150', '-42'], dot],
    [['', 'AUD 12,50'], comma],
    [['USD 1,50', '1.50'], dot],
    [[], dot],
  ])('determines the format of %j', (texts, format) => {
    expect(detect(...texts)).toEqual({ kind: 'determined', format })
  })

  it('considers the values of every column together', () => {
    expect(detectNumberFormat([
      { value: '150', rowNumber: 2, column: 'incomingAmountColumn' },
      { value: '9,50', rowNumber: 2, column: 'balanceColumn' },
    ], [dot, comma], rules)).toEqual({ kind: 'determined', format: comma })
  })

  it.each([
    [['1,23,4'], 2],
    // Each row fits one format only.
    [['1.50', '1,50'], 3],
  ])('names the first row and column that fit no format in %j', (texts, rowNumber) => {
    expect(detect(...texts))
      .toEqual({ kind: 'unreadable', rowNumber, column: 'signedAmountColumn' })
  })
})
