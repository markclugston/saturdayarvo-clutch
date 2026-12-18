# Implementation Plan: Interest-Aware Forecast Balance

**Branch**: `042-interest-aware-forecast` (feature name; these documents are on `main`) | **Date**: 2026-12-01 | **Spec**: [spec.md](spec.md)

## Summary

The period balance read also returns each period's payment total: the sum of the linked account's debt-reducing transactions in the period's window (FR-001). `forecastBalances` takes those totals and the mortgage's interest rate changes, finds the median payment, and steps the balance forward with each period's interest from the Bank Schedule's method (FR-003 to FR-007). The interest rate method is moved out of `calculateSchedule` into a shared helper so both projections use the same code. The column, chart and their 027 rules are unchanged.

## Technical Context

**Baseline**: Existing stack and decisions (`.specify/docs/code-index.md`). Ownership, validation, error format, logging and metrics of the read stay as in `PeriodBalanceService.cs`.

**Feature-specific changes**:
- `GET /api/mortgages/period-balances` response gains `payments` ([contracts/period-balances-api.md](contracts/period-balances-api.md)). No new endpoint, query parameter or validation rule.
- `PeriodBalanceService`: one query reads the account's transactions (date, sequence, amount, direction, balance) instead of only balance-bearing ones; balance points and debt-reducing amounts (direction per FR-001, from whether `Orient` inverts) are split in memory. Served by the existing `(AccountId, TransactionDate, Sequence)` index. No schema change or migration.
- `PeriodBalances` (domain): new pure `PaymentTotals(payments, periods, count)` summing debt-reducing amounts (FR-001) per period window, for the periods that have a balance entry.
- `scheduleCalculation.ts`: the day-weighted periodic rate for `[start, end)` and the rate lookup become an exported helper; `calculateSchedule` calls it with unchanged results.
- `forecastBalances.ts`: new inputs and algorithm ([data-model.md](data-model.md)).
- `actualBalances.ts`: `useActualBalances` takes `rateChanges` and passes payments and rates to `forecastBalances`. `LoanPayoffTimeline` passes `calculation?.rateChanges` to `BurnDownChart` (new prop). `AmortizationSchedule` (new prop) takes the form's rate changes from `rateChangeInputs` in `loanDraft.ts`, which does not need a valid Opening Balance (027 FR-007a), passed up by `LoanDetailsForm` through `MortgagesPage`. The chart's balance axis covers the forecast values.
- `schemas.ts`: `PeriodBalancesSchema.payments`. Test mocks of the read (`testSupport.tsx`, e2e fixtures) add it.
- `.specify/docs/code-index.md`: forecast pointer reworded (median payment and interest).

**Performance Goals**: SC-004 (027 SC-003): forecast within 500 ms of the balances at 1,560 periods; one memoised linear pass.

**Constraints**:
- Balances and payments stay exact (bigint minor units); interest is `round half away from zero(balance × weighted periodic rate)` in floating point, as `calculateSchedule` does, then converted to minor units.
- Forecast row k is the period `[D(k − 1), D(k))` with `D` from `repaymentDate` (`D(0)` the Disbursal Date), matching the Bank Schedule.
- Actual Balance values, period windows and the fallback mode are unchanged; `payments` is empty in fallback mode.

**Scale/Scope**: One response field, one domain helper, one service query, one refactored helper, the forecast function and its hook wiring, tests.

No open clarifications: Phase 0 skipped, no `research.md`.

## Constitution Check

*GATE: passed before Phase 0; re-checked after Phase 1 — no change.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only the requested calculation; totals in a pure domain helper, forecast in a pure TS function; UI in clutch-web | Review | PASS |
| DOT-001 | Yes | .NET 10 service and domain change | Build, unit and integration tests | PASS |
| DOT-002 | Yes | Changed EF Core read of Transactions, no schema change | Independent query review; provider-backed integration test of payment totals (SQL Server fixture) | PASS |
| ENG-001 | Yes | Unit tests (domain totals, `forecastBalances`, shared rate helper), integration test (endpoint), component tests (hook, column, chart), schedule regression tests unchanged | Test tasks; quickstart gates | PASS |
| OPS-001 | Yes | Existing structured log and `MortgageMetrics.RecordBalanceRead` cover the read; amounts never logged; no migration | Review | PASS |
| SEC-001 | Yes | Same authenticated, owner-scoped read (`AccountService.GetOwnedAsync`); no new input | Independent security review | PASS |
| SEC-003 | Yes | Totals are derived from the owner's own transactions, returned only to the owner, not stored or logged | Independent security review | PASS |
| SEC-004 | Yes | No new input field; client schema validates `payments` strings like `balances` | Schema tests; security review | PASS |
| WEB-001 | Yes | Values change only; no new control, token or layout | Frontend gates, UI compliance checklist | PASS |
| Perf & Observability | Yes | SC-004 timing test; existing balance-read metric | Component timing test at 1,560 periods | PASS |

N/A: AUD-001 (no audit records), SEC-002 (no secrets or configuration).

**Style guide sections**: §5 Charts and the schedule table as built by 027; no section changes. Gate: every item in `clutch-ui-style/references/compliance-checklist.md`, expected unchanged results from 027 (including its recorded exception).

No list or table is added or changed in structure (§12 not engaged).

## Project Structure

### Documentation (this feature)

```text
specs/042-interest-aware-forecast/
├── plan.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── period-balances-api.md
└── tasks.md             # /speckit-tasks output
```

### Source Code (files this feature touches)

```text
src/Clutch.API/Domain/Mortgages/PeriodBalances.cs                       # PaymentTotals
src/Clutch.API/Application/Mortgages/PeriodBalanceService.cs            # one query, payments in result
tests/Clutch.API.Tests/Unit/Mortgages/PeriodBalancesTests.cs
tests/Clutch.API.Tests/Integration/Mortgages/PeriodBalancesTests.cs
src/clutch-web/src/lib/api/schemas.ts                                   # payments
src/clutch-web/src/features/mortgages/scheduleCalculation.ts            # exported periodic-rate helper
src/clutch-web/src/features/mortgages/scheduleCalculation.test.ts       # helper tests (existing schedule tests unchanged)
src/clutch-web/src/features/mortgages/forecastBalances.ts
src/clutch-web/src/features/mortgages/forecastBalances.test.ts
src/clutch-web/src/features/mortgages/actualBalances.ts                 # rateChanges param
src/clutch-web/src/features/mortgages/actualBalances.test.ts
src/clutch-web/src/features/mortgages/AmortizationSchedule.tsx          # rateChanges prop
src/clutch-web/src/features/mortgages/BurnDownChart.tsx                 # rateChanges prop
src/clutch-web/src/features/mortgages/LoanPayoffTimeline.tsx            # passes rate changes to both views
src/clutch-web/src/features/mortgages/loanDraft.ts                      # rateChangeInputs
src/clutch-web/src/features/mortgages/LoanDetailsForm.tsx               # reports the rate changes
src/clutch-web/src/features/mortgages/MortgagesPage.tsx                 # holds them for the timeline
src/clutch-web/src/features/mortgages/testSupport.tsx                   # mock payments
src/clutch-web/src/features/mortgages/*.test.tsx                        # expected forecast values
src/clutch-web/e2e/style-guide.spec.ts, e2e/mortgages.spec.ts            # mocked responses and expected values
.specify/docs/code-index.md
```

**Structure Decision**: Existing layout, following sibling files.

## Complexity Tracking

| Deviation | Why needed | Simpler alternative rejected because |
|---|---|---|
| Performance & Observability: no new OpenTelemetry metric | The existing balance-read metric already covers the only request; the forecast is browser derivation (027 took the same position) | A client telemetry pipeline is out of scope (ARC-001) |
