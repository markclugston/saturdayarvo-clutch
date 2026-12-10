/** The narrowest a bar's fill is drawn, in percent, when its share is above zero, so it stays visible. */
export const MIN_BAR_PERCENT = 2

/** An amount in its currency's minor units, as a whole number. Both amounts of a share carry the same decimals. */
function minorUnits(amount: string): bigint {
  return BigInt(amount.replace('.', ''))
}

/** A share as a whole percent, rounded half up; "<1%" when above zero but rounding to zero; "0%" when zero. */
export function shareText(amount: string, total: string): string {
  const part = minorUnits(amount)
  const whole = minorUnits(total)
  if (part <= 0n || whole <= 0n) {
    return '0%'
  }

  const percent = (part * 200n + whole) / (whole * 2n)
  return percent === 0n ? '<1%' : `${percent}%`
}

/** The bar's fill as a percent of its track: the exact share, with a minimum when above zero, none when zero. */
export function barPercent(amount: string, total: string): number {
  const part = minorUnits(amount)
  const whole = minorUnits(total)
  if (part <= 0n || whole <= 0n) {
    return 0
  }

  const exact = Number((part * 10_000n) / whole) / 100
  return Math.min(100, Math.max(exact, MIN_BAR_PERCENT))
}
