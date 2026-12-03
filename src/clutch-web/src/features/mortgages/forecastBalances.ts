import { repaymentDate, type PaymentFrequency } from './repaymentDates'
import { periodRates, roundHalfAwayFromZero, type RateChange } from './scheduleCalculation'

/** The payment totals in 12 months of each Payment Frequency. */
const WINDOW: Record<PaymentFrequency, number> = { Monthly: 12, Fortnightly: 26, Weekly: 52 }

/** What the first forecast row is calculated with. */
export type ForecastTerms = {
  /** The median recent payment total, a decimal string. */
  payment: string
  annualRatePercent: number
}

/** The terms of the forecast `forecastBalances` returns for the same arguments; null without one. */
export function forecastTerms(...args: Parameters<typeof forecastBalances>): ForecastTerms | null {
  const [balances, payments, frequency, , disbursalDate, rateChanges] = args
  const first = forecastBalances(...args).findIndex((balance) => balance !== null)
  if (first < 0) {
    return null
  }
  const start = repaymentDate(disbursalDate, first, frequency)
  const end = repaymentDate(disbursalDate, first + 1, frequency)
  const rate = start === null || end === null ? null : periodRates(rateChanges, frequency)(start, end)
  const recent = recentPayment(balances, payments, frequency, first - 1)
  return rate && recent
    ? { payment: toAmount(recent.payment, recent.scale), annualRatePercent: rate.startRate.annualRatePercent }
    : null
}

/**
 * The median payment total of the newest rows up to `last` that, like the row before them, have a balance, in minor
 * units of `scale` digits. `last` has a balance. Null without such a row.
 */
function recentPayment(
  balances: readonly (string | null | undefined)[],
  payments: readonly string[],
  frequency: PaymentFrequency,
  last: number,
): { payment: bigint, scale: number } | null {
  const totals: string[] = []
  for (let index = last; index > 0 && totals.length < WINDOW[frequency]; index -= 1) {
    const total = payments[index]
    if (total !== undefined && typeof balances[index] === 'string' && typeof balances[index - 1] === 'string') {
      totals.push(total)
    }
  }
  if (totals.length === 0) {
    return null
  }
  const scale = Math.max(...[balances[last] as string, ...totals].map(fractionDigits))
  return { payment: median(totals.map((total) => toUnits(total, scale))), scale }
}

/**
 * Projects the last Actual Balance forward: each row adds interest on the previous balance, by the Bank
 * Schedule's rate method, and subtracts the median recent payment total.
 * `balances` and `payments` index i is period i + 1; a null or missing balance is blank. The result is indexed
 * like them, a decimal string on forecast rows and otherwise null. It ends at the first zero or at `rowCount`,
 * and is empty when there is no forecast, including when the payment does not reduce the first forecast row.
 * Balances and payments are exact, in minor units; interest is rounded to them.
 */
export function forecastBalances(
  balances: readonly (string | null | undefined)[],
  payments: readonly string[],
  frequency: PaymentFrequency,
  rowCount: number,
  disbursalDate: string,
  rateChanges: readonly RateChange[],
): (string | null)[] {
  let last = Math.min(balances.length, rowCount) - 1
  while (last >= 0 && (balances[last] ?? null) === null) {
    last -= 1
  }
  const lastBalance = balances[last]
  if (typeof lastBalance !== 'string' || last === rowCount - 1) {
    return []
  }

  const recent = recentPayment(balances, payments, frequency, last)
  if (!recent || recent.payment <= 0n) {
    return []
  }
  const { payment, scale } = recent

  const rateFor = periodRates(rateChanges, frequency)
  const forecast: (string | null)[] = new Array<null>(last + 1).fill(null)
  let remaining = toUnits(lastBalance, scale)
  // Row index r is period r + 1, from its previous repayment date to its own.
  let start = repaymentDate(disbursalDate, last + 1, frequency)
  for (let row = last + 1; row < rowCount; row += 1) {
    const end = repaymentDate(disbursalDate, row + 1, frequency)
    const rate = start === null || end === null ? null : rateFor(start, end)
    if (!rate) {
      break
    }
    const interest = Number(remaining) * rate.weighted
    // A balance that has grown past the largest number ends the forecast.
    if (!Number.isFinite(interest)) {
      break
    }
    const charged = BigInt(roundHalfAwayFromZero(interest))
    if (row === last + 1 && payment <= charged) {
      break
    }
    remaining += charged - payment
    if (remaining <= 0n) {
      forecast.push(toAmount(0n, scale))
      break
    }
    forecast.push(toAmount(remaining, scale))
    start = end
  }
  return forecast.length > last + 1 ? forecast : []
}

function fractionDigits(amount: string): number {
  return amount.split('.')[1]?.length ?? 0
}

function toUnits(amount: string, scale: number): bigint {
  const [whole, fraction = ''] = amount.split('.')
  return BigInt(`${whole}${fraction.padEnd(scale, '0')}`)
}

/** The decimal string of a non-negative number of minor units. */
function toAmount(units: bigint, scale: number): string {
  const digits = units.toString().padStart(scale + 1, '0')
  return scale === 0 ? digits : `${digits.slice(0, -scale)}.${digits.slice(-scale)}`
}

/** The middle value, or the mean of the two middle values rounded half up. The values are never negative. */
function median(values: bigint[]): bigint {
  const sorted = [...values].sort((a, b) => (a < b ? -1 : a > b ? 1 : 0))
  const upper = sorted[Math.floor(sorted.length / 2)] as bigint
  const lower = sorted[Math.floor((sorted.length - 1) / 2)] as bigint
  return (lower + upper + 1n) / 2n
}
