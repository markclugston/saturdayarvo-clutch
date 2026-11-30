# Contract: Repayment Date

Shared by `src/Clutch.API/Domain/Mortgages/RepaymentDates.cs` and `src/clutch-web/src/features/mortgages/repaymentDates.ts`. Both copies return the same date for the same inputs.

## Functions

| Server | Browser | Returns |
|--------|---------|---------|
| `FinalRepaymentDate(DateOnly disbursalDate, long periods, PaymentFrequency frequency) → DateOnly?` | `finalRepaymentDate(disbursalDate: string, periods: number, frequency) → string \| null` | Unchanged: the calculated date of period `periods`; null past 31 Dec 9999 or for invalid input. |
| `RepaymentDate(DateOnly disbursalDate, long periods, PaymentFrequency frequency) → DateOnly?` | `repaymentDate(disbursalDate: string, periods: number, frequency) → string \| null` | New: the scheduled date, plus 2 days on a Saturday and 1 day on a Sunday (spec FR-001). The scheduled date is `FinalRepaymentDate`, except for Monthly when its day differs from the disbursal day (the day is missing from the month and was clamped): then the 1st of the following month (spec FR-008). Null exactly when `FinalRepaymentDate` is null. |

## Callers

| Use | Function |
|-----|----------|
| Schedule Date column, Bank Schedule period dates, chart and balance points, Actual Balance period ends and starts | `RepaymentDate` / `repaymentDate` |
| Interest rate change latest date and "Choose a date from … to …" message, server and loan form | `RepaymentDate` / `repaymentDate` of the final period |
| "The final repayment date would be later than 31 Dec 9999" duration checks | `FinalRepaymentDate` / `finalRepaymentDate` (unchanged) |
| Monthly fallback view periods (`PeriodBalances.MonthlyPeriods`) | `FinalRepaymentDate` (unchanged) |

## Samples (both copies)

| Disbursal | Frequency | Period | `FinalRepaymentDate` | `RepaymentDate` |
|-----------|-----------|--------|----------------------|-----------------|
| 29 Nov 2023 | Monthly | 15 | Fri 28 Feb 2025 | Mon 3 Mar 2025 (rolled to Sat 1 Mar, moved) |
| 29 Nov 2023 | Monthly | 16 | Sat 29 Mar 2025 | Mon 31 Mar 2025 |
| 31 Jan 2025 | Monthly | 3 | Wed 30 Apr 2025 | Thu 1 May 2025 (rolled) |
| 31 Dec 2025 | Monthly | 1 | Sat 31 Jan 2026 | Mon 2 Feb 2026 (day exists, not rolled) |
| 31 Jan 2026 | Monthly | 1 | Sat 28 Feb 2026 | Mon 2 Mar 2026 (rolled to Sun 1 Mar, moved) |
| 31 Oct 9999 | Monthly | 1 | Tue 30 Nov 9999 | Wed 1 Dec 9999 (rolled) |

## Validation error (unchanged shape)

`interestRateChanges[i].effectiveDate`: `Choose a date from {disbursal date} to {moved final repayment date}`, e.g. `Choose a date from 29 Jan 2020 to 31 Jan 2050` for a final calculated date of Saturday 29 Jan 2050.
