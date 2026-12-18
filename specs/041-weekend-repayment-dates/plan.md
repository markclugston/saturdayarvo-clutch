# Implementation Plan: Weekend Repayment Dates

**Branch**: `041-weekend-repayment-dates` | **Date**: 2026-12-01 | **Spec**: [spec.md](spec.md)

## Summary

Every mortgage repayment date that falls on a Saturday or Sunday moves to the following Monday (FR-001). A new `RepaymentDate` function in the server and browser date modules wraps the existing calculation and applies the move; every place that places a value at a repayment date switches to it, while the "later than 31 Dec 9999" checks and the monthly fallback view keep the unmoved calculation (`contracts/repayment-date.md`).

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**:
- **Date rule**: `Domain/Mortgages/RepaymentDates.cs` and `features/mortgages/repaymentDates.ts` add `RepaymentDate` / `repaymentDate`: the scheduled date (a monthly disbursal day missing from the month rolls to the 1st of the next month, FR-008), moved to Monday on a weekend (FR-001). `FinalRepaymentDate` / `finalRepaymentDate` stay as the calculated, month-end clamped date (FR-002), so the duration limit and the monthly fallback view are unchanged. The roll happens inside `RepaymentDate` only: it applies exactly when the clamped day differs from the disbursal day, and never passes 31 Dec 9999 (a rolled date is at most 1 Dec 9999).
- **Server**: `PeriodBalances.MortgagePeriods` uses the moved date for period ends and starts (FR-004), so the balances endpoint and every view fed by it move together (FR-005). `MortgageValidator` uses the moved final date for the rate change range and its message (FR-007). The duration limit checks in `MortgageValidator` and `PeriodBalanceService` and `PeriodBalances.MonthlyPeriods` are unchanged.
- **Browser**: `scheduleCalculation.ts` (Bank Schedule period dates, which the Burndown chart, Forecast Balance and Actual Balance points read), `AmortizationSchedule.tsx` (`periodDate`) and `loanDraft.ts` (rate change range) switch to `repaymentDate` (FR-003, FR-005, FR-007). The duration limit check in `loanDraft.ts` is unchanged.
- No endpoint, request or response shape, schema or package changes.

**Performance Goals**: Constitution defaults.

**Constraints**: The server and browser copies must return the same date for the same inputs. A moved date never passes 31 Dec 9999 (a Friday), so no new null case arises.

**Scale/Scope**: 4 API files and 4 web files, plus their tests.

## Constitution Check

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Weekend move only; the rule is pure domain logic in the date modules. | Review | Pass |
| DOT-001 | Yes | .NET 10, no new packages. | Build, tests | Pending |
| ENG-001 | Yes | Unit tests for the rule in both copies, period boundaries, schedule dates, chart points and both range validations. | Test tasks, quality gates | Pending |
| SEC-001 | Yes | No endpoint or access rule added; the existing rate change input validation changes its upper bound only. | Independent OWASP review, dependency review | Pending |
| SEC-004 | Yes | The rate change date range ends on the moved final date in both the loan form and the server, with the same message (FR-007); tests cover both sides. | Validation tests in UI and server, security review | Pending |
| WEB-001 | Yes | Date values and one message bound change; no layout, control or list structure changes. | Frontend gates, UI compliance checklist | Pending |
| Perf & Observability | Yes | Same calculation cost; existing request metrics cover the balances endpoint. | 500 ms feedback | Pending |

N/A: DOT-002 (no query or schema change), AUD-001 (no audit records), OPS-001 (no migration, logging or health change), SEC-002 (no secrets or configuration), SEC-003 (no new financial data handled or disclosed).

WEB-001 style guide sections: §4 Form controls (rate change date error), §12 Lists (schedule table, values only). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

No list or table structure changes, so no §12 deviation.

## Project Structure

### Documentation (this feature)

```text
specs/041-weekend-repayment-dates/
├── plan.md
├── quickstart.md
├── contracts/repayment-date.md
└── tasks.md             # /speckit-tasks output
```

No `research.md` (no open unknowns) and no `data-model.md` (no entity or schema change).

### Source Code (files this feature touches)

```text
src/Clutch.API/Domain/Mortgages/{RepaymentDates,PeriodBalances,MortgageValidator}.cs
tests/Clutch.API.Tests/Unit/Mortgages/{RepaymentDatesTests,PeriodBalancesTests,MortgageValidatorTests}.cs
src/clutch-web/src/features/mortgages/{repaymentDates,scheduleCalculation,loanDraft}.ts
src/clutch-web/src/features/mortgages/AmortizationSchedule.tsx
src/clutch-web/src/features/mortgages/*.test.ts(x) beside each changed file
```

**Structure Decision**: Existing layout, following sibling files.
