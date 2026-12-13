const DECIMAL_PLACES = 2

/** A decimal string as a dollar amount, exact at any size, in the locale's number format. */
export function formatCurrencyAmount(amount: string, locale?: string): string {
  if (amount.startsWith('-')) {
    return `-${formatUnsignedAmount(amount.slice(1), locale)}`
  }

  return formatUnsignedAmount(amount, locale)
}

function formatUnsignedAmount(amount: string, locale?: string): string {
  const match = /^([0-9]+)(?:\.([0-9]+))?$/.exec(amount)
  const wholePart = match?.[1]
  if (!match || wholePart === undefined) {
    throw new RangeError('The amount is not a valid decimal string.')
  }

  const fractionPart = match[2] ?? ''
  if (fractionPart.length > DECIMAL_PLACES) {
    throw new RangeError('The amount has more than 2 decimal places.')
  }

  const decimalSeparator = new Intl.NumberFormat(locale, { minimumFractionDigits: 1 })
    .formatToParts(1.1)
    .find((part) => part.type === 'decimal')?.value
  if (!decimalSeparator) {
    throw new RangeError('The selected locale has no decimal separator.')
  }

  const whole = new Intl.NumberFormat(locale).format(BigInt(wholePart))
  const fraction = new Intl.NumberFormat(locale, {
    minimumIntegerDigits: DECIMAL_PLACES,
    useGrouping: false,
  }).format(BigInt(fractionPart.padEnd(DECIMAL_PLACES, '0')))
  return `$${whole}${decimalSeparator}${fraction}`
}
