---

description: "Task list for 067 Dashboard Tab Strip"
---

# Tasks: Dashboard Tab Strip

**Input**: `specs/067-dashboard-tab-strip/` (plan.md, spec.md, contracts/, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.

## Phase 1: Setup

None: no new package, config or project.

## Phase 2: Foundational (blocks all stories)

The tab value and strip are used by every story.

- [X] T001 [P] Component tests in `src/clutch-web/src/features/dashboard/DashboardTabs.test.tsx` per contracts/dashboard-tabs.md `DashboardTabs`: nav label, order, `aria-current`, keyboard reach, no `onSelect` for the current tab (FR-001, FR-007)
- [X] T002 Create `src/clutch-web/src/features/dashboard/DashboardTabs.tsx` exporting `DashboardTab` and `DashboardTabs` per contracts/dashboard-tabs.md, classes and scrolling as `MortgageTabs.tsx` (FR-001, FR-007, FR-011)

**Checkpoint**: `npx vitest run src/features/dashboard/DashboardTabs.test.tsx` passes.

---

## Phase 3: User Story 1 - Switch Between Dashboard Pages (Priority: P1) 🎯 MVP

**Goal**: Dashboard shows a tab strip under its heading and each tab shows its full page. | **Independent Test**: Open Dashboard, check Cash at Bank content, then choose Balance Sheet and Mortgages and check each page shows under the one Dashboard heading.

- [X] T003 [P] [US1] Shell tests in `src/clutch-web/src/features/dashboard/DashboardPage.test.tsx` per contracts/dashboard-tabs.md `DashboardPage`: strip under heading, Cash at Bank content and states unchanged, each tab's content, one `h1`, a tab error stays in that tab and clears on change (FR-001, FR-002, FR-003, FR-004, FR-010, SC-002)
- [X] T004 [P] [US1] Tests in `src/clutch-web/src/features/balance-sheet/BalanceSheetPage.test.tsx`: no `h1`, section labelled "Balance Sheet", "As of" first, row links and trend unchanged (FR-003, FR-010)
- [X] T005 [US1] Move today's Dashboard body unchanged from `src/clutch-web/src/features/dashboard/DashboardPage.tsx` into `src/clutch-web/src/features/dashboard/CashAtBankTab.tsx`, keeping `usePlotHeight` measurement (FR-002)
- [X] T006 [US1] Make `src/clutch-web/src/features/dashboard/DashboardPage.tsx` the shell per contracts/dashboard-tabs.md `DashboardPage`, with `PageErrorBoundary` keyed by tab (FR-001, FR-003, FR-004, FR-010)
- [X] T007 [P] [US1] Remove the page heading and label the root section per contracts/dashboard-tabs.md `BalanceSheetPage` in `src/clutch-web/src/features/balance-sheet/BalanceSheetPage.tsx` (FR-010)
- [X] T008 [US1] Confirm `src/clutch-web/src/features/mortgages/MortgagesPage.test.tsx` passes unchanged with the page rendered inside the shell; the mortgage strip keeps `aria-label="Mortgages"` (FR-004)

**Checkpoint**: `npx vitest run src/features/dashboard src/features/balance-sheet src/features/mortgages` passes.

---

## Phase 4: User Story 2 - Shorter Left Navigation (Priority: P1)

**Goal**: The left navigation lists only Dashboard, Accounts, Assets, Categories. | **Independent Test**: Sign in and check both navigation states list exactly those four, with Dashboard current on every Dashboard tab.

- [X] T009 [P] [US2] Tests in `src/clutch-web/src/App.test.tsx`: navigation lists exactly four items in order collapsed and expanded, Dashboard current on every tab; move existing tests using the Balance Sheet or Mortgages nav items to the Dashboard tabs (FR-005, FR-006, FR-009, SC-001, SC-003)
- [X] T010 [P] [US2] Update `src/clutch-web/src/App.errorBoundary.test.tsx` to reach Mortgages through the Dashboard tab; page error boundary behaviour unchanged (FR-004, SC-003)
- [X] T011 [US2] Replace `showBalanceSheet`/`showMortgages` with `dashboardTab`, drop the two navigation items and pass the shell props per contracts/dashboard-tabs.md `App.tsx` state in `src/clutch-web/src/App.tsx` (FR-005, FR-006, FR-008)

**Checkpoint**: `npx vitest run src/App.test.tsx src/App.errorBoundary.test.tsx` passes.

---

## Phase 5: User Story 3 - Leaving And Returning Keeps The Right Tab (Priority: P2)

**Goal**: Back, unsaved-changes and Dashboard navigation land on the expected tab. | **Independent Test**: Asset row then Back shows the Balance Sheet tab; mortgage edits prompt on tab change; Dashboard in navigation shows Cash at Bank.

- [X] T012 [P] [US3] Tests in `src/clutch-web/src/App.test.tsx`: tab change runs the unsaved-changes check, Dashboard in navigation resets to Cash at Bank, sign-out resets to Cash at Bank, `openAssets` keeps the tab (FR-006, FR-008, FR-009)
- [X] T013 [US3] Make the T012 tests pass in `src/clutch-web/src/App.tsx`: wrap tab selection in `useUnsavedChanges().run`, reset `dashboardTab` on `onDashboard` and sign-out, `pageKey` `dashboard` per contracts/dashboard-tabs.md (FR-006, FR-008, FR-009)

**Checkpoint**: `npx vitest run src/App.test.tsx src/features/dashboard` passes.

---

## Phase 6: Completion Gates

- [X] T014 [P] Browser tests in `src/clutch-web/e2e/navigation.spec.ts`: four navigation items, tab strip order and keyboard, Dashboard current, asset row then Back shows Balance Sheet tab (WEB-001, FR-001, FR-005, FR-006, FR-007, FR-009, SC-001, SC-002)
- [X] T015 [P] Browser tests in `src/clutch-web/e2e/dashboard.spec.ts`: Dashboard opens on Cash at Bank with existing cards and states (WEB-001, FR-002, SC-003)
- [X] T016 [P] Reach Balance Sheet through the Dashboard tab in `src/clutch-web/e2e/balance-sheet.spec.ts`; existing assertions pass, account row opens account (WEB-001, FR-003, FR-009, SC-003)
- [X] T017 [P] Reach Mortgages through the Dashboard tab in `src/clutch-web/e2e/mortgages.spec.ts`; add unsaved-edits prompt on Dashboard tab change (WEB-001, FR-004, FR-008, SC-003)
- [X] T018 [P] Reach Mortgages through the Dashboard tab in `src/clutch-web/e2e/error-boundary.spec.ts`; error stays in the tab (WEB-001, FR-004, SC-003)
- [X] T019 Add Dashboard tab strip states (each tab current, focus) in both themes at 320 px and desktop, and update navigation snapshots, in `src/clutch-web/e2e/style-guide.spec.ts` (WEB-001, FR-011, SC-004, `clutch-ui-style` §5, §9)
- [ ] T020 Independent OWASP review of the full diff by a separate reviewer (SEC-003, `clutch-security-review`); record in `specs/067-dashboard-tab-strip/validation.md`
- [X] T021 Validate every UI compliance checklist item in both themes; record each result in `specs/067-dashboard-tab-strip/validation.md` (WEB-001, FR-011, SC-004, `clutch-ui-style`)
- [X] T022 Run completion quality gates (quickstart.md commands only) and record results in `specs/067-dashboard-tab-strip/validation.md` (ENG-001, ARC-001, test cadence in `clutch-frontend`)

---

## Dependencies & Execution Order

- Setup → Foundational → US1 → US2 → US3 → Completion Gates.
- T002 needs T001; T005, T006 need T002; T006 needs T005 and T003; T007 needs T004.
- T011 needs T006 (shell props); T013 follows T011 (same file).
- T014–T019 need T013 and T007.

## Parallel Opportunities

- Foundational: T001 first, then T002.
- US1: T003, T004; T007 alongside T005/T006.
- US2: T009, T010.
- Gates: T014–T018 (different files).

## Implementation Strategy

MVP = Foundational + US1 + US2 (both P1: the tabs and the shorter navigation land together, since Balance Sheet and Mortgages must stay reachable). US3 then hardens Back, unsaved-changes and reset behaviour. Each phase must pass its own tests before the next starts.

## Phase 7: Convergence

- [ ] T023 CRITICAL: Have a separate reviewer (not the implementing agent) carry out the independent OWASP Top 10 and dependency review of the full diff and record it in `specs/067-dashboard-tab-strip/validation.md`; T020 currently records a self-review only per Constitution SEC-001, SEC-003 (missing)
- [ ] T024 Add Dashboard tab strip states at 320 px (each tab current, focus, strip scrolls within itself with no page sideways scroll) in both themes in `src/clutch-web/e2e/style-guide.spec.ts`; the `dashboard-tabs-*` states cover only 1024 and 1440 per SC-004, FR-011, Edge Cases: narrow screen (partial)
- [ ] T025 Run `src/clutch-web/e2e/dashboard.spec.ts` with `playwright.integration.config.ts` against the real API and record the result in `specs/067-dashboard-tab-strip/validation.md`; it is recorded as NOT RUN per Constitution ENG-001, SC-003 (partial)
- [ ] T026 Reconcile the visually hidden (`sr-only`) Dashboard heading in `src/clutch-web/src/features/dashboard/DashboardPage.tsx` with US1/AC1 and FR-001 ("the Dashboard heading shows" with the strip directly under it): either get the user's confirmation and amend the spec through `/speckit-specify`, or make the heading visible again per US1/AC1, FR-001 (contradicts)
- [ ] T027 Confirm and record the user's request for per-tab icons in `src/clutch-web/src/features/dashboard/DashboardTabs.tsx` in the spec or plan, or remove them, since neither spec, plan nor contracts call for icons per ARC-001 (unrequested)
