import { balancePoints, type ActualBalances } from './actualBalances'
import { formatDisplayDate } from './loanDraft'
import type { PaymentFrequency } from './repaymentDates'
import { periodRates, roundHalfAwayFromZero, type RateChange, type ScheduledPeriod } from './scheduleCalculation'

/** How the mortgage is tracking against the Bank Schedule (043 data-model.md). Derived, never stored. */
export type PayoffSummary = {
  /** `unavailable`: no account, balances not ready, or no Actual Balances. */
  status: 'ahead' | 'behind' | 'unavailable'
  /** yyyy-MM-dd of the last schedule row. */
  bankPayoffDate: string
  /** The first Actual Balance at or below $0, else the Forecast Balance's $0; null when neither exists. */
  forecastPayoffDate: string | null
  /** An Actual Balance is at or below $0, so no Forecast Balance is drawn (FR-015). */
  paidOff: boolean
  /** Calendar months from the Forecast Payoff to the Bank Payoff; null unless ahead. */
  monthsSaved: number | null
  yearsSaved: number | null
  /** Bank Schedule interest less the estimated Actual and Forecast interest; null unless ahead. */
  interestSavedCents: number | null
}

type PayoffSummaryInputs = {
  schedule: readonly ScheduledPeriod[]
  openingBalanceCents: number
  disbursalDate: string
  paymentFrequency: PaymentFrequency
  rateChanges: readonly RateChange[]
  actual: Pick<ActualBalances, 'status' | 'balances' | 'forecast'>
}

const cents = (amount: string) => roundHalfAwayFromZero(Number(amount) * 100)

const monthIndex = (date: string) => Number(date.slice(0, 4)) * 12 + Number(date.slice(5, 7))

/**
 * Estimated interest of the first `rowCount` schedule rows: each is charged on the latest Actual or Forecast
 * Balance before it, or the Opening Balance, by the Bank Schedule's rate method (043 research R1, R2).
 * Null when a row has no rate.
 */
function estimatedInterestCents(inputs: PayoffSummaryInputs, rowCount: number): number | null {
  const { schedule, actual } = inputs
  const rateFor = periodRates(inputs.rateChanges, inputs.paymentFrequency)
  let carried = inputs.openingBalanceCents
  let start = inputs.disbursalDate
  let total = 0
  for (let index = 0; index < rowCount; index += 1) {
    const end = schedule[index]?.date ?? start
    const rate = rateFor(start, end)
    if (!rate) {
      return null
    }
    total += roundHalfAwayFromZero(carried * rate.weighted)
    const balance = actual.balances[index] ?? actual.forecast[index]
    if (typeof balance === 'string') {
      carried = cents(balance)
    }
    start = end
  }
  return total
}

/** The Payoff Summary of a calculated Bank Schedule; null without one. */
export function payoffSummary(inputs: PayoffSummaryInputs): PayoffSummary | null {
  const { schedule, actual } = inputs
  const bankPayoffDate = schedule[schedule.length - 1]?.date
  if (bankPayoffDate === undefined) {
    return null
  }
  const none = {
    bankPayoffDate,
    forecastPayoffDate: null,
    paidOff: false,
    monthsSaved: null,
    yearsSaved: null,
    interestSavedCents: null,
  }
  const points = actual.status === 'ready' ? balancePoints(actual.balances, schedule) : []
  if (points.length === 0) {
    return { ...none, status: 'unavailable' }
  }
  const zero = points.find((point) => point.value <= 0)
  const payoff = zero ?? balancePoints(actual.forecast, schedule).find((point) => point.value === 0)
  if (!payoff || monthIndex(payoff.date) > monthIndex(bankPayoffDate)) {
    return { ...none, status: 'behind', forecastPayoffDate: payoff?.date ?? null, paidOff: zero !== undefined }
  }
  const monthsSaved = monthIndex(bankPayoffDate) - monthIndex(payoff.date)
  const estimated = estimatedInterestCents(inputs, schedule.findIndex((period) => period.date === payoff.date) + 1)
  const scheduled = schedule.reduce((total, period) => total + period.interestCents, 0)
  return {
    status: 'ahead',
    bankPayoffDate,
    forecastPayoffDate: payoff.date,
    paidOff: zero !== undefined,
    monthsSaved,
    yearsSaved: Math.round(monthsSaved / 12),
    interestSavedCents: estimated === null ? null : scheduled - estimated,
  }
}

/** The text of a value that cannot be shown (FR-010, FR-011). */
export const NOT_AVAILABLE = '-'

/** `2032-08-16` -> `Aug 2032`. */
export function monthYear(date: string | null | undefined): string {
  return date ? formatDisplayDate(date).split(' ').slice(1).join(' ') : NOT_AVAILABLE
}

function counted(count: number | null | undefined, unit: string): string {
  return count === null || count === undefined ? NOT_AVAILABLE : `${count} ${unit}${count === 1 ? '' : 's'}`
}

export const yearsText = (years: number | null | undefined) => counted(years, 'year')

export const monthsText = (months: number | null | undefined) => counted(months, 'month')

/** "N years earlier" than the Bank Schedule, or a dash. */
export function earlierText(summary: PayoffSummary | null): string {
  const years = summary?.yearsSaved
  return years === null || years === undefined ? NOT_AVAILABLE : `${yearsText(years)} earlier`
}

/** Whole dollars, as the Bank Schedule writes amounts: `$123,456`. */
export function wholeDollars(amountCents: number): string {
  const dollars = roundHalfAwayFromZero(amountCents / 100)
  return `${dollars < 0 ? '-' : ''}$${Math.abs(dollars).toLocaleString('en-US')}`
}

export function savedAmountText(amountCents: number | null | undefined): string {
  return amountCents === null || amountCents === undefined ? NOT_AVAILABLE : wholeDollars(amountCents)
}
