import { describe, expect, it } from 'vitest'
import { earlierText, monthsText, monthYear, payoffSummary, savedAmountText, yearsText } from './payoffSummary'
import type { ScheduledPeriod } from './scheduleCalculation'

const period = (number: number, date: string, interestCents: number): ScheduledPeriod => ({
  period: number,
  date,
  openingCents: 0,
  interestCents,
  repaymentCents: 0,
  closingCents: 0,
})

// Four monthly rows from 15 Jan 2024. The Bank Schedule charges $2,500.00 in total.
const schedule = [
  period(1, '2024-02-15', 100000),
  period(2, '2024-03-15', 75000),
  period(3, '2024-04-15', 50000),
  period(4, '2024-05-15', 25000),
]

type Overrides = Partial<Parameters<typeof payoffSummary>[0]>
type Cells = (string | null)[]

/** $100,000.00 at 12% a year, so 1% of the balance a month. */
function summaryOf(balances: Cells, forecast: Cells = [], overrides: Overrides = {}) {
  return payoffSummary({
    schedule,
    openingBalanceCents: 10000000,
    disbursalDate: '2024-01-15',
    paymentFrequency: 'Monthly',
    rateChanges: [{ annualRatePercent: 12, effectiveDate: '2024-01-15' }],
    actual: { status: 'ready', balances, forecast },
    ...overrides,
  })
}

describe('payoffSummary', () => {
  it('compares a forecast that pays off early with the Bank Schedule (FR-003, FR-004)', () => {
    // Interest: 1% of 100,000, of 60,000 and, on the forecast row, of the last Actual Balance 30,000 = $1,900.00.
    expect(summaryOf(['60000.00', '30000.00'], [null, null, '0.00'])).toEqual({
      status: 'ahead',
      bankPayoffDate: '2024-05-15',
      forecastPayoffDate: '2024-04-15',
      paidOff: false,
      monthsSaved: 1,
      yearsSaved: 0,
      interestSavedCents: 60000,
    })
  })

  it('charges each forecast row on the previous Forecast Balance (R1)', () => {
    // 1,000 + 600 (on 60,000) + 400 (on the forecast 40,000) = $2,000.00.
    expect(summaryOf(['60000.00'], [null, '40000.00', '0.00'])?.interestSavedCents).toBe(50000)
  })

  it('charges a blank period on the latest known balance before it (R1)', () => {
    // 1,000 + 600 + 600 (row 2 is blank) + 200 (on 20,000) = $2,400.00.
    expect(summaryOf(['60000.00', null, '20000.00'], [null, null, null, '0.00'])?.interestSavedCents).toBe(10000)
  })

  it('charges the Opening Balance until the first Actual Balance (R1)', () => {
    // 1,000 + 1,000 + 100 (on 10,000) = $2,100.00.
    expect(summaryOf([null, '10000.00'], [null, null, '0.00'])?.interestSavedCents).toBe(40000)
  })

  it('rounds each period half away from zero to cents (R2)', () => {
    // 1% of $100.50 is 100.5 cents, charged as 101: 100,000 + 101 cents.
    expect(summaryOf(['100.50'], [null, '0.00'])?.interestSavedCents).toBe(250000 - 100101)
  })

  it('uses the Bank Schedule rate method for a rate change (FR-003)', () => {
    const rateChanges = [
      { annualRatePercent: 12, effectiveDate: '2024-01-15' },
      { annualRatePercent: 24, effectiveDate: '2024-02-15' },
    ]
    // 1,000 + 2% of 60,000 = $2,200.00.
    expect(summaryOf(['60000.00'], [null, '0.00'], { rateChanges })?.interestSavedCents).toBe(30000)
  })

  it('shows an increase in interest as a negative saving', () => {
    // 1,000 + 2,000 (on 200,000) + 100 = $3,100.00 against $2,500.00.
    expect(summaryOf(['200000.00', '10000.00'], [null, null, '0.00'])?.interestSavedCents).toBe(-60000)
  })

  it('counts a payoff in the Bank Payoff month as ahead with nothing saved in time', () => {
    const summary = summaryOf(['60000.00'], [null, '40000.00', '20000.00', '0.00'])

    expect(summary).toMatchObject({ status: 'ahead', forecastPayoffDate: '2024-05-15', monthsSaved: 0, yearsSaved: 0 })
    // 1,000 + 600 + 400 + 200.
    expect(summary?.interestSavedCents).toBe(30000)
  })

  it('is behind, with no savings or payoff date, when the forecast does not reach $0 (FR-010)', () => {
    expect(summaryOf(['90000.00'], [null, '80000.00', '70000.00', '60000.00'])).toEqual({
      status: 'behind',
      bankPayoffDate: '2024-05-15',
      forecastPayoffDate: null,
      paidOff: false,
      monthsSaved: null,
      yearsSaved: null,
      interestSavedCents: null,
    })
  })

  it('is behind when there is no forecast at all', () => {
    expect(summaryOf(['90000.00'], [])).toMatchObject({ status: 'behind', forecastPayoffDate: null })
  })

  it.each([['0.00'], ['-10.00']])('pays off on the first Actual Balance of %s, ignoring later rows (FR-015)', (zero) => {
    const summary = summaryOf(['60000.00', zero, '5000.00'], [null, null, null, '0.00'])

    // 1,000 + 600 = $1,600.00; two months before May 2024.
    expect(summary).toMatchObject({
      status: 'ahead',
      paidOff: true,
      forecastPayoffDate: '2024-03-15',
      monthsSaved: 2,
      yearsSaved: 0,
      interestSavedCents: 90000,
    })
  })

  it.each([
    ['none' as const],
    ['loading' as const],
    ['failed' as const],
  ])('is unavailable while the balances are %s, keeping the Bank Payoff date (FR-011)', (status) => {
    expect(summaryOf([], [], { actual: { status, balances: [], forecast: [] } })).toEqual({
      status: 'unavailable',
      bankPayoffDate: '2024-05-15',
      forecastPayoffDate: null,
      paidOff: false,
      monthsSaved: null,
      yearsSaved: null,
      interestSavedCents: null,
    })
  })

  it('is unavailable without an Actual Balance in a schedule row', () => {
    expect(summaryOf([null, null])?.status).toBe('unavailable')
    // A balance past the last row is not plotted.
    expect(summaryOf([null, null, null, null, '0.00'])?.status).toBe('unavailable')
  })

  it('is null without a schedule', () => {
    expect(summaryOf(['60000.00'], [], { schedule: [] })).toBeNull()
  })

  // Calendar months to Aug 2030; years are months / 12 rounded to the nearest whole year.
  it.each([
    ['2030-07-31', 1, 0],
    ['2030-03-01', 5, 0],
    ['2030-02-28', 6, 1],
    ['2029-02-27', 18, 2],
    ['2028-09-01', 23, 2],
    ['2009-08-31', 252, 21],
  ])('saves from %s %i months and %i years (FR-004)', (date, months, years) => {
    const summary = summaryOf(['0.00'], [], {
      schedule: [period(1, date, 0), period(2, '2030-08-01', 0)],
      disbursalDate: '2000-01-15',
      rateChanges: [{ annualRatePercent: 12, effectiveDate: '2000-01-15' }],
    })

    expect(summary).toMatchObject({ monthsSaved: months, yearsSaved: years })
  })
})

describe('Payoff Summary text', () => {
  const ahead = summaryOf(['60000.00', '30000.00'], [null, null, '0.00'])
  const behind = summaryOf(['90000.00'])

  it('writes a month and year', () => {
    expect(monthYear('2032-08-16')).toBe('Aug 2032')
    expect(monthYear(null)).toBe('-')
  })

  it('writes years and months, singular for 1, with a dash for none', () => {
    expect([yearsText(21), yearsText(1), yearsText(0), yearsText(null)]).toEqual(['21 years', '1 year', '0 years', '-'])
    expect([monthsText(252), monthsText(1), monthsText(0), monthsText(null)])
      .toEqual(['252 months', '1 month', '0 months', '-'])
  })

  it('writes how much earlier, or a dash', () => {
    expect(earlierText(ahead)).toBe('0 years earlier')
    expect(earlierText(behind)).toBe('-')
    expect(earlierText(null)).toBe('-')
  })

  it('writes the interest saved in whole dollars, rounding half away from zero (R2)', () => {
    expect(savedAmountText(12345649)).toBe('$123,456')
    expect(savedAmountText(12345650)).toBe('$123,457')
    expect(savedAmountText(-150)).toBe('-$2')
    expect(savedAmountText(-49)).toBe('$0')
    expect(savedAmountText(null)).toBe('-')
  })
})
