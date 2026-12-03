import { describe, expect, it } from 'vitest'
import { balancePoints } from './actualBalances'
import { forecastBalances, forecastTerms } from './forecastBalances'
import type { PaymentFrequency } from './repaymentDates'
import { calculateSchedule, type RateChange } from './scheduleCalculation'

const rate = (annualRatePercent: number, effectiveDate = '2000-01-01'): RateChange =>
  ({ annualRatePercent, effectiveDate })

const NO_INTEREST = [rate(0)]

type Scenario = {
  balances: (string | null)[]
  payments: string[]
  frequency?: PaymentFrequency
  rowCount: number
  disbursalDate?: string
  rateChanges?: RateChange[]
}

/** Monthly from 1 Jan 2026 without interest unless stated: periods end 2 Feb, 2 Mar, 1 Apr and 1 May. */
function forecast({
  balances,
  payments,
  frequency = 'Monthly',
  rowCount,
  disbursalDate = '2026-01-01',
  rateChanges = NO_INTEREST,
}: Scenario) {
  return forecastBalances(balances, payments, frequency, rowCount, disbursalDate, rateChanges)
}

/** The first forecast value, or undefined without a forecast. */
function firstForecast(result: (string | null)[]) {
  return result.find((value) => value !== null)
}

/** Two Actual Balances ending at `last`, with one payment total in the window. */
function onePayment(last: string, payment: string, rowCount = 8, rateChanges?: RateChange[]) {
  return forecast({ balances: [last, last], payments: ['0.00', payment], rowCount, rateChanges })
}

/** `count` copies of a 2-decimal balance, for tests in which only the payments and the last balance matter. */
const flat = (count: number, amount = '1000.00') => Array<string>(count).fill(amount)

const money = (amounts: number[]) => amounts.map((amount) => amount.toFixed(2))

describe('forecastBalances: the forecast payment', () => {
  it.each([
    ['Monthly', 12],
    ['Fortnightly', 26],
    ['Weekly', 52],
  ] as const)('is the median of the newest %s window of %i payment totals', (frequency, window) => {
    // Inside the window: half 10 and half 20, median 15. One more (older) 10 would make the median 10.
    const payments = money([999, 10, ...Array<number>(window / 2).fill(10), ...Array<number>(window / 2).fill(20)])
    const balances = flat(payments.length)

    const result = forecast({ balances, payments, frequency, rowCount: balances.length + 2 })

    expect(result).toHaveLength(balances.length + 2)
    expect(result.slice(0, balances.length)).toEqual(Array(balances.length).fill(null))
    expect(result.slice(balances.length)).toEqual(['985.00', '970.00'])
  })

  it('takes the 12 totals of 13 monthly balances', () => {
    const payments = money([999, 10, 90, 20, 80, 30, 70, 40, 60, 50, 50, 45, 55])

    const result = forecast({ balances: flat(13), payments, rowCount: 15 })

    expect(result.slice(13)).toEqual(['950.00', '900.00'])
  })

  it('uses every total when fewer than the window holds, even only one', () => {
    expect(forecast({ balances: flat(2), payments: money([5, 100]), frequency: 'Weekly', rowCount: 4 }))
      .toEqual([null, null, '900.00', '800.00'])
  })

  it('takes the middle total of an odd count', () => {
    expect(firstForecast(forecast({ balances: flat(4), payments: money([0, 10, 40, 20]), rowCount: 5 })))
      .toBe('980.00')
  })

  it.each([
    // The mean 0.015 rounds to 0.02.
    [['0.00', '0.01', '0.02'], '0.98'],
    // The mean 0.005 rounds to 0.01.
    [['0.00', '0.00', '0.01'], '0.99'],
  ])('rounds the mean of the two middle totals of %j half up to the minor unit', (payments, expected) => {
    expect(forecast({ balances: flat(3, '1.00'), payments, rowCount: 4 })).toEqual([null, null, null, expected])
  })

  it('counts zero totals in the median', () => {
    // Median of 0, 0, 10, 20, 30 is 10; without the zeros it would be 20.
    const payments = money([0, 0, 0, 10, 20, 30])

    expect(firstForecast(forecast({ balances: flat(6), payments, rowCount: 7 }))).toBe('990.00')
  })

  it('has no forecast when more than half the totals are zero, such as weekly rows with monthly repayments', () => {
    const payments = money([0, 0, 0, 0, 100, 0, 0, 0, 100])

    expect(forecast({ balances: flat(9), payments, frequency: 'Weekly', rowCount: 52 })).toEqual([])
  })

  it('takes totals only from rows whose balance and previous balance are both non-blank', () => {
    // Only the last row follows a balance: the 500s of period 1 and of the row after the blank are ignored.
    const result = forecast({
      balances: ['1000.00', null, '900.00', '890.00'],
      payments: money([500, 0, 500, 10]),
      rowCount: 5,
    })

    expect(result).toEqual([null, null, null, null, '880.00'])
  })

  it('does not depend on how far the balance fell', () => {
    // A balance that rose (a redraw) still forecasts by the payments.
    expect(forecast({ balances: ['500.00', '900.00'], payments: money([0, 100]), rowCount: 3 }))
      .toEqual([null, null, '800.00'])
  })
})

describe('forecastBalances: interest', () => {
  // 12% a year is 1% a month.
  const twelve = [rate(12)]

  it('adds interest on the previous balance and subtracts the payment, with less interest each row', () => {
    const result = onePayment('1000.00', '100.00', 7, twelve)

    // Interest: 10.00, 9.10, 8.19, 7.27, 6.35.
    expect(result).toEqual([null, null, '910.00', '819.10', '727.29', '634.56', '540.91'])
  })

  it.each([
    ['Weekly', 52],
    ['Fortnightly', 26],
    ['Monthly', 12],
  ] as const)('charges a %s row the annual rate over %i', (frequency, perYear) => {
    const result = forecast({
      balances: flat(2),
      payments: money([0, 100]),
      frequency,
      rowCount: 3,
      rateChanges: [rate(perYear)],
    })

    expect(result[2]).toBe('910.00')
  })

  it('blends a change inside a row by days, then applies the new rate', () => {
    // Row 3 is [2 Mar, 1 Apr): 10 days at 12% and 20 days at 24% give 16.67 on 1,000.00.
    // Row 4 is at 24%: 18.33 on 916.67.
    const result = forecast({
      balances: flat(2),
      payments: money([0, 100]),
      rowCount: 4,
      rateChanges: [rate(24, '2026-03-12'), rate(12)],
    })

    expect(result).toEqual([null, null, '916.67', '835.00'])
  })

  it('applies a change effective on a row date from that row', () => {
    // 1 Apr starts row 4: row 3 at 12% (10.00), row 4 at 24% on 910.00 (18.20).
    const result = forecast({
      balances: flat(2),
      payments: money([0, 100]),
      rowCount: 4,
      rateChanges: [rate(12), rate(24, '2026-04-01')],
    })

    expect(result).toEqual([null, null, '910.00', '828.20'])
  })

  it('uses a rate that takes effect on the first forecast row date', () => {
    expect(onePayment('1000.00', '100.00', 3, [rate(12, '2026-03-02')])).toEqual([null, null, '910.00'])
  })

  it('falls by the payment at a rate of zero', () => {
    expect(onePayment('1000.00', '100.00', 4)).toEqual([null, null, '900.00', '800.00'])
  })

  it('rounds half a minor unit of interest away from zero', () => {
    // 1% of 50.50 is 0.505.
    expect(onePayment('50.50', '10.00', 3, twelve)).toEqual([null, null, '41.01'])
  })

  it('keeps 0-decimal amounts whole', () => {
    // Interest: 1,000, 960, 919.6 rounded to 920.
    const result = forecast({
      balances: ['100000', '100000'],
      payments: ['0', '5000'],
      rowCount: 5,
      rateChanges: twelve,
    })

    expect(result).toEqual([null, null, '96000', '91960', '87880'])
  })

  it('keeps 3-decimal amounts exact', () => {
    // Interest: 0.100, 0.091, 0.08191 rounded to 0.082.
    const result = forecast({
      balances: ['10.000', '10.000'],
      payments: ['0.000', '1.000'],
      rowCount: 5,
      rateChanges: twelve,
    })

    expect(result).toEqual([null, null, '9.100', '8.191', '7.273'])
  })

  it('is exact to the cent for large amounts', () => {
    expect(onePayment('99999999999999.99', '0.01', 3)).toEqual([null, null, '99999999999999.98'])
  })

  it('goes on as calculated when a later rate stops the balance falling', () => {
    // 240% a year is 20% a month from row 4: 910 + 182 - 100 = 992, then 992 + 198.40 - 100.
    const result = onePayment('1000.00', '100.00', 5, [rate(12), rate(240, '2026-04-01')])

    expect(result).toEqual([null, null, '910.00', '992.00', '1090.40'])
  })

  it('ends instead of failing when a growing balance passes the largest number', () => {
    const result = forecast({
      balances: flat(2, '100.00'),
      payments: money([0, 1]),
      frequency: 'Weekly',
      rowCount: 40_000,
      rateChanges: [rate(0), rate(100, '2026-01-22')],
    })

    expect(result.length).toBeGreaterThan(1000)
    expect(result.length).toBeLessThan(40_000)
  })
})

describe('forecastBalances: blanks and zero', () => {
  it('starts after the last non-blank row, ignoring trailing blanks', () => {
    expect(forecast({ balances: ['100.00', '90.00', null, null], payments: money([0, 10, 0, 0]), rowCount: 4 }))
      .toEqual([null, null, '80.00', '70.00'])
  })

  it('ignores balances beyond the row count and adds no row', () => {
    const balances = ['1000.00', '990.00', null, '1.00']

    expect(forecast({ balances, payments: money([0, 10, 0, 0]), rowCount: 3 })).toEqual([null, null, '980.00'])
    expect(forecast({ balances: flat(3), payments: money([0, 10, 10]), rowCount: 2 })).toEqual([])
  })

  it.each([
    ['no balances', []],
    ['only blanks', [null, null]],
    ['a single balance', ['100.00']],
    ['no pair of adjacent balances', ['100.00', null, '90.00']],
  ])('has no forecast with %s', (_, balances) => {
    expect(forecast({ balances, payments: money(balances.map(() => 10)), rowCount: 12 })).toEqual([])
  })

  it('has no forecast without payment totals', () => {
    expect(forecast({ balances: flat(2), payments: [], rowCount: 12 })).toEqual([])
  })

  it('has no forecast when the payment is zero', () => {
    expect(onePayment('1000.00', '0.00')).toEqual([])
  })

  it.each([
    ['equals', '10.00'],
    ['is less than', '9.99'],
  ])('has no forecast when the payment %s the first row interest', (_, payment) => {
    expect(onePayment('1000.00', payment, 8, [rate(12)])).toEqual([])
  })

  it('forecasts when the payment is one minor unit more than the first row interest', () => {
    expect(onePayment('1000.00', '10.01', 3, [rate(12)])).toEqual([null, null, '999.99'])
  })

  it.each([
    ['there are no rate changes', []],
    ['the first change is after the first forecast row date', [rate(12, '2026-03-03')]],
  ])('has no forecast when %s', (_, rateChanges) => {
    expect(onePayment('1000.00', '100.00', 8, rateChanges)).toEqual([])
  })

  it('shows one zero when the forecast reaches it exactly, then ends', () => {
    expect(onePayment('20.00', '10.00')).toEqual([null, null, '10.00', '0.00'])
  })

  it('shows zero for the first result below zero, then ends', () => {
    expect(onePayment('15.00', '10.00')).toEqual([null, null, '5.00', '0.00'])
  })

  it('stops at the final row while still above zero', () => {
    expect(onePayment('900.00', '100.00', 3)).toEqual([null, null, '800.00'])
  })

  it('has no forecast when the last balance is on the final row', () => {
    expect(onePayment('900.00', '100.00', 2)).toEqual([])
  })

  it.each(['0.00', '-5.00', '-0.50'])('shows zero on the next row only after a last balance of %s', (last) => {
    expect(onePayment(last, '10.00', 8, [rate(12)])).toEqual([null, null, '0.00'])
  })

  it('has no forecast for a row dated after 31 Dec 9999', () => {
    const scenario = { balances: flat(2), payments: money([0, 100]), disbursalDate: '9999-10-01', rowCount: 8 }

    expect(forecast(scenario)).toEqual([])
  })
})

describe('forecastBalances against the Bank Schedule', () => {
  const inputs = {
    openingBalanceCents: 50_000_000,
    disbursalDate: '2023-11-29',
    duration: 360,
    paymentFrequency: 'Monthly' as const,
    rateChanges: [rate(6, '2023-11-29')],
  }
  const dollars = (cents: number) => (cents / 100).toFixed(2)

  // 041 FR-005: forecast rows are plotted at their Bank Schedule rows' moved dates.
  it('places forecast values at the moved dates', () => {
    const calculated = calculateSchedule(inputs) ?? []
    const balances = [...Array<null>(33).fill(null), '350000.00', '345000.00']
    const payments = money(balances.map(() => 5000))

    const points = balancePoints(
      forecastBalances(balances, payments, 'Monthly', 360, inputs.disbursalDate, NO_INTEREST),
      calculated,
    )

    // 29 Nov 2026 is a Sunday.
    expect(points.slice(0, 2).map((point) => [point.date, point.amount]))
      .toEqual([['2026-11-30', '340000.00'], ['2026-12-29', '335000.00']])
  })

  // SC-002.
  it('never reaches zero later when a payment is added to a period in the window', () => {
    const start = (calculateSchedule(inputs) ?? []).slice(0, 18)
    const balances = start.map((period) => period.closingCents)
    const payments = start.map((period, index) => period.repaymentCents + (index % 3) * 1000)
    const zeroRow = (balanceCents: number[], paymentCents: number[]) => {
      const row = forecastBalances(
        balanceCents.map(dollars), paymentCents.map(dollars), 'Monthly', 360, inputs.disbursalDate, inputs.rateChanges,
      ).indexOf('0.00')
      return row < 0 ? Number.POSITIVE_INFINITY : row
    }
    const before = zeroRow(balances, payments)
    expect(before).toBeLessThan(360)

    // Every period of the 12 in the window, and one older than it.
    for (let paid = 5; paid < 18; paid += 1) {
      for (const extra of [1, 50_000, 2_800_000, 60_000_000]) {
        const after = zeroRow(
          balances.map((balance, index) => (index >= paid ? balance - extra : balance)),
          payments.map((payment, index) => (index === paid ? payment + extra : payment)),
        )

        expect(after, `${extra} cents in period ${paid + 1}`).toBeLessThanOrEqual(before)
      }
    }
  })

  // SC-003.
  it.each([
    ['Monthly', 360, 24],
    ['Fortnightly', 780, 60],
    ['Weekly', 1560, 120],
  ] as const)('reaches zero within one period of the final %s row when payments equal its repayments', (
    paymentFrequency,
    duration,
    paidPeriods,
  ) => {
    const calculated = calculateSchedule({ ...inputs, paymentFrequency, duration }) ?? []
    const history = calculated.slice(0, paidPeriods)

    const result = forecastBalances(
      history.map((period) => dollars(period.closingCents)),
      history.map((period) => dollars(period.repaymentCents)),
      paymentFrequency,
      // Rows past the end, so a late zero shows.
      duration + 5,
      inputs.disbursalDate,
      inputs.rateChanges,
    )

    expect(Math.abs(result.indexOf('0.00') - (duration - 1))).toBeLessThanOrEqual(1)
  })
})

describe('forecastTerms', () => {
  const rates = [
    { annualRatePercent: 6, effectiveDate: '2024-01-15' },
    { annualRatePercent: 7, effectiveDate: '2025-04-01' },
  ]

  it('gives the median recent payment and the rate at the first forecast row', () => {
    const terms = forecastTerms(
      ['100000', '99000', '98000'], ['0', '1000.00', '1200.00'], 'Monthly', 360, '2024-01-15', rates,
    )

    expect(terms).toEqual({ payment: '1100.00', annualRatePercent: 6 })
  })

  it('is null without a forecast', () => {
    expect(forecastTerms(['100000'], ['0'], 'Monthly', 360, '2024-01-15', rates)).toBeNull()
  })
})
