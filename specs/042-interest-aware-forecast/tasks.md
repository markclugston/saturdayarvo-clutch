---

description: "Interest-Aware Forecast Balance task list"
---

# Tasks: Interest-Aware Forecast Balance

**Input**: `specs/042-interest-aware-forecast/` (plan.md, spec.md, data-model.md, contracts/, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

## Phase 1: Foundational (blocks all stories)

- [X] T001 [P] Unit tests for the exported periodic-rate helper (one rate, mid-period change, no rate) in `src/clutch-web/src/features/mortgages/scheduleCalculation.test.ts` (FR-004, FR-005)
- [X] T002 Export the periodic-rate and rate-lookup helper from `src/clutch-web/src/features/mortgages/scheduleCalculation.ts`; `calculateSchedule` results unchanged (FR-004, FR-005)
- [X] T003 [P] Schema tests: `payments` required, regex per contract, rejects negatives and non-numeric strings, in `src/clutch-web/src/lib/api/schemas.test.ts` (SEC-004)
- [X] T004 Add `payments` to `PeriodBalancesSchema` per `contracts/period-balances-api.md` in `src/clutch-web/src/lib/api/schemas.ts` (FR-008, SEC-004)
- [X] T005 Add `payments` to period balance mocks in `src/clutch-web/src/features/mortgages/testSupport.tsx` and the mortgage `*.test.ts(x)` files that inline them (FR-008)

**Checkpoint**: build + fast tests pass; `calculateSchedule` results unchanged.

---

## Phase 2: User Story 1 - Forecast with falling interest (Priority: P1) 🎯 MVP

**Goal**: Forecast steps the balance with each period's interest and the median recent payment | **Independent Test**: spec US1 Independent Test

### Server: payment totals

- [X] T006 [P] [US1] `PaymentTotals` unit tests per data-model.md Payment total, for debts stored negative and positive, in `tests/Clutch.API.Tests/Unit/Mortgages/PeriodBalancesTests.cs` (FR-001)
- [X] T007 [P] [US1] Integration test (SQL Server fixture): owner gets `payments`, `[]` in fallback, 404 otherwise, in `tests/Clutch.API.Tests/Integration/Mortgages/PeriodBalancesTests.cs` (FR-001, SEC-001)
- [X] T008 [US1] Add pure `PaymentTotals(payments, periods, count)` per data-model.md Payment total in `src/Clutch.API/Domain/Mortgages/PeriodBalances.cs` (FR-001)
- [X] T009 [US1] One transactions query, balances and debt-reducing amounts (FR-001) split in memory, in `src/Clutch.API/Application/Mortgages/PeriodBalanceService.cs` (FR-001, OPS-001)
- [X] T010 [US1] Add `Payments` to the response record per `contracts/period-balances-api.md` in `src/Clutch.API/Application/Mortgages/PeriodBalanceService.cs` (FR-008)

### Browser: forecast

- [X] T011 [P] [US1] Median tests per quickstart.md (windows, pairs, rounding, zeros) in `src/clutch-web/src/features/mortgages/forecastBalances.test.ts` (FR-002, FR-003)
- [X] T012 [P] [US1] Hand-calculated interest tests per quickstart.md in `src/clutch-web/src/features/mortgages/forecastBalances.test.ts` (FR-004, FR-005, FR-006, SC-001)
- [X] T013 [P] [US1] Blank and zero-row tests per spec Edge Cases in `src/clutch-web/src/features/mortgages/forecastBalances.test.ts` (FR-007, SC-001)
- [X] T014 [P] [US1] Extra-payment and Bank Schedule match tests in `src/clutch-web/src/features/mortgages/forecastBalances.test.ts` (SC-002, SC-003)
- [X] T015 [US1] Implement `forecastBalances` per data-model.md with the T002 helper in `src/clutch-web/src/features/mortgages/forecastBalances.ts` (FR-002 to FR-008)
- [X] T016 [P] [US1] Hook tests: inputs passed, refresh without reload, blank while loading/failed/fallback, in `src/clutch-web/src/features/mortgages/actualBalances.test.ts` (FR-008, US1/AC7)
- [X] T017 [US1] `useActualBalances` takes `rateChanges` and passes payments and rates to `forecastBalances` in `src/clutch-web/src/features/mortgages/actualBalances.ts` (FR-008)
- [X] T018 [P] [US1] Forecast cells and chart series; unlinked mortgage unchanged, in `src/clutch-web/src/features/mortgages/AmortizationScheduleAccount.test.tsx`, `BurnDownChart.test.tsx` (SC-001, SC-005)
- [X] T019 [US1] `rateChanges` prop on `AmortizationSchedule.tsx`, `BurnDownChart.tsx`, passed from `LoanPayoffTimeline.tsx` in `src/clutch-web/src/features/mortgages/` (FR-005)
- [X] T020 [P] [US1] Timing test at 1,560 periods in `src/clutch-web/src/features/mortgages/AmortizationScheduleAccount.test.tsx` (SC-004)

**Checkpoint**: T001, T003, T006, T007, T011-T014, T016, T018, T020 pass.

---

## Phase 3: Completion Gates

- [X] T021 Add `payments` to mocks and update forecast values in `src/clutch-web/e2e/style-guide.spec.ts`, `e2e/mortgages.spec.ts`; note snapshot changes in `validation.md` (WEB-001)
- [X] T022 Reword the forecast pointer (median payment and interest) in `.specify/docs/code-index.md`
- [X] T023 Independent query review of the changed Transactions read in `PeriodBalanceService.cs`; record in `specs/042-interest-aware-forecast/validation.md` (DOT-002, `clutch-data-access`)
- [X] T024 Independent security and dependency review of the full diff; record in `specs/042-interest-aware-forecast/validation.md` (SEC-001, SEC-003, SEC-004, `clutch-security-review`)
- [X] T025 Validate every UI compliance checklist item in both themes (expected unchanged from 027); record in `specs/042-interest-aware-forecast/validation.md` (WEB-001, `clutch-ui-style`)
- [X] T026 Run `quickstart.md` commands; record in `specs/042-interest-aware-forecast/validation.md` (ENG-001, DOT-001, OPS-001, Performance & Observability)

---

## Dependencies & Execution Order

- Foundational → US1 → Completion Gates.
- T002 before T015; T004 before T005, T017; T008 before T009 before T010; T015 before T017 before T019; T010 and T019 before T021.

## Parallel Opportunities

- Foundational: T001, T003
- US1: T006, T007, T011, T012, T013, T014, T016, T018, T020 (server tasks T006-T010 run alongside browser tasks T011-T015)

## Implementation Strategy

MVP = User Story 1 (the only story). Server payment totals and the browser forecast can be built in parallel; wire them together in T017-T019.

## Phase 4: Convergence

- [X] T027 Keep the Forecast Balance line, area, rings and hover label inside the Burndown plot when a later rate rise takes the forecast above the axis maximum, by including forecast values in the balance axis range in `src/clutch-web/src/features/mortgages/BurnDownChart.tsx`, with a failing test first in `BurnDownChart.test.tsx`, per US1/AC6 (027 FR-009 and chart edge case) (partial)
- [X] T028 Show the Forecast Balance in the schedule table when the Details and interest rate changes are valid but the Opening Balance is not, by supplying the rate changes independently of the Bank Schedule's calculation inputs (replacing the plan's `calculation?.rateChanges` source for the table) in `src/clutch-web/src/features/mortgages/loanDraft.ts`, `LoanDetailsForm.tsx`, `MortgagesPage.tsx` and `LoanPayoffTimeline.tsx`, with a failing page test first in `MortgagesPage.test.tsx`, per US1/AC6 (027 FR-007a) (contradicts)
