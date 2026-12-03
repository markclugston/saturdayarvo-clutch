---

description: "Dashboard Cash At Bank Balance Chart task list"
---

# Tasks: Dashboard Cash At Bank Balance Chart

**Input**: `specs/046-dashboard-cash-balance/` (plan.md, spec.md, contracts/, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.
- All paths start with `src/clutch-web/`. No API shape or schema change; Phase 5 changes the calculation in `src/Clutch.API/`.

## Phase 1: Foundational (blocks all stories)

- [X] T001 [P] Unit tests for the shared amount axis (zero always included, negatives below), tick text, month width and signed amount in `src/clutch-web/src/features/dashboard/chartAxis.test.ts` (FR-008)
- [X] T002 Move the amount axis, tick text, month width and signed amount out of `CashAtBankDeltaChart.tsx` into `src/clutch-web/src/features/dashboard/chartAxis.ts`; delta chart behaviour unchanged (needs T001) (FR-008)

**Checkpoint**: lint, typecheck, `chartAxis.test.ts` and existing `CashAtBankDeltaChart.test.tsx` pass unchanged.

---

## Phase 2: User Story 1 - See Cash At Bank Over Time (Priority: P1) 🎯 MVP

**Goal**: A line card per currency below its delta card, one point per month at `total`, with hover and focus | **Independent Test**: spec US1 Independent Test

- [X] T003 [P] [US1] Chart tests per contracts/dashboard-ui.md and quickstart.md rows for US1 in `src/clutch-web/src/features/dashboard/CashAtBankBalanceChart.test.tsx` (FR-003, FR-004, FR-005, FR-008, SC-001)
- [X] T004 [P] [US1] Hover panel and accessible-name tests per contracts/dashboard-ui.md Hover Panel in `src/clutch-web/src/features/dashboard/CashAtBankBalanceChart.test.tsx` (FR-006, SC-003)
- [X] T005 [P] [US1] Page tests per contracts/dashboard-ui.md Cards in `src/clutch-web/src/features/dashboard/DashboardPage.test.tsx` (FR-001, FR-002, FR-007)
- [X] T006 [US1] Line chart and hover panel per contracts/dashboard-ui.md, using `chartAxis.ts`, in `src/clutch-web/src/features/dashboard/CashAtBankBalanceChart.tsx` (FR-003–FR-006, FR-008, SC-001, SC-003)
- [X] T007 [US1] Render the new card below each currency's delta card, retitle the delta card and add the new card's empty states in `src/clutch-web/src/features/dashboard/DashboardPage.tsx` (FR-001, FR-002, FR-007)

**Checkpoint**: T001, T003, T004, T005 pass; existing dashboard tests still pass.

---

## Phase 3: User Story 2 - Scroll Back Through History (Priority: P2)

**Goal**: Latest 12 months in view, older ones by horizontal scroll | **Independent Test**: spec US2 Independent Test

- [X] T008 [P] [US2] Scroll tests per spec US2 scenarios (30 and ≤ 12 months, fixed amount axis) in `src/clutch-web/src/features/dashboard/CashAtBankBalanceChart.test.tsx` (FR-005, SC-002)
- [X] T009 [US2] Shared month width, scroll container opened at the newest month and fixed amount axis in `src/clutch-web/src/features/dashboard/CashAtBankBalanceChart.tsx` (FR-005, SC-002)

**Checkpoint**: T008 passes; all dashboard component tests pass.

---

## Phase 4: Completion Gates

- [X] T010 Real-API journey: retitled delta card, line card values against seeded totals, hover and scroll, in `src/clutch-web/e2e/dashboard.spec.ts` (WEB-001, SC-001, SC-002, SC-003)
- [X] T011 Line card chart, hover, empty and large-amount states in both themes with axe checks in `src/clutch-web/e2e/style-guide.spec.ts` (WEB-001, SC-002)
- [X] T012 Add `chartAxis.ts` and `CashAtBankBalanceChart.tsx` to the Dashboard pointers in `docs/code-map.md`
- [X] T013 Independent security review of the full diff; record in `specs/046-dashboard-cash-balance/validation.md` (SEC-003, `clutch-security-review`)
- [X] T014 Validate every UI compliance checklist item in both themes; record in `specs/046-dashboard-cash-balance/validation.md` (WEB-001, `clutch-ui-style`)
- [X] T015 Run `quickstart.md` and frontend quality gates; record in `specs/046-dashboard-cash-balance/validation.md` (ENG-001, Perf & Observability)

---

## Dependencies & Execution Order

- Foundational → US1 → US2 → Completion Gates.
- T002 needs T001; T006 needs T002 and T003–T004 failing; T007 needs T005 failing and T006.
- T009 extends T006's file; T010 and T011 need every story.

## Parallel Opportunities

- US1: T003, T004, T005 (T003 and T004 share a file: write them in one pass or sequentially)
- US2: T008 alongside T007
- Gates: T010, T011, T012

## Implementation Strategy

MVP = User Story 1. Deliver stories incrementally; each must pass its own tests before the next starts.

---

## Phase 5: Negative Balances, Landing Page And Fit

- [X] T016 Unit and endpoint tests for a negative balance with and without an available amount in `tests/Clutch.API.Tests/Unit/Dashboard/CashAtBankDeltaTests.cs` and `Integration/Dashboard/CashAtBankDeltaEndpointTests.cs` (FR-009)
- [X] T017 Count a negative balance as zero in `src/Clutch.API/Domain/Dashboard/CashAtBankDelta.cs` and mark the superseded 045 rule (needs T016) (FR-009)
- [X] T018 Component and browser tests for Dashboard as the landing page, then `src/clutch-web/src/App.tsx` (FR-010)
- [X] T019 Browser test for no vertical scroll at a 1920×1080 Chrome viewport, then size the charts and totals in `src/clutch-web/src/features/dashboard/` (FR-011)
- [ ] T020 Run affected tests, quality gates, security review and UI checklist; record in `specs/046-dashboard-cash-balance/validation.md` (ENG-001, SEC-003, WEB-001)
