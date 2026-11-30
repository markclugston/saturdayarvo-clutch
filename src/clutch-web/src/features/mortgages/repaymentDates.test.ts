import { describe, expect, it } from 'vitest'
import { daysBetween, finalRepaymentDate, formatMessageDate, parseDate, repaymentDate } from './repaymentDates'

// Payment N is the disbursal date plus N intervals (022 FR-007).
describe('finalRepaymentDate (shared vectors with the API)', () => {
  it.each([
    ['2023-11-29', 1, 'Monthly', '2023-12-29'],
    ['2023-11-29', 360, 'Monthly', '2053-11-29'],
    ['2000-01-01', 360, 'Monthly', '2030-01-01'],
    ['2024-01-31', 1, 'Monthly', '2024-02-29'],
    ['2024-01-31', 2, 'Monthly', '2024-03-31'],
    ['2024-01-31', 3, 'Monthly', '2024-04-30'],
    ['2000-01-01', 3, 'Weekly', '2000-01-22'],
    ['2000-01-01', 3, 'Fortnightly', '2000-02-12'],
    ['0001-01-01', 1, 'Monthly', '0001-02-01'],
    ['0004-02-29', 12, 'Monthly', '0005-02-28'],
    ['0050-01-01', 1, 'Weekly', '0050-01-08'],
    ['9999-10-31', 2, 'Monthly', '9999-12-31'],
  ] as const)('%s x %i %s -> %s', (first, periods, frequency, expected) => {
    expect(finalRepaymentDate(first, periods, frequency)).toBe(expected)
  })

  it.each(['Weekly', 'Fortnightly', 'Monthly'] as const)(
    'returns null when %s runs past 31 Dec 9999',
    (frequency) => {
      expect(finalRepaymentDate('2000-01-01', 3_000_000_000, frequency)).toBeNull()
    },
  )

  it('accepts a weekly schedule ending exactly on 31 Dec 9999 and rejects one more period', () => {
    expect(finalRepaymentDate('9999-12-10', 3, 'Weekly')).toBe('9999-12-31')
    expect(finalRepaymentDate('9999-12-10', 4, 'Weekly')).toBeNull()
    expect(finalRepaymentDate('9999-12-17', 3, 'Weekly')).toBeNull()
  })

  it('returns null one month past December 9999', () => {
    expect(finalRepaymentDate('9999-12-01', 1, 'Monthly')).toBeNull()
    expect(finalRepaymentDate('9999-10-31', 3, 'Monthly')).toBeNull()
  })

  it('returns null for unreadable input', () => {
    expect(finalRepaymentDate('01/01/2000', 1, 'Monthly')).toBeNull()
    expect(finalRepaymentDate('2000-01-01', 1.5, 'Monthly')).toBeNull()
    expect(finalRepaymentDate('2000-01-01', 0, 'Monthly')).toBeNull()
  })
})

// 041 FR-001, FR-002, FR-006: a weekend date moves to the following Monday.
describe('repaymentDate (shared vectors with the API)', () => {
  it.each([
    ['2023-11-29', 36, 'Monthly', '2026-11-30'], // Sunday
    ['2023-11-29', 37, 'Monthly', '2026-12-29'], // Tuesday, still from disbursal
    ['2023-11-29', 24, 'Monthly', '2025-12-01'], // Saturday, into the next month
    ['2023-11-29', 1, 'Monthly', '2023-12-29'], // Friday
    ['2023-11-29', 2, 'Monthly', '2024-01-29'], // Monday
    ['2025-12-31', 1, 'Monthly', '2026-02-02'], // Saturday 31 Jan, the day exists
    ['2026-01-31', 1, 'Monthly', '2026-03-02'], // no 31 Feb: Sunday 1 Mar
    ['2026-01-31', 2, 'Monthly', '2026-03-31'],
    ['2026-01-03', 1, 'Weekly', '2026-01-12'], // Saturday
    ['2026-01-03', 2, 'Weekly', '2026-01-19'],
    ['2026-01-04', 1, 'Fortnightly', '2026-01-19'], // Sunday
    ['2026-01-04', 2, 'Fortnightly', '2026-02-02'],
    ['2026-01-05', 1, 'Weekly', '2026-01-12'], // Monday
    ['9999-12-18', 1, 'Weekly', '9999-12-27'], // Saturday
    ['9999-12-10', 3, 'Weekly', '9999-12-31'], // Friday, the last date
  ] as const)('%s x %i %s -> %s', (first, periods, frequency, expected) => {
    expect(repaymentDate(first, periods, frequency)).toBe(expected)
  })

  // 041 FR-008: a monthly disbursal day missing from the month rolls to the 1st of the next month, then the
  // weekend move applies. finalRepaymentDate keeps clamping. Samples from contracts/repayment-date.md.
  it.each([
    ['2023-11-29', 15, '2025-02-28', '2025-03-03'], // no 29 Feb 2025: Saturday 1 Mar, moved
    ['2023-11-29', 16, '2025-03-29', '2025-03-31'], // back to the 29th, a Saturday
    ['2025-01-31', 3, '2025-04-30', '2025-05-01'], // no 31 Apr: Thursday 1 May, not Wednesday 30 Apr
    ['2025-12-31', 1, '2026-01-31', '2026-02-02'], // the 31st exists: not rolled
    ['2026-01-31', 1, '2026-02-28', '2026-03-02'], // no 31 Feb: Sunday 1 Mar, moved
    ['9999-10-31', 1, '9999-11-30', '9999-12-01'], // no 31 Nov 9999: Wednesday 1 Dec 9999
    ['9999-10-31', 2, '9999-12-31', '9999-12-31'], // the last date, a Friday
    ['2024-01-30', 1, '2024-02-29', '2024-03-01'], // no 30 Feb in a leap year: Friday 1 Mar
    ['2024-01-29', 1, '2024-02-29', '2024-02-29'], // 29 Feb 2024 exists, a Thursday
  ] as const)('rolls a missing monthly day: %s x %i (%s) -> %s', (first, periods, calculated, expected) => {
    expect(finalRepaymentDate(first, periods, 'Monthly')).toBe(calculated)
    expect(repaymentDate(first, periods, 'Monthly')).toBe(expected)
  })

  it.each([29, 30, 31])('never gives a month end the disbursal day %i misses', (day) => {
    for (let period = 1; period <= 120; period += 1) {
      const date = repaymentDate(`2023-01-${day}`, period, 'Monthly') ?? ''
      const dayOfMonth = Number(date.slice(8, 10))
      expect(dayOfMonth >= day || dayOfMonth <= 3, `period ${period}: ${date}`).toBe(true)
    }
  })

  it.each(['Weekly', 'Fortnightly', 'Monthly'] as const)('never gives a weekend date (%s)', (frequency) => {
    for (let offset = 0; offset < 7; offset += 1) {
      const disbursal = new Date(Date.UTC(2024, 0, 27 + offset)).toISOString().slice(0, 10)
      for (let period = 1; period <= 120; period += 1) {
        const date = repaymentDate(disbursal, period, frequency)
        expect([0, 6]).not.toContain(new Date(`${date}T00:00:00Z`).getUTCDay())
      }
    }
  })

  it.each([
    ['2000-06-15', 0, 'Monthly'],
    ['01/01/2000', 1, 'Monthly'],
    ['2000-01-01', 1.5, 'Monthly'],
    ['2000-01-01', 3_000_000_000, 'Weekly'],
    ['9999-12-10', 4, 'Weekly'],
    ['9999-12-01', 1, 'Monthly'],
  ] as const)('is null when the calculated date is: %s x %f %s', (first, periods, frequency) => {
    expect(repaymentDate(first, periods, frequency)).toBeNull()
  })
})

describe('formatMessageDate', () => {
  it.each([
    ['2000-01-01', '1 Jan 2000'],
    ['0001-01-01', '1 Jan 0001'],
    ['0050-12-09', '9 Dec 0050'],
    ['2029-12-01', '1 Dec 2029'],
  ])('%s -> %s', (value, expected) => {
    expect(formatMessageDate(value)).toBe(expected)
  })
})

describe('parseDate', () => {
  it('rejects impossible and badly shaped dates', () => {
    expect(parseDate('2000-13-45')).toBeNull()
    expect(parseDate('01/01/2000')).toBeNull()
    expect(parseDate('2001-02-29')).toBeNull()
    expect(parseDate('0000-01-01')).toBeNull()
    expect(parseDate('2000-02-29')).toEqual({ year: 2000, month: 2, day: 29 })
  })
})

describe('daysBetween', () => {
  it.each([
    ['2023-12-29', '2024-01-29', 31],
    ['2024-02-28', '2024-03-01', 2],
    ['2023-02-28', '2023-03-01', 1],
    ['2024-05-05', '2024-05-05', 0],
    ['0050-01-01', '0050-01-08', 7],
    ['2024-01-08', '2024-01-01', -7],
  ])('%s to %s is %i days', (from, to, expected) => {
    expect(daysBetween(from, to)).toBe(expected)
  })
})
