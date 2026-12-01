# Data Model: Interest-Aware Forecast Balance

Nothing is stored; no schema change. Rules are in [spec.md](spec.md) (FR-001 to FR-008); the wire shape is in [contracts/period-balances-api.md](contracts/period-balances-api.md).

## Payment total (server, derived)

| Field | Type | Constraint |
|---|---|---|
| period | 1-based index | Same index as the period's balance entry; mortgage mode only |
| total | decimal, ≥ 0 | Sum of `Transaction.Amount` in the debt-reducing direction (FR-001; `inverted` from `PeriodBalances.Orient`) and `TransactionDate` in the period's `BalancePeriod` window (`PeriodBalances.MortgagePeriods`); 0 when none |

- One total per balance entry (same count as `balances`, including blank balance entries); none in fallback mode.
- Formatted with the account currency's minor units, as balances are.

## Forecast inputs (browser)

`forecastBalances(balances, payments, frequency, rowCount, disbursalDate, rateChanges)`

| Input | Source |
|---|---|
| `balances`, `payments` | Period balance read |
| `frequency`, `rowCount`, `disbursalDate` | Mortgage Details (as today) |
| `rateChanges` | `ScheduleInputs.rateChanges` shape (`annualRatePercent`, `effectiveDate`): from `rateChangeInputs` for the table, from the calculation inputs for the chart |

## Forecast payment (browser, derived)

- Taken from payment totals at indices `i` where `balances[i]` and `balances[i − 1]` are non-blank (FR-002), newest first from the last non-blank balance, up to 12 / 26 / 52.
- Median with the existing half-up mean for even counts (FR-003). None when no pair exists.

## Forecast row (browser, derived)

For row index `r` (period `r + 1`) after the last non-blank balance `L`:

| Field | Rule |
|---|---|
| start, end | `D(r)`, `D(r + 1)` via `repaymentDate`; `D(0)` = Disbursal Date |
| rate | Shared helper from `scheduleCalculation.ts`: latest change effective on or before `start`, day-blended across later changes before `end`; none → no rate (FR-004, FR-005) |
| interest | `round(previous × weighted rate)` in minor units, half away from zero |
| balance | `previous + interest − payment`; `≤ 0` → `0` and stop (FR-006, 027) |

Blank forecast (empty result) when: no last balance, `L` is the final row, no payment pairs, payment ≤ 0, no rate for the first forecast row, or payment ≤ first row's interest (FR-007). A later row whose rate rises so that the balance stops falling continues as calculated until `rowCount`.
