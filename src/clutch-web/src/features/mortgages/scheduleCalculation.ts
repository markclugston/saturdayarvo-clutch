import { daysBetween, repaymentDate, type PaymentFrequency } from './repaymentDates'

export type ScheduleInputs = {
  openingBalanceCents: number
  /** yyyy-MM-dd */
  disbursalDate: string
  duration: number
  paymentFrequency: PaymentFrequency
  rateChanges: { annualRatePercent: number; effectiveDate: string }[]
}

export type ScheduledPeriod = {
  period: number
  /** yyyy-MM-dd */
  date: string
  openingCents: number
  interestCents: number
  repaymentCents: number
  closingCents: number
}

const PERIODS_PER_YEAR: Record<PaymentFrequency, number> = { Weekly: 52, Fortnightly: 26, Monthly: 12 }
const AFTER_ALL_DATES = '9999-99-99'

/** Half away from zero (FR-007), in cents or another minor unit. */
export function roundHalfAwayFromZero(value: number): number {
  return Math.sign(value) * Math.round(Math.abs(value))
}

/** Level principal and interest repayment of `balance` over `periods` at the periodic rate `rate`. */
function levelRepayment(balance: number, rate: number, periods: number): number {
  return rate === 0
    ? roundHalfAwayFromZero(balance / periods)
    : roundHalfAwayFromZero((balance * rate) / (1 - (1 + rate) ** -periods))
}

export type RateChange = ScheduleInputs['rateChanges'][number]

export type PeriodRate = {
  /** Day-weighted periodic rate over the period. */
  weighted: number
  /** The change effective at the period's start, and its periodic rate. */
  startRate: RateChange
  startPeriodicRate: number
  /** False when a later change takes effect inside the period. */
  wholePeriod: boolean
}

/**
 * The interest rate method of the Bank Schedule and the forecast: for the period [start, end), the latest change
 * effective on or before `start`, as its annual rate over the periods in a year, blended by days with each later
 * change effective before `end`. Null when no change is effective on or before `start`.
 */
export function periodRates(
  rateChanges: readonly RateChange[],
  frequency: PaymentFrequency,
): (start: string, end: string) => PeriodRate | null {
  const perYear = PERIODS_PER_YEAR[frequency]
  const changes = [...rateChanges].sort((left, right) => left.effectiveDate.localeCompare(right.effectiveDate))
  const periodicRate = (change: RateChange) => change.annualRatePercent / 100 / perYear

  return (start, end) => {
    let next = 0
    while ((changes[next]?.effectiveDate ?? AFTER_ALL_DATES) <= start) {
      next += 1
    }
    const startRate = changes[next - 1]
    if (!startRate) {
      return null
    }

    const startPeriodicRate = periodicRate(startRate)
    let weighted = startPeriodicRate
    let segment = startRate
    let segmentStart = start
    let sum = 0
    for (let change = changes[next]; change && change.effectiveDate < end; change = changes[next]) {
      sum += periodicRate(segment) * daysBetween(segmentStart, change.effectiveDate)
      segmentStart = change.effectiveDate
      segment = change
      next += 1
    }
    const wholePeriod = segment === startRate
    if (!wholePeriod) {
      sum += periodicRate(segment) * daysBetween(segmentStart, end)
      weighted = sum / daysBetween(start, end)
    }
    return { weighted, startRate, startPeriodicRate, wholePeriod }
  }
}

/**
 * Principal and interest schedule in integer cents: a level repayment recalculated at the first period that
 * accrues wholly at a newly effective rate, interest blended by days in a period that contains a rate change,
 * and a last repayment that closes the balance at 0 (research R1-R3). Null when it cannot be calculated;
 * never throws.
 */
export function calculateSchedule(inputs: ScheduleInputs): ScheduledPeriod[] | null {
  const { openingBalanceCents, disbursalDate, duration, paymentFrequency, rateChanges } = inputs
  if (!Number.isFinite(openingBalanceCents) || openingBalanceCents <= 0
    || !Number.isInteger(duration) || duration < 1 || rateChanges.length === 0) {
    return null
  }
  const rateFor = periodRates(rateChanges, paymentFrequency)

  const dates: string[] = [disbursalDate]
  for (let period = 1; period <= duration; period += 1) {
    const date = repaymentDate(disbursalDate, period, paymentFrequency)
    if (date === null) {
      return null
    }
    dates.push(date)
  }

  const result: ScheduledPeriod[] = []
  let opening = openingBalanceCents
  let repayment = 0
  // Start date of the period in which the repayment was last calculated.
  let calculatedFrom = disbursalDate

  for (let period = 1; period <= duration; period += 1) {
    const start = dates[period - 1] ?? ''
    const end = dates[period] ?? ''
    const rate = rateFor(start, end)
    if (!rate) {
      return null
    }
    const { weighted, startRate, startPeriodicRate, wholePeriod } = rate

    const interest = roundHalfAwayFromZero(opening * weighted)
    if (period === 1 || (wholePeriod && calculatedFrom < startRate.effectiveDate)) {
      repayment = levelRepayment(opening, startPeriodicRate, duration - period + 1)
      calculatedFrom = start
    }
    const owed = opening + interest
    const paid = period === duration ? owed : Math.min(repayment, owed)
    const closing = owed - paid
    if (![interest, paid, closing].every(Number.isFinite)) {
      return null
    }
    result.push({ period, date: end, openingCents: opening, interestCents: interest, repaymentCents: paid, closingCents: closing })
    opening = closing
  }
  return result
}
