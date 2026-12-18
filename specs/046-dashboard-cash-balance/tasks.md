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
- [X] T012 Add `chartAxis.ts` and `CashAtBankBalanceChart.tsx` to the Dashboard pointers in `.specify/docs/code-index.md`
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
- [X] T020 Run affected tests, quality gates, security review and UI checklist; record in `specs/046-dashboard-cash-balance/validation.md` (ENG-001, SEC-003, WEB-001)

---

## Phase 6: Convergence

- [X] T021 CRITICAL: Run the real-API journeys (`playwright.integration.config.ts`, port 7180 free) and the style-guide states of the other screens whose route from the landing page changed, fix failures, and record them with a per-item UI checklist result in `specs/046-dashboard-cash-balance/validation.md`, completing T020 per Constitution ENG-001, WEB-001 (partial)
- [X] T022 Mark the superseded "page after sign-in stays Accounts" rule in `specs/045-dashboard-cash-delta/contracts/dashboard-ui.md`, which `specs/046-dashboard-cash-balance/contracts/dashboard-ui.md` still cites as unchanged, and add the FR-009 to FR-011 behaviour to the 046 contract and `quickstart.md` per FR-009, FR-010, FR-011 (contradicts)
- [X] T023 Confirm with the user that Back from an Assets page may return to Dashboard (`openAssets` and the popstate handler in `src/clutch-web/src/App.tsx`); record it in the spec with a Dashboard to Assets to Back test, or restore the earlier behaviour per FR-010 (unrequested)
- [X] T024 Add `usePlotHeight.ts` to the Dashboard pointers in `.specify/docs/code-index.md` per plan: FR-011 sizing (partial)
- [X] T025 Update the Constitution Check statuses still marked Pending in `specs/046-dashboard-cash-balance/plan.md` from the recorded evidence, after T021 per plan: Constitution Check (partial)

---

## Phase 7: Card Order

- [X] T026 Component and browser tests, then put the line card with the totals boxes above the delta card in `src/clutch-web/src/features/dashboard/DashboardPage.tsx`; run the Dashboard checks and record in `validation.md` (FR-001, FR-007, ENG-001, WEB-001)
- [X] T027 Component and browser tests, then remove the delta chart's hover panel in `src/clutch-web/src/features/dashboard/CashAtBankDeltaChart.tsx` (FR-012)

---

## Phase 8: Convergence

- [X] T028 Bring the 046 spec, plan and contract and the superseded 045 rules in line with the card order, moved totals boxes and removed delta hover panel per FR-001, FR-012 (contradicts)
- [X] T029 CRITICAL: Run the real-API journeys after the Phase 7 changes and record the result per Constitution ENG-001 (missing)

---

## Phase 9: Remove Unused Response Data

- [X] T030 Endpoint, unit, schema and browser-mock tests for a response without account data (FR-013, ENG-001)
- [X] T031 Remove the account data from `src/Clutch.API/Domain/Dashboard/CashAtBankDelta.cs`, `Application/Dashboard/CashAtBankDeltaService.cs` and `src/clutch-web/src/lib/api/schemas.ts`; mark the superseded 045 contract and data model (needs T030) (FR-013)
- [X] T032 Run affected tests and gates, query review and security review; record in `specs/046-dashboard-cash-balance/validation.md` (ENG-001, DOT-001, DOT-002, SEC-001, SEC-003)

---

## Phase 10: Convergence

- [X] T033 CRITICAL: Run the .NET dependency vulnerability scan (`dotnet list <solution> package --vulnerable --include-transitive`) for the C# changes of Phases 5 and 9 and record the result in `specs/046-dashboard-cash-balance/validation.md` per Constitution SEC-001 (missing)
- [X] T034 Add a failing test in `src/clutch-web/src/App.test.tsx`, then show Dashboard (or the page the URL names) after signing in again following an expired session; only Sign Out resets the page today in `src/clutch-web/src/App.tsx` per FR-010 (partial)
- [X] T035 Correct the "Two currencies" row of `specs/046-dashboard-cash-balance/quickstart.md`, which still says delta then line card, to line card directly above delta card per FR-007 (contradicts)
