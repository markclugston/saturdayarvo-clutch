---

description: "Task list for Budget Review & Manual Transaction Allocation"
---

# Tasks: Budget Review & Manual Transaction Allocation

**Input**: `specs/071-budget-review-allocation/` (plan.md, spec.md, data-model.md, contracts/api.md, contracts/ui.md, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.
- Paths and patterns follow the nearest existing sibling file (`.specify/docs/code-index.md`); plan.md
  Structure Decision names the siblings.

## Phase 1: Setup

- [X] T001 Add coverage map entries for `Domain/Budget`, `Application/Budget`, `Api/Endpoints/BudgetReviewEndpoints.cs`, `features/budget` and `e2e/budget-review.spec.ts` in `scripts/affected-tests.json` (ENG-001)

## Phase 2: Foundational (blocks all stories)

- [X] T002 [P] Migration test: nullable `Transactions.CategoryNodeId` set-null on node delete (FR-019), `CategoryBudgets` checks, unique index, cascade, per data-model.md in `tests/Clutch.API.Tests/Integration/Persistence/BudgetReviewAllocationMigrationTests.cs`
- [X] T003 [P] Unit tests for `BudgetMonth` parse/format and month bounds per data-model.md Budget Month in `tests/Clutch.API.Tests/Unit/Budget/BudgetMonthTests.cs`
- [X] T004 [P] Unit tests for `MonthlyCategoryTotals` own/rolled-up totals at every depth and Unallocated (FR-005, FR-012, SC-005) in `tests/Clutch.API.Tests/Unit/Budget/MonthlyCategoryTotalsTests.cs`
- [X] T005 Add `CategoryNodeId` and `Allocate(Guid?)` per data-model.md Transaction in `src/Clutch.API/Domain/Transactions/Transaction.cs` (FR-018)
- [X] T006 [P] Create `CategoryBudget` entity per data-model.md Category Budget in `src/Clutch.API/Domain/Budget/CategoryBudget.cs` (FR-024: no currency)
- [X] T007 [P] Implement `BudgetMonth` in `src/Clutch.API/Domain/Budget/BudgetMonth.cs` so T003 passes (FR-001)
- [X] T008 [P] Implement `MonthlyCategoryTotals` in `src/Clutch.API/Domain/Budget/MonthlyCategoryTotals.cs` so T004 passes (FR-005, FR-012)
- [X] T009 Map `Transaction.CategoryNodeId` and `CategoryBudget` per data-model.md in `src/Clutch.API/Infrastructure/Persistence/AppDbContext.cs`
- [X] T010 Generate `BudgetReviewAllocation` migration (quickstart.md) in `src/Clutch.API/Infrastructure/Persistence/Migrations/`; check SQL and `Down`; T002 passes (OPS-001)
- [X] T011 [P] Add `BudgetReviewMetrics` (allocate and budget outcome counter, duration histogram, descriptions) in `src/Clutch.API/Application/Budget/BudgetReviewMetrics.cs` and register in `src/Clutch.API/Application/TelemetryMeters.cs`
- [X] T012 Create `BudgetReviewEndpoints` group `/api/budget-review` (auth, tag `Budget`) and register services in `src/Clutch.API/Api/Endpoints/BudgetReviewEndpoints.cs` and `src/Clutch.API/Program.cs` (FR-021)

**Checkpoint**: build + fast tests pass; `MetricDescriptionTests` passes.

---

## Phase 3: User Story 1 - Review A Month's Category Totals (Priority: P1) 🎯 MVP

**Goal**: Budget page with month selector and per-category totals | **Independent Test**: spec US1 Independent Test.

- [X] T013 [P] [US1] Integration tests for GET `/api/budget-review` per contracts/api.md: outgoing only, all accounts, zero-total nodes, month filter, invalid month 400, owner-only (FR-004, FR-006, FR-021, FR-024) in `tests/Clutch.API.Tests/Integration/Budget/BudgetReviewSummaryTests.cs`
- [X] T014 [P] [US1] Component tests for `MonthSelector` (last complete month default and limit, previous/next) in `src/clutch-web/src/features/budget/MonthSelector.test.tsx` (FR-001, FR-002, FR-003)
- [X] T015 [P] [US1] Unit tests for overview rows from the summary in `src/clutch-web/src/features/budget/budgetTree.test.ts` (FR-004, SC-005)
- [X] T016 [P] [US1] Component tests for `CategoryOverviewCard` and `BudgetPage` month change refetch with no stale figures in `src/clutch-web/src/features/budget/BudgetPage.test.tsx` (FR-002, SC-006)
- [X] T017 [P] [US1] Test Budget nav item placement and `current` state in `src/clutch-web/src/App.test.tsx` (FR-000)
- [X] T018 [US1] Implement month summary read in `src/Clutch.API/Application/Budget/BudgetReviewService.cs` so T013 passes (FR-004, FR-005, FR-006, FR-019, FR-024)
- [X] T019 [US1] Map GET `/api/budget-review` with `QueryValue` month validation in `src/Clutch.API/Api/Endpoints/BudgetReviewEndpoints.cs` (SEC-004)
- [X] T020 [P] [US1] Add month summary schema per contracts/api.md in `src/clutch-web/src/lib/api/schemas.ts`
- [X] T021 [US1] Add `budgetReviewQueryKey` and summary fetch in `src/clutch-web/src/features/budget/api.ts`
- [X] T022 [P] [US1] Implement overview rows in `src/clutch-web/src/features/budget/budgetTree.ts`
- [X] T023 [P] [US1] Implement `MonthSelector` per contracts/ui.md Page in `src/clutch-web/src/features/budget/MonthSelector.tsx`
- [X] T024 [US1] Implement `CategoryOverviewCard` per contracts/ui.md (approved whole-row difference, $ only per FR-024) in `src/clutch-web/src/features/budget/CategoryOverviewCard.tsx`
- [X] T025 [US1] Implement `BudgetPage` (heading, month selector, overview) in `src/clutch-web/src/features/budget/BudgetPage.tsx`
- [X] T026 [US1] Add Budget `SideNavItem` and page state in `src/clutch-web/src/App.tsx` (FR-000)

**Checkpoint**: US1 tests pass.

---

## Phase 4: User Story 2 - Inspect A Category (Priority: P1)

**Goal**: Category detail with path, summary, budget, breakdown and transactions | **Independent Test**: spec US2 Independent Test.

- [X] T027 [P] [US2] Unit tests for `BudgetAmountValidator` against shared samples (parity) in `tests/Clutch.API.Tests/Unit/Budget/BudgetAmountValidatorTests.cs` (FR-008a, SEC-004)
- [X] T028 [P] [US2] Create parity samples per data-model.md budget amount rules in `src/clutch-web/src/test/budgetAmountSamples.json`
- [X] T029 [P] [US2] Integration tests for GET `/api/budget-review/transactions`: descendants, incoming excluded, unallocated, ordering, 400/404, owner-only (FR-006, FR-013, FR-021) in `tests/Clutch.API.Tests/Integration/Budget/BudgetReviewTransactionsTests.cs`
- [X] T030 [P] [US2] Integration tests for PUT/DELETE budgets: set, change, clear, month-scoped, rules, not owned 404, `unallocated` 404, audit rows, cascade on node delete (FR-008a, FR-020, FR-021) in `tests/Clutch.API.Tests/Integration/Budget/CategoryBudgetTests.cs`
- [X] T031 [P] [US2] Unit tests for `budgetValidation.ts` against `budgetAmountSamples.json` in `src/clutch-web/src/features/budget/budgetValidation.test.ts` (FR-008a)
- [X] T032 [P] [US2] Extend `budgetTree.test.ts` for paths and breakdown entries incl. "(Direct)" entry in `src/clutch-web/src/features/budget/budgetTree.test.ts` (FR-009, FR-010, FR-011, SC-005)
- [X] T033 [P] [US2] Component tests for `CategorySummaryBoxes`: variance words, No Budget Set, Unallocated boxes, budget edit/save/clear/error in `src/clutch-web/src/features/budget/CategorySummaryBoxes.test.tsx` (FR-008, FR-008a, FR-008b)
- [X] T034 [P] [US2] Component tests for `BreakdownCard` and `CategoryDetail` order, drill-down and breadcrumb return in `src/clutch-web/src/features/budget/CategoryDetail.test.tsx` (FR-007, FR-009, FR-010, FR-011, SC-001)
- [X] T035 [P] [US2] Component tests for `BudgetTransactionsCard` columns and empty state in `src/clutch-web/src/features/budget/BudgetTransactionsCard.test.tsx` (FR-013)
- [X] T036 [P] [US2] Implement `BudgetAmountValidator` in `src/Clutch.API/Domain/Budget/BudgetAmountValidator.cs` so T027 passes
- [X] T037 [US2] Add transaction list read to `src/Clutch.API/Application/Budget/BudgetReviewService.cs` so T029 passes (FR-013)
- [X] T038 [US2] Implement set/clear with audit per data-model.md audit events, redacted logging and metrics in `src/Clutch.API/Application/Budget/CategoryBudgetService.cs` (FR-008a, FR-020, AUD-001)
- [X] T039 [US2] Map transactions GET and budget PUT/DELETE per contracts/api.md in `src/Clutch.API/Api/Endpoints/BudgetReviewEndpoints.cs` so T029, T030 pass (SEC-004)
- [X] T040 [P] [US2] Add transaction list and budget schemas in `src/clutch-web/src/lib/api/schemas.ts`
- [X] T041 [US2] Add transactions query key, fetch and budget mutations invalidating the month in `src/clutch-web/src/features/budget/api.ts` (FR-008b)
- [X] T042 [P] [US2] Implement `budgetValidation.ts` in `src/clutch-web/src/features/budget/budgetValidation.ts`
- [X] T043 [P] [US2] Add paths and breakdown entries to `src/clutch-web/src/features/budget/budgetTree.ts`
- [X] T044 [US2] Implement `CategorySummaryBoxes` per contracts/ui.md Summary in `src/clutch-web/src/features/budget/CategorySummaryBoxes.tsx` (FR-008, FR-008a, FR-008b)
- [X] T045 [US2] Implement `BreakdownCard` per contracts/ui.md Breakdown in `src/clutch-web/src/features/budget/BreakdownCard.tsx` (FR-009)
- [X] T046 [US2] Implement `BudgetTransactionsCard` columns (no selection yet) in `src/clutch-web/src/features/budget/BudgetTransactionsCard.tsx` (FR-013, FR-024)
- [X] T047 [US2] Implement `CategoryDetail` and wire selection into `BudgetPage.tsx` in `src/clutch-web/src/features/budget/CategoryDetail.tsx` (FR-007, FR-010, FR-011)

**Checkpoint**: US2 tests pass.

---

## Phase 5: User Story 3 - Reallocate A Transaction (Priority: P1)

**Goal**: Change one transaction's allocation from the list | **Independent Test**: spec US3 Independent Test.

- [X] T048 [P] [US3] Integration tests for PUT `/api/budget-review/allocations` single: moves, no-op unchanged without audit, to Unallocated, persisted, audit row, not-owned/deleted 404, validation 400 (FR-014, FR-018, FR-021, FR-022, FR-023) in `tests/Clutch.API.Tests/Integration/Budget/AllocationTests.cs`
- [X] T049 [P] [US3] Component tests for `CategoryPickerDialog`: Unallocated first, filter, keyboard, current marked, pending, error kept open in `src/clutch-web/src/features/budget/CategoryPickerDialog.test.tsx` (FR-014, FR-022)
- [X] T050 [P] [US3] Extend `BudgetTransactionsCard.test.tsx` for row action, row leaving the list and totals refresh in `src/clutch-web/src/features/budget/BudgetTransactionsCard.test.tsx` (FR-016, FR-017, SC-002, SC-004)
- [X] T051 [US3] Implement allocation (ownership checks, audit per data-model.md, metrics, redacted logs) in `src/Clutch.API/Application/Budget/AllocationService.cs` (FR-014, FR-018, FR-021, FR-023)
- [X] T052 [US3] Add `AllocationRequestBytes` in `src/Clutch.API/Api/Endpoints/RequestBodyLimit.cs` and map PUT allocations in `src/Clutch.API/Api/Endpoints/BudgetReviewEndpoints.cs` so T048 passes (SEC-004)
- [X] T053 [US3] Add allocation mutation invalidating both month queries in `src/clutch-web/src/features/budget/api.ts` (FR-016)
- [X] T054 [US3] Implement `CategoryPickerDialog` per contracts/ui.md in `src/clutch-web/src/features/budget/CategoryPickerDialog.tsx` (FR-014, FR-022)
- [X] T055 [US3] Add the "Change Category For" row action opening the picker in `src/clutch-web/src/features/budget/BudgetTransactionsCard.tsx` (FR-014, FR-017)

**Checkpoint**: US3 tests pass.

---

## Phase 6: User Story 4 - Process Unallocated Transactions (Priority: P2)

**Goal**: Review and allocate Unallocated like any category | **Independent Test**: spec US4 Independent Test.

- [X] T056 [P] [US4] Integration test: deleted category's transactions read as Unallocated and allocate out of it (FR-019, FR-020) in `tests/Clutch.API.Tests/Integration/Budget/AllocationTests.cs`
- [X] T057 [P] [US4] Component test: Unallocated detail has no breakdown, no budget controls, allocates to Transport > Fuel in `src/clutch-web/src/features/budget/CategoryDetail.test.tsx` (FR-008, FR-020)
- [X] T058 [US4] Handle `unallocated` selection in `src/clutch-web/src/features/budget/CategoryDetail.tsx` so T057 passes (FR-020)

**Checkpoint**: US4 tests pass.

---

## Phase 7: User Story 5 - Bulk Allocation (Priority: P2)

**Goal**: Apply one destination to many selected transactions | **Independent Test**: spec US5 Independent Test.

- [X] T059 [P] [US5] Integration tests for bulk: mixed sources, all-or-none with failing ids listed, 500 cap, duplicates, body limit (FR-015, FR-022, SC-003) in `tests/Clutch.API.Tests/Integration/Budget/BulkAllocationTests.cs`
- [X] T060 [P] [US5] Component tests for selection, select-all, bulk bar, Apply absent with none and disabled with message over 500 (data-model.md allocation rules), selection cleared on month/category change in `src/clutch-web/src/features/budget/BudgetTransactionsCard.test.tsx` (FR-015, SC-003)
- [X] T061 [US5] Make bulk all-or-none in one database transaction in `src/Clutch.API/Application/Budget/AllocationService.cs` so T059 passes (FR-015, FR-022)
- [X] T062 [US5] Add selection column and bulk bar (approved difference, allocation rules per data-model.md) in `src/clutch-web/src/features/budget/BudgetTransactionsCard.tsx` (FR-015, SEC-004)
- [X] T063 [US5] Clear selection on month or category change in `src/clutch-web/src/features/budget/BudgetPage.tsx`

**Checkpoint**: US5 tests pass.

---

## Phase 8: Completion Gates

- [X] T064 Browser test for Stories 1–5 incl. 3-selection drill-down and 500 ms pending state in `src/clutch-web/e2e/budget-review.spec.ts` (WEB-001, ENG-001, SC-001, SC-002, SC-004, Perf & Observability)
- [X] T065 Add the overview, breakdown and transaction lists to `pinnedLists` and states in `src/clutch-web/e2e/style-guide.spec.ts` (WEB-001, `clutch-ui-style` §12)
- [X] T066 Independent query review of month summary, transaction list, allocation and budget upsert queries (DOT-002, `clutch-data-access`)
- [X] T067 Migration review with rollback plan from plan.md OPS-001 row; confirm audit append-only (OPS-001, AUD-001, `clutch-data-access`)
- [X] T068 Independent security review of the full diff: ownership, validation, logs carry no descriptions or amounts (SEC-001, SEC-003, SEC-004, `clutch-security-review`)
- [X] T069 Validate every UI compliance checklist item in both themes, confirm no currency code shown; record in `specs/071-budget-review-allocation/validation.md` (WEB-001, FR-024, `clutch-ui-style`)
- [X] T070 Run `node scripts/affected-tests.mjs --run` and record results (ENG-001, DOT-001)

---

## Dependencies & Execution Order

- Setup → Foundational → US1 → US2 → US3 → US4 → US5 → Completion Gates.
- T010 needs T005, T006, T009. T012 needs T011.
- US2 detail (T047) needs US1 page (T025). US3 row action (T055) needs T046.
- US4 and US5 reuse the picker (T054) and allocation service (T051).
- T064 needs all story phases.

## Parallel Opportunities

- Foundational: T002, T003, T004, T006, T007, T008, T011
- US1: T013, T014, T015, T016, T017; then T020, T022, T023
- US2: T027–T035; then T036, T040, T042, T043
- US3: T048, T049, T050
- US4: T056, T057
- US5: T059, T060

## Implementation Strategy

MVP = User Story 1. Deliver stories incrementally; each must pass its own tests before the next starts.

## Phase 9: Convergence

T073 runs last, after every other task in this phase.

- [X] T071 CRITICAL Make `BudgetAmountValidator.cs` and `budgetValidation.ts` judge every input the same (excess decimal places that `decimal.TryParse` rounds away, tiny negatives, values too large for `decimal`), add those cases to `budgetAmountSamples.json`, and record the gap as fixed by 071 in `specs/vulnerability-roadmap.md` per Constitution SEC-004 (contradicts)
- [X] T072 CRITICAL Record a result for every item of `clutch-ui-style/references/compliance-checklist.md` in `specs/071-budget-review-allocation/validation.md`, fixing any item that fails, per Constitution WEB-001 (partial)
- [X] T073 CRITICAL Rerun every completion gate on the final code and update `validation.md`: query review (including the one-budget-per-category index), migration and rollback review including `BudgetPerCategory`, which deletes rows and drops `Month`, security review, and `node scripts/affected-tests.mjs --run` per Constitution ENG-001, OPS-001, DOT-002 (partial)
- [X] T074 Stop reporting every `DbUpdateException` as "Category not found" in `AllocationService.cs` and `CategoryBudgetService.cs`: map only the deleted-category case to 404, and let other failures be logged (redacted) and counted as `error`, with tests, per Constitution OPS-001 and contracts/api.md (contradicts)
- [X] T075 Clear the selection whenever the month or category changes, so returning to an earlier one shows nothing selected, in `src/clutch-web/src/features/budget/BudgetPage.tsx` with a test that leaves and returns, per US5/AC4 (partial)
- [X] T076 Show the success toast and close the picker even when the moved row or bulk bar unmounts before the mutation's callbacks run, in `CategoryPicker.tsx` and `api.ts`, with a test where the list refetch resolves before the month refetch, per contracts/ui.md Category picker (partial)
- [X] T077 Scroll the keyboard-highlighted option into view in `src/clutch-web/src/features/budget/CategoryPicker.tsx`, with a test, per Constitution WEB-001 (partial)
- [X] T078 Show "0 transactions in {Month}" under the Transactions heading when the list is empty, in `BudgetTransactionsCard.tsx` with a test, per FR-008 and contracts/ui.md Category detail (partial)
- [X] T079 Restore the two mockups to `specs/071-budget-review-allocation/references/` (now under `specs/070-balance-sheet-default-tab/references/`) per spec References (missing)
- [X] T080 Combine `BudgetReviewAllocation` and `BudgetPerCategory` into one migration and update its tests, unless the user chooses to keep two and record that in `plan.md`, per plan: one migration (contradicts)
