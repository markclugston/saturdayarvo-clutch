---

description: "Task list for 076 Category Search Hierarchy"
---

# Tasks: Category Search Hierarchy

**Input**: `specs/076-category-search-hierarchy/` (plan.md, spec.md, contracts/, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.
- `web/` = `src/clutch-web/src/features/budget/`.

No Setup or Foundational phase: client-only change to existing files.

---

## Phase 3: User Story 1 - See Where A Search Result Sits (Priority: P1) 🎯 MVP

**Goal**: Every search match in the Budget category dropdown is listed beneath its full parent chain | **Independent Test**: Search "prod" and see Food, Groceries, Produce in order, indented; Enter moves to Produce.

- [X] T001 [P] [US1] Unit tests for `filterPickerOptions` in `web/budgetTree.test.ts` (local multi-group fixture): scenarios 1–4, edge cases, empty filter (FR-001, FR-002, FR-003, SC-001, SC-002)
- [X] T002 [P] [US1] Component tests in `web/CategoryPicker.test.tsx`: change "filters by name" to the full chain; scenarios 5–7; current category marked when listed only as a parent (FR-004, FR-005)
- [X] T003 [P] [US1] Browser test in `src/clutch-web/e2e/budget-review.spec.ts`: a search from a row pill and from the selected-transactions bar shows the match beneath its parents (FR-006, SC-001, WEB-001)
- [X] T004 [US1] Add `PickerOption` and `filterPickerOptions` to `web/budgetTree.ts` per contracts/category-picker.md, `pickerOptions` unchanged (FR-001, FR-002, FR-003); T001 passes
- [X] T005 [US1] Use `filterPickerOptions` in `web/CategoryPicker.tsx`; highlight starts on the first `match` option after each filter change per contracts/category-picker.md (FR-004, FR-005, FR-006); T002, T003 pass

**Checkpoint**: unit, component and budget browser tests green (quickstart.md focused runs).

---

## Phase 4: Completion Gates

- [X] T006 Validate every UI compliance checklist item in both themes; record each result in `specs/076-category-search-hierarchy/validation.md` (WEB-001, `clutch-ui-style`)
- [X] T007 Confirm the diff is limited to plan.md Project Structure and selection feedback stays within 500 ms (ARC-001, Perf & Observability)
- [X] T008 Run `node scripts/affected-tests.mjs --run` and record results in `validation.md` (ENG-001)

---

## Dependencies & Execution Order

- US1 → Completion Gates. T004 before T005 (`CategoryPicker.tsx` imports the helper).

## Parallel Opportunities

- US1: T001, T002, T003

## Implementation Strategy

MVP = User Story 1, the whole feature. Each task's tests must fail before its code is written.

---

## Phase 5: Convergence

- [X] T009 Restore the space in `export type CategoryTone = 'success' | …` in `src/clutch-web/src/features/budget/budgetTree.ts`, so the diff holds only the requested change per plan: ARC-001 (unrequested)
