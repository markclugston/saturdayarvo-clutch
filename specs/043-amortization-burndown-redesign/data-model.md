# Data Model: Amortization Burndown Redesign

Nothing is stored. One derived value, calculated in the browser by `payoffSummary.ts`. Rules are in [spec.md](spec.md) (FR-003, FR-004, FR-010, FR-011, FR-015); calculation details in [research.md](research.md).

## Payoff Summary

**Inputs**: the Bank Schedule (`ScheduledPeriod[]`, `scheduleCalculation.ts`), Opening Balance cents, Disbursal Date, Payment Frequency, interest rate changes, and the Actual and Forecast Balance cells (`ActualBalances.balances`, `.forecast`, `actualBalances.ts`) with their status.

| Field | Type | Constraint |
|-------|------|------------|
| `bankPayoffDate` | `string` (yyyy-MM-dd) | Date of the last schedule row. |
| `forecastPayoffDate` | `string \| null` | First Actual Balance ≤ 0 (FR-015), else the Forecast Balance row equal to 0; null when neither exists. |
| `paidOff` | `boolean` | True when an Actual Balance ≤ 0 exists; no Forecast Balance is drawn. |
| `monthsSaved` | `number \| null` | Whole calendar months from `forecastPayoffDate` to `bankPayoffDate`; null when not calculable or behind. ≥ 0. |
| `yearsSaved` | `number \| null` | `round(monthsSaved / 12)`; null with `monthsSaved`. |
| `interestSavedCents` | `number \| null` | Bank Schedule total interest minus estimated Actual + Forecast interest up to `forecastPayoffDate`; null when not calculable or behind. |
| `status` | `'ahead' \| 'behind' \| 'unavailable'` | `unavailable`: no account, balances not ready, or no Actual Balances; `behind`: `forecastPayoffDate` null or after the last schedule month; otherwise `ahead` (same month counts as ahead with 0 saved). |

## Forecast Terms

`forecastTerms` (`forecastBalances.ts`), shown in the Forecast Assumptions box. Null without a forecast.

| Field | Type | Constraint |
|-------|------|------------|
| `payment` | `string` (decimal) | The median recent payment total the forecast subtracts. |
| `annualRatePercent` | `number` | Rate at the start of the first forecast period. |

**Display rule**: any field that is null shows a dash (-) in boxes, annotation and timeline text (FR-010, FR-011). Dates show whenever not null, regardless of `status`.
