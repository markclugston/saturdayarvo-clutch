---

description: "Dashboard Month Change Badges task list"
---

# Tasks: Dashboard Month Change Badges

**Input**: `specs/047-dashboard-month-change/` (plan.md, spec.md, contracts/, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.
- All paths start with `src/clutch-web/`. No Setup or Foundational phase: no new package, type, schema or API change.

---

## Phase 1: User Story 1 - See Each Month's Change At A Glance (Priority: P1) 🎯 MVP

**Goal**: Each month box shows a coloured change badge and "vs" month | **Independent Test**: spec US1 Independent Test

- [X] T001 [P] [US1] Badge tests per contract (up, down, flat, cents, one month, screen reader) in `src/clutch-web/src/features/dashboard/MonthTotals.test.tsx` (FR-001, FR-002, FR-003, FR-005, FR-007, SC-001, SC-002)
- [X] T002 [P] [US1] Update box text expectations to include the badge and "vs" line, and add a two-currency case, in `src/clutch-web/src/features/dashboard/DashboardPage.test.tsx` (FR-001, FR-003)
- [X] T003 [US1] Badge and "vs" line per contracts/month-change-ui.md (`StatusChip`, `signedAmount`) in `src/clutch-web/src/features/dashboard/MonthTotals.tsx` (FR-001..FR-005, FR-007, SC-004)

**Checkpoint**: T001, T002 pass; lint and typecheck pass.

---

## Phase 2: User Story 2 - Compact, Left-Aligned Month Boxes (Priority: P2)

**Goal**: Boxes are content-width, left aligned, side by side, wrapping on narrow screens | **Independent Test**: spec US2 Independent Test

- [X] T004 [P] [US2] Layout class tests per contracts/month-change-ui.md Box Row in `src/clutch-web/src/features/dashboard/MonthTotals.test.tsx` (FR-004, FR-006)
- [X] T005 [US2] Replace the grid with a wrapping left-aligned flex row of content-width boxes in `src/clutch-web/src/features/dashboard/MonthTotals.tsx` (FR-006, SC-003)

**Checkpoint**: T004 passes; Dashboard tests pass.

---

## Phase 3: Completion Gates

- [X] T006 Badge states (up, down, flat), narrow wrap and 1920×1080 checks, both themes with axe, in `src/clutch-web/e2e/style-guide.spec.ts` (WEB-001, FR-008, SC-003)
- [X] T007 Independent security review of the full diff; record in `specs/047-dashboard-month-change/validation.md` (SEC-003, `clutch-security-review`)
- [X] T008 Validate every UI compliance checklist item in both themes; record each result in `specs/047-dashboard-month-change/validation.md` (WEB-001, `clutch-ui-style`)
- [X] T009 Run `quickstart.md` and frontend quality gates; record results in `specs/047-dashboard-month-change/validation.md` (ENG-001, WEB-001)

---

## Dependencies & Execution Order

- US1 → US2 → Completion Gates.
- T003 needs T001 and T002 written and failing; T005 needs T004 and T003 (same file).
- T006 needs T003 and T005; T007–T009 need every task before them.

## Parallel Opportunities

- US1: T001, T002
- US2: T004 (alone; same file as US1 implementation)

## Implementation Strategy

MVP = User Story 1. Deliver stories incrementally; each must pass its own tests before the next starts.
