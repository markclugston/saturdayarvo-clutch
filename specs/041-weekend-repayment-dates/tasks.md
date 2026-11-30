---

description: "Weekend Repayment Dates task list"
---

# Tasks: Weekend Repayment Dates

**Input**: `specs/041-weekend-repayment-dates/` (plan.md, spec.md, contracts/, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

## Phase 1: Foundational (blocks all stories)

- [X] T001 [P] Unit tests for `RepaymentDate` per contract (weekends, frequencies, month-end clamp, nulls) in `tests/Clutch.API.Tests/Unit/Mortgages/RepaymentDatesTests.cs` (FR-001, FR-002, FR-006)
- [X] T002 [P] Unit tests for `repaymentDate` using the same samples as T001 in `src/clutch-web/src/features/mortgages/repaymentDates.test.ts` (FR-001, FR-002, FR-006)
- [X] T003 Add `RepaymentDate` per contract to `src/Clutch.API/Domain/Mortgages/RepaymentDates.cs`; `FinalRepaymentDate` unchanged (FR-001, FR-002)
- [X] T004 [P] Add `repaymentDate` per contract to `src/clutch-web/src/features/mortgages/repaymentDates.ts`; `finalRepaymentDate` unchanged (FR-001, FR-002)

**Checkpoint**: T001 and T002 pass; both copies give the same date for every sample.

---

## Phase 2: User Story 1 - Repayment dates fall on business days (Priority: P1) 🎯 MVP

**Goal**: Schedule dates and Actual Balance periods use the moved date | **Independent Test**: spec US1 Independent Test

- [X] T005 [P] [US1] Unit tests: moved period bounds, US1 scenario 2, monthly fallback unchanged, in `tests/Clutch.API.Tests/Unit/Mortgages/PeriodBalancesTests.cs` (FR-004, SC-001)
- [X] T006 [P] [US1] Component tests: Date column, US1 scenarios 1, 3-5, no weekend row in any frequency, in `src/clutch-web/src/features/mortgages/AmortizationSchedule.test.tsx` (FR-003, FR-006, SC-002, SC-003)
- [X] T007 [P] [US1] Component test: Actual Balance for the US1 account in `src/clutch-web/src/features/mortgages/AmortizationScheduleAccount.test.tsx` (FR-004, SC-001)
- [X] T008 [P] [US1] Unit tests: Bank Schedule period dates are moved dates in `src/clutch-web/src/features/mortgages/scheduleCalculation.test.ts` (FR-003, FR-005)
- [X] T009 [US1] Use `RepaymentDate` in `PeriodBalances.MortgagePeriods`; keep `MonthlyPeriods` on `FinalRepaymentDate`, in `src/Clutch.API/Domain/Mortgages/PeriodBalances.cs` (FR-004)
- [X] T010 [US1] Use `repaymentDate` for period dates in `src/clutch-web/src/features/mortgages/scheduleCalculation.ts` (FR-003, FR-005)
- [X] T011 [US1] Use `repaymentDate` in `periodDate` in `src/clutch-web/src/features/mortgages/AmortizationSchedule.tsx` (FR-003)
- [X] T012 [P] [US1] Rate change range tests: moved final date accepted, the day after refused, message per contract, in `tests/Clutch.API.Tests/Unit/Mortgages/MortgageValidatorTests.cs` (FR-007)
- [X] T013 [P] [US1] Same range and message tests for the loan form in `src/clutch-web/src/features/mortgages/loanDraft.test.ts` (FR-007)
- [X] T014 [US1] Use `RepaymentDate` for the rate change range and message only; keep the 31 Dec 9999 check, in `src/Clutch.API/Domain/Mortgages/MortgageValidator.cs` (FR-007)
- [X] T015 [US1] Use `repaymentDate` for the rate change range and message only; keep the 31 Dec 9999 check, in `src/clutch-web/src/features/mortgages/loanDraft.ts` (FR-007)

**Checkpoint**: T005-T008, T012, T013 pass; `PeriodBalanceService.cs` duration check is unchanged.

---

## Phase 3: User Story 2 - Every view of the schedule agrees (Priority: P2)

**Goal**: Burndown chart and Forecast Balance use the moved dates | **Independent Test**: spec US2 Independent Test

- [X] T016 [P] [US2] Component test: Actual Balance points at moved dates match the table, no 29 Dec 2026 point, in `src/clutch-web/src/features/mortgages/BurnDownChart.test.tsx` (FR-005, SC-004)
- [X] T017 [P] [US2] Unit tests: actual and forecast balances placed at moved dates in `src/clutch-web/src/features/mortgages/actualBalances.test.ts` and `forecastBalances.test.ts` (FR-005)
- [X] T018 [US2] Fix any view in `src/clutch-web/src/features/mortgages/` still placing values at an unmoved date, found by T016-T017 (FR-005, SC-004)

**Checkpoint**: T016 and T017 pass.

---

## Phase 4: Completion Gates

- [X] T019 Run the style-guide mortgage tests in `src/clutch-web/e2e/style-guide.spec.ts`; update snapshots only where dates moved, and record why in `validation.md` (WEB-001)
- [X] T020 Independent security and dependency review of the full diff; record in `validation.md` (SEC-001, SEC-004, `clutch-security-review`)
- [X] T021 Validate every UI compliance checklist item in both themes, and 500 ms feedback; record in `validation.md` (WEB-001, Performance & Observability, `clutch-ui-style`)
- [X] T022 Run the commands in `quickstart.md` and record results in `validation.md` (ENG-001, DOT-001)

---

## Dependencies & Execution Order

- Foundational → US1 → US2 → Completion Gates.
- T003 before T009, T014; T004 before T010, T011, T015. T010 before T016-T018.

## Parallel Opportunities

- Foundational: T001, T002, T004
- US1: T005, T006, T007, T008, T012, T013
- US2: T016, T017

## Implementation Strategy

MVP = User Story 1. Deliver stories incrementally; each must pass its own tests before the next starts.

---

## Phase 5: Convergence

- [X] T023 Add unit tests for the missing-day roll using every sample in `contracts/repayment-date.md`, in `tests/Clutch.API.Tests/Unit/Mortgages/RepaymentDatesTests.cs` and `src/clutch-web/src/features/mortgages/repaymentDates.test.ts`; update tests that expected a clamped month-end date, per FR-008 (missing)
- [X] T024 Roll a monthly disbursal day missing from the month to the 1st of the next month before the weekend move in `RepaymentDate`, keeping `FinalRepaymentDate` clamped, in `src/Clutch.API/Domain/Mortgages/RepaymentDates.cs` and `src/clutch-web/src/features/mortgages/repaymentDates.ts` per FR-008, FR-001 (missing)
- [X] T025 Add component tests that the February 2025 row shows 3 Mar 2025 and the next row 31 Mar 2025 (disbursed 29 Nov 2023), and that a 31st disbursal shows 1 May 2025 for April, in `src/clutch-web/src/features/mortgages/AmortizationSchedule.test.tsx` per US1/AC6, US1/AC7, SC-005 (missing)
- [X] T026 Add a unit test that the February 2025 period ends on 3 Mar 2025 and the next starts on 4 Mar 2025, and that `MonthlyPeriods` still clamps, in `tests/Clutch.API.Tests/Unit/Mortgages/PeriodBalancesTests.cs` per FR-004, FR-008 (missing)
- [X] T027 Add rate change range tests where the final date is rolled (e.g. a final calculated date of Wed 30 Apr 2025 for a 31st disbursal accepts 1 May 2025 and the message ends on 1 May 2025), in `tests/Clutch.API.Tests/Unit/Mortgages/MortgageValidatorTests.cs` and `src/clutch-web/src/features/mortgages/loanDraft.test.ts` per FR-007, FR-008 (missing)
- [X] T028 Rerun the style-guide mortgage tests and `e2e/mortgages.spec.ts`; update snapshots and assertions only where a rolled date shows, and record the rerun, the spec clarification and the results in `specs/041-weekend-repayment-dates/validation.md` per WEB-001, ENG-001 (partial)
