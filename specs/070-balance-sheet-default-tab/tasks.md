---

description: "Tasks for 070 Balance Sheet as the first and default Dashboard tab"
---

# Tasks: Balance Sheet As The First And Default Dashboard Tab

**Input**: `specs/070-balance-sheet-default-tab/` (plan.md, spec.md, contracts/dashboard-ui.md, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.
- Paths are relative to `src/clutch-web/`.

No Setup or Foundational phase: no packages, schema or shared types change.

---

## Phase 1: User Story 1 - Land on the Balance Sheet (Priority: P1) 🎯 MVP

**Goal**: Balance Sheet leads the Dashboard tab strip and every Dashboard reset lands on it. | **Independent Test**: Sign in; the strip reads Balance Sheet, Cash at Bank, Properties, Mortgages and Balance Sheet is current and shown.

### Tests (write first, confirm they fail)

- [X] T001 [P] [US1] Update `src/features/dashboard/DashboardTabs.test.tsx`: strip order and first-focused tab per contracts/dashboard-ui.md tab strip; `DEFAULT_DASHBOARD_TAB` is `balance-sheet` (FR-001, SC-002)
- [X] T002 [P] [US1] Update `src/features/dashboard/DashboardPage.test.tsx`: Harness default uses `DEFAULT_DASHBOARD_TAB`; "opens on" test expects Balance Sheet; other tab switches unchanged (FR-002, FR-004, SC-003)
- [X] T003 [P] [US1] Update `src/App.test.tsx`: first load, Dashboard navigation reset and sign-in reset (around line 934) show Balance Sheet current and its page; tab list order per FR-001 (FR-002, FR-003, SC-001)

### Implementation

- [X] T004 [US1] Reorder `TABS` and export `DEFAULT_DASHBOARD_TAB` in `src/features/dashboard/DashboardTabs.tsx` per contracts/dashboard-ui.md; labels and icons unchanged (FR-001, FR-004)
- [X] T005 [US1] Replace the three `'cash-at-bank'` defaults (initial state, sign-in reset, Dashboard navigation) with `DEFAULT_DASHBOARD_TAB` in `src/App.tsx` (FR-002, FR-003)

### Browser tests

- [X] T006 [P] [US1] Update `e2e/navigation.spec.ts`: strip order and keyboard step from Balance Sheet; mock `/api/balance-sheet` if landing now needs it (FR-001, SC-002)
- [X] T007 [P] [US1] Update `e2e/dashboard.spec.ts` (integration): "opens on" test expects Balance Sheet; tests asserting Cash at Bank content choose its tab first (FR-002, FR-004, SC-001)
- [X] T008 [P] [US1] Update `e2e/dashboard-fit.spec.ts` to choose the Cash at Bank tab before measuring; fit result unchanged (FR-004)
- [X] T009 [P] [US1] Update `e2e/style-guide.spec.ts` checks expecting Cash at Bank current to choose it first; add a 320 px check that Balance Sheet is visible at the strip start (SC-002)
- [X] T010 [P] [US1] Run `e2e/balance-sheet.spec.ts` and adjust only if it relied on navigating away from a Cash at Bank landing (FR-004)

**Checkpoint**: vitest and Playwright commands in quickstart.md pass; `git grep -n "'cash-at-bank'" -- src/clutch-web/src/App.tsx` returns nothing.

---

## Phase 2: Completion Gates

- [X] T011 Browser test for the critical journey: sign in lands on Balance Sheet in `e2e/dashboard.spec.ts` and `e2e/navigation.spec.ts` pass (WEB-001, ENG-001)
- [X] T012 Validate every item in `clutch-ui-style/references/compliance-checklist.md` in both themes (§3 Navigation, §9 Accessibility); record each result in `specs/070-balance-sheet-default-tab/validation.md` (WEB-001)
- [X] T013 Review performance and observability: landing shows the Balance Sheet loading state within 500 ms, no extra request on landing (Perf & Observability)
- [X] T014 Confirm the diff changes only order and default per ARC-001 scope; no domain or server change (ARC-001)
- [X] T015 Run every quickstart.md command on the final code; record results in `validation.md`; rerun all after any later change (ENG-001, WEB-001)

---

## Dependencies & Execution Order

- US1 → Completion Gates.
- T004 and T005 follow T001–T003 (tests fail first). T005 needs T004 (`DEFAULT_DASHBOARD_TAB`).
- T006–T010 need T004 and T005. T015 runs last.

## Parallel Opportunities

- US1 tests: T001, T002, T003. Browser tests: T006, T007, T008, T009, T010.

## Implementation Strategy

MVP = User Story 1, the whole feature. Deliver in one increment; its tests and all gates must pass on the final code.

---

## Phase 3: Convergence

- [X] T016 [US1] In `src/App.test.tsx`, assert on first load (no navigation) that Balance Sheet is current and the Balance Sheet page is shown, and in the sign-in reset test (`/` case) that the Balance Sheet page is shown as well as current; then rerun the quickstart.md vitest command and update `validation.md` per US1/AC1, FR-002, FR-003, T003 (partial)
