---

description: "Dashboard Cash At Bank Delta task list"
---

# Tasks: Dashboard Cash At Bank Delta

**Input**: `specs/045-dashboard-cash-delta/` (plan.md, spec.md, data-model.md, contracts/, research.md, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.
- C# paths start with `src/Clutch.API/` or `tests/Clutch.API.Tests/`; web paths start with `src/clutch-web/`.

## Phase 1: Foundational (blocks all stories)

- [X] T001 [P] Add `DashboardMetrics` (meter `Clutch.API.Dashboard`, read outcome and duration) following `MortgageMetrics.cs`, in `src/Clutch.API/Application/Dashboard/DashboardMetrics.cs`
- [X] T002 [P] Unit tests for the meter's instruments and tags following `MortgageMetricsTests.cs` in `tests/Clutch.API.Tests/Unit/Dashboard/DashboardMetricsTests.cs`
- [X] T003 [P] Response schema per contracts/cash-at-bank-delta-api.md, with parse tests, in `src/clutch-web/src/lib/api/schemas.ts` and `schemas.test.ts`
- [X] T004 Register the meter in `src/Clutch.API/Program.cs` (needs T001)

**Checkpoint**: `dotnet build`, lint, typecheck and fast tests pass.

---

## Phase 2: User Story 1 - See Monthly Change In Cash At Bank (Priority: P1) 🎯 MVP

**Goal**: Dashboard nav item and per-month delta bars from transaction balances | **Independent Test**: spec US1 Independent Test

- [X] T005 [P] [US1] Hand-calculated unit tests for US1 scenarios and calculation Edge Cases in `tests/Clutch.API.Tests/Unit/Dashboard/CashAtBankDeltaTests.cs` (FR-002, FR-003, FR-005, FR-006, FR-007, SC-002)
- [X] T006 [P] [US1] Unit tests for `asOf` validation per research.md R1 (missing, malformed, outside window) in `tests/Clutch.API.Tests/Unit/Dashboard/CashAtBankDeltaRequestTests.cs` (SEC-004)
- [X] T007 [P] [US1] SqlServer tests: contract 200/400/401, owner scoping, data after `asOf` ignored, in `tests/Clutch.API.Tests/Integration/Dashboard/CashAtBankDeltaEndpointTests.cs` (FR-003, FR-010, SEC-001)
- [X] T008 [P] [US1] Logging test: read and rejection logged without amounts, in `tests/Clutch.API.Tests/Integration/Dashboard/CashAtBankDeltaLoggingTests.cs` (OPS-001, SEC-003)
- [X] T009 [P] [US1] App test: "Dashboard" nav item directly above "Accounts", opens the page, sign-in landing stays Accounts, in `src/clutch-web/src/App.test.tsx` (FR-001, SC-001)
- [X] T010 [P] [US1] Page tests for every state and card title in contracts/dashboard-ui.md in `src/clutch-web/src/features/dashboard/DashboardPage.test.tsx` (FR-002, FR-010, SC-004)
- [X] T011 [P] [US1] Chart tests for bars, zero line, signed labels, month labels and focusable bars per contracts/dashboard-ui.md in `src/clutch-web/src/features/dashboard/CashAtBankDeltaChart.test.tsx` (FR-002, FR-009)
- [X] T012 [US1] Pure calculation per data-model.md, transaction balances only, following `PeriodBalances.cs`, in `src/Clutch.API/Domain/Dashboard/CashAtBankDelta.cs` (FR-002, FR-003, FR-005, FR-006, FR-007, FR-010)
- [X] T013 [US1] Service: `asOf` check (R1), owned `AsNoTracking` reads, logs, metrics in `src/Clutch.API/Application/Dashboard/CashAtBankDeltaService.cs` (FR-003, FR-010, SEC-001, SEC-003, SEC-004)
- [X] T014 [US1] Authorised `GET /api/dashboard/cash-at-bank-delta` using `QueryValue`, following `AvailableBalanceEndpoints.cs`, in `src/Clutch.API/Api/Endpoints/DashboardEndpoints.cs`
- [X] T015 [US1] Register the service in `src/Clutch.API/Infrastructure/DependencyInjection.cs` and map endpoints in `src/Clutch.API/Program.cs`
- [X] T016 [US1] Query hook sending the browser's local date as `asOf` in `src/clutch-web/src/features/dashboard/api.ts`
- [X] T017 [US1] Chart per contracts/dashboard-ui.md (bars, zero line, guides, labels, tokens), following `BurnDownChart.tsx`, in `src/clutch-web/src/features/dashboard/CashAtBankDeltaChart.tsx` (FR-002, FR-009)
- [X] T018 [US1] Page with all four states and one card per currency in `src/clutch-web/src/features/dashboard/DashboardPage.tsx` (FR-002, FR-010, SC-004)
- [X] T019 [US1] Add the "Dashboard" `SideNavItem` with Lucide icon above Accounts and its route in `src/clutch-web/src/App.tsx` (FR-001, SC-001)

**Checkpoint**: T002, T003, T005–T011 pass; `Category=SqlServer` Dashboard tests pass.

---

## Phase 3: User Story 2 - Use Available Amount Over Balance (Priority: P2)

**Goal**: Available amounts take precedence; hover panel shows per-account values | **Independent Test**: spec US2 Independent Test

- [X] T020 [P] [US2] Hand-calculated unit tests for US2 scenarios 1–3 and the switch-over month in `tests/Clutch.API.Tests/Unit/Dashboard/CashAtBankDeltaTests.cs` (FR-004, FR-011, SC-002)
- [X] T021 [P] [US2] SqlServer test: owned available amounts and per-account values per contract in `tests/Clutch.API.Tests/Integration/Dashboard/CashAtBankDeltaEndpointTests.cs` (FR-004, FR-012)
- [X] T022 [P] [US2] Hover panel tests per contracts/dashboard-ui.md Hover Panel in `src/clutch-web/src/features/dashboard/CashAtBankDeltaChart.test.tsx` (FR-012)
- [X] T023 [US2] Add available-amount precedence and per-account month-end values to `src/Clutch.API/Domain/Dashboard/CashAtBankDelta.cs` (FR-004, FR-011, FR-012)
- [X] T024 [US2] Read owned available amounts with an `AsNoTracking` projection and return per-account values in `src/Clutch.API/Application/Dashboard/CashAtBankDeltaService.cs` (FR-004, FR-012)
- [X] T025 [US2] Hover panel per contracts/dashboard-ui.md Hover Panel in `src/clutch-web/src/features/dashboard/CashAtBankDeltaChart.tsx` (FR-012)

**Checkpoint**: T020, T021, T022 pass; US1 tests still pass.

---

## Phase 4: User Story 3 - Scroll Back Through History (Priority: P3)

**Goal**: 12 months in view, horizontal scroll for older | **Independent Test**: spec US3 Independent Test

- [X] T026 [P] [US3] Chart tests: 30 months scroll and open at the latest, ≤ 12 months no scroll bar, amount axis stays in view, in `src/clutch-web/src/features/dashboard/CashAtBankDeltaChart.test.tsx` (FR-008, SC-003)
- [X] T027 [US3] Bar width for 12 months at desktop width, scroll container opened at the latest month, fixed amount axis, in `src/clutch-web/src/features/dashboard/CashAtBankDeltaChart.tsx` (FR-008, SC-003)

**Checkpoint**: T026 passes; all dashboard component tests pass.

---

## Phase 5: Completion Gates

- [X] T028 Browser test: Dashboard nav item above Accounts in `src/clutch-web/e2e/navigation.spec.ts` (FR-001, WEB-001)
- [X] T029 Real-API journey: seeded balances and available amount, bars, hover and scroll, in `src/clutch-web/e2e/dashboard.spec.ts` (WEB-001, SC-002, SC-003)
- [X] T030 Dashboard loading, error, empty, chart and hover states in both themes with axe checks in `src/clutch-web/e2e/style-guide.spec.ts` (WEB-001)
- [X] T031 Update Dashboard pointers in `.specify/docs/code-index.md`
- [X] T032 Independent query review of the new account, transaction and available-amount reads; record in `specs/045-dashboard-cash-delta/validation.md` (DOT-002, `clutch-data-access`)
- [X] T033 Independent security review of the full diff; record in `specs/045-dashboard-cash-delta/validation.md` (SEC-001, SEC-003, SEC-004, OPS-001, `clutch-security-review`)
- [X] T034 Validate every UI compliance checklist item in both themes; record in `specs/045-dashboard-cash-delta/validation.md` (WEB-001, `clutch-ui-style`)
- [X] T035 Run `quickstart.md` and quality gates; record in `specs/045-dashboard-cash-delta/validation.md` (ENG-001, DOT-001, DOT-002, Perf & Observability, SC-004)

---

## Dependencies & Execution Order

- Foundational → US1 → US2 → US3 → Completion Gates.
- T012–T019 need T005–T011 written and failing; T013 needs T001; T016 needs T003; T019 needs T018.
- US2 extends US1 files: T023 needs T012, T024 needs T013, T025 needs T017.
- T027 needs T017; T029 needs every story.

## Parallel Opportunities

- Foundational: T001, T002, T003
- US1: T005, T006, T007, T008, T009, T010, T011
- US2: T020, T021, T022
- Gates: T028, T029, T030, T031

## Implementation Strategy

MVP = User Story 1. Deliver stories incrementally; each must pass its own tests before the next starts.

## Phase 6: Convergence

- [X] T036 Show each account in the hover panel as one line (description, available balance and balance, each "-" when none) instead of a three-row block, keeping both values identifiable, with component, journey and contracts/dashboard-ui.md updates and an axe check in both themes with enough accounts to make the panel scroll, in `src/clutch-web/src/features/dashboard/CashAtBankDeltaChart.tsx` per FR-012 (partial)
- [X] T037 Keep 12 months in view at desktop width (1024px and up) when any month's amount is large (for example +$100,000.00), which currently widens every month past a twelfth of the plot, and add a browser check with such amounts in `src/clutch-web/e2e/style-guide.spec.ts` per FR-008, SC-003 (partial)
- [X] T038 Show the load error with Retry when reloading fails while an earlier result is cached, instead of silently showing the old chart, with a component test, in `src/clutch-web/src/features/dashboard/DashboardPage.tsx` per Edge Case: Loading or load failure (partial)

## Phase 7: Newest First And Month Totals

- [X] T039 Tests for newest-first order opening at the left, and for the current and prior month totals, in `src/clutch-web/src/features/dashboard/*.test.tsx`, `e2e/dashboard.spec.ts` and `e2e/style-guide.spec.ts` (FR-008, FR-013)
- [X] T040 Draw months newest to oldest from the left in `src/clutch-web/src/features/dashboard/CashAtBankDeltaChart.tsx` (FR-008)
- [X] T041 Show current and prior month cash at bank in each card with `src/clutch-web/src/features/dashboard/MonthTotals.tsx` (FR-013)
- [X] T042 Run affected gates and UI checklist items; record in `specs/045-dashboard-cash-delta/validation.md` (ENG-001, WEB-001)

## Phase 8: Ended Months Only

- [X] T043 Leave the current month out of the calculation, chart and card total, with unit, integration, component and journey tests (FR-007, FR-013)
