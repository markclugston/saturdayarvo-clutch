// The browser copy of how the server reads an amount (CsvImportParser), and the detection of a
// file's number format. The server works the format out again.

const maximumCellLength = 4096

export type AmountSeparators = { decimalSeparator: string; groupSeparator: string }

export type AmountCurrency = {
  currency: { code: string; minorUnits: number }
  /** Every supported currency, as a code beside an amount must be the account's. */
  currencyCodes: string[]
}

export type ReadAmount = { isNegative: boolean; isZero: boolean }

/**
 * The value without the account's currency code, which may stand beside the amount, apart from it.
 * Null when it names another currency.
 */
export function withoutCurrencyCode(
  text: string,
  { currency, currencyCodes }: AmountCurrency,
): string | null {
  const tokens = text.split(/[ \t]/).filter((token) => token !== '')
  const codes = tokens.filter((token) => currencyCodes.includes(token))
  if (codes.length === 0) {
    return text
  }

  return codes.length === 1 && codes[0] === currency.code
    ? tokens.filter((token) => token !== currency.code).join(' ')
    : null
}

/** Null when the format cannot read the value, from which the currency code has been removed. */
export function readAmount(
  value: string,
  { decimalSeparator, groupSeparator }: AmountSeparators,
  minorUnits: number,
): ReadAmount | null {
  const isNegative = value.startsWith('-')
  const unsigned = isNegative || value.startsWith('+') ? value.slice(1) : value
  const pieces = unsigned.split(decimalSeparator)
  const [whole = '', fraction] = pieces
  if (pieces.length > 2
    || whole === ''
    || (fraction !== undefined
      && (fraction === '' || fraction.length > minorUnits || !/^[0-9]+$/.test(fraction)))) {
    return null
  }

  const groups = whole.split(groupSeparator)
  if (groups.some((group) => !/^[0-9]+$/.test(group))
    || (groups.length > 1
      && (groups[0]!.length > 3 || groups.slice(1).some((group) => group.length !== 3)))) {
    return null
  }

  // The server stores less than a quadrillion: at most fifteen digits before the decimals.
  const digits = groups.join('').replace(/^0+/, '')
  return digits.length > 15
    ? null
    : { isNegative, isZero: digits === '' && !/[1-9]/.test(fraction ?? '') }
}

export type AmountColumnField =
  | 'signedAmountColumn' | 'incomingAmountColumn' | 'outgoingAmountColumn' | 'amountColumn'
  | 'balanceColumn'

export type AmountValue = {
  value: string
  rowNumber: number
  /** The panel field whose column holds the value. */
  column: AmountColumnField
}

export type NumberDetection<Format> =
  | { kind: 'determined'; format: Format }
  | { kind: 'unreadable'; rowNumber: number; column: AmountColumnField }

/**
 * The first format that reads every value, given row by row with amounts before the balance.
 * Empty values, and values naming another currency, are refused or accepted by other rules.
 */
export function detectNumberFormat<Format extends AmountSeparators>(
  values: Iterable<AmountValue>,
  formats: readonly Format[],
  rules: AmountCurrency,
): NumberDetection<Format> {
  let candidates = formats
  for (const { value, rowNumber, column } of values) {
    if (value === '') {
      continue
    }

    const amount = value.length > maximumCellLength ? '' : withoutCurrencyCode(value, rules)
    if (amount === null) {
      continue
    }

    candidates = candidates.filter((format) =>
      readAmount(amount, format, rules.currency.minorUnits) !== null)
    if (candidates.length === 0) {
      return { kind: 'unreadable', rowNumber, column }
    }
  }

  return { kind: 'determined', format: candidates[0]! }
}
