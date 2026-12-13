---

description: "Task list for 073 Budget Month Arrows, Heading And Breadcrumb"
---

# Tasks: Budget Month Arrows, Heading And Breadcrumb

**Input**: `specs/073-reverse-month-arrows/` (plan.md, spec.md, contracts/budget-header.md, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.

No Setup or Foundational phase: no package, config, schema or shared type change.

---

## Phase 1: User Story 1 - Step back in time with the right arrow (Priority: P1) 🎯 MVP

**Goal**: Right-hand arrow steps to the earlier month, left-hand arrow to the later one | **Independent Test**: Press each arrow on the Budget page and check the month shown.

- [X] T001 [P] [US1] Update `src/clutch-web/src/features/budget/MonthSelector.test.tsx`: arrows by DOM position and name, year crossing, limits per contract (FR-001, FR-002, FR-003, SC-001, SC-002, SC-003)
- [X] T002 [P] [US1] Update the month test in `src/clutch-web/e2e/budget-review.spec.ts`: right arrow → previous month's figures, left → next, limits (FR-001, FR-002, FR-003, FR-004)
- [X] T003 [US1] Swap the arrows' handlers, names and limits in `src/clutch-web/src/features/budget/MonthSelector.tsx` per contract (FR-001, FR-002, FR-003, FR-004)

**Checkpoint**: T001 and T002 pass.

---

## Phase 2: User Story 2 - The heading always reads "Budget" (Priority: P2)

**Goal**: The page heading reads "Budget" on every Budget view | **Independent Test**: Open a category, a subcategory and Unallocated and check the h1.

- [X] T004 [P] [US2] Add `src/clutch-web/src/features/budget/BudgetPage.test.tsx` cases: h1 reads "Budget" on overview, category, subcategory, Unallocated and after a month change (FR-005, SC-004)
- [X] T005 [US2] Remove the category-derived heading in `src/clutch-web/src/features/budget/BudgetPage.tsx` so `PageHeading` always renders "Budget" (FR-005)

**Checkpoint**: T004 passes.

---

## Phase 3: User Story 3 - Breadcrumb sits just under the heading (Priority: P3)

**Goal**: Category Path breadcrumb is the heading's next line at the Accounts description's gap | **Independent Test**: Open a category and compare the heading → breadcrumb gap with Accounts' heading → description gap.

- [X] T006 [P] [US3] Add `src/clutch-web/src/features/budget/BudgetPage.test.tsx` cases: Category Path under the h1 when a category or Unallocated is open; none on overview (FR-006, FR-007)
- [X] T007 [P] [US3] Add a test to `src/clutch-web/e2e/budget-review.spec.ts`: breadcrumb gap equals Accounts description gap; buttons 40px (FR-006, FR-007, SC-005)
- [X] T008 [US3] Create `src/clutch-web/src/features/budget/CategoryPath.tsx` moved from `CategoryDetail.tsx`, spaced per contract (FR-006, FR-007)
- [X] T009 [US3] Remove the breadcrumb from `src/clutch-web/src/features/budget/CategoryDetail.tsx` (FR-006)
- [X] T010 [US3] Wrap the h1 and `CategoryPath` in a heading column in the header row of `src/clutch-web/src/features/budget/BudgetPage.tsx`, path built from the held summary via `budgetTree.ts` (FR-006)

**Checkpoint**: T006 and T007 pass. T010 needs T005, T008 and T009.

---

## Phase 4: Completion Gates

- [X] T011 Update Budget states in `src/clutch-web/e2e/style-guide.spec.ts` and regenerate the Budget baselines changed by the heading, breadcrumb and arrow names (WEB-001, `clutch-ui-style` §12) — no Budget baselines or state changes needed (see validation.md)
- [X] T012 Validate every UI compliance checklist item in both themes (§2, §3, §4, §7, §9); record each result in `specs/073-reverse-month-arrows/validation.md` (WEB-001, `clutch-ui-style`)
- [X] T013 Confirm the diff touches only the files in plan.md Project Structure (ARC-001)
- [X] T014 Run `node scripts/affected-tests.mjs --run` and record results, including month-change loading feedback within 500 ms (ENG-001, Perf & Observability)

---

## Dependencies & Execution Order

- US1 → US2 → US3 → Completion Gates; US1 and US2 are independent of each other.
- T005 and T010 both edit `BudgetPage.tsx`: do T005 first. T004 and T006 both edit `BudgetPage.test.tsx`: do them in sequence.
- T011 needs T003, T005 and T010. — no Budget baselines or state changes needed (see validation.md)

## Parallel Opportunities

- US1: T001, T002
- US2: T004 (alongside US1 work)
- US3: T006, T007, then T008 and T009

## Implementation Strategy

MVP = User Story 1. Deliver stories incrementally; each must pass its own tests before the next starts.
