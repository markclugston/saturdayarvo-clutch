---

description: "Dashboard Popup Covers Hovered Point task list"
---

# Tasks: Dashboard Popup Covers Hovered Point

**Input**: `specs/048-dashboard-popup-position/` (plan.md, spec.md, contracts/, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.
- All paths start with `src/clutch-web/`. No Setup or Foundational phase: no new package, type, schema or API change.

---

## Phase 1: User Story 1 - Popup Over The Hovered Point (Priority: P1) 🎯 MVP

**Goal**: The line chart's hover panel is centred over the hovered point, clamped inside the chart | **Independent Test**: spec US1 Independent Test

- [X] T001 [P] [US1] Each month (hover, focus, scrolled): point inside panel, panel inside frame, in `src/clutch-web/e2e/dashboard.spec.ts` (FR-001, FR-002, FR-004, SC-001, SC-002)
- [X] T002 [P] [US1] Panel holds under pointer; neighbour outside it switches; 12 months in turn, in `src/clutch-web/src/features/dashboard/CashAtBankBalanceChart.test.tsx` (FR-003, FR-005, SC-003)
- [X] T003 [US1] Centred, clamped panel placement per contracts/popup-position-ui.md in `src/clutch-web/src/features/dashboard/CashAtBankBalanceChart.tsx` (FR-001, FR-002, FR-004, FR-005)

**Checkpoint**: T001, T002 pass; lint and typecheck pass.

---

## Phase 2: Completion Gates

- [X] T004 Independent security review of the full diff; record in `specs/048-dashboard-popup-position/validation.md` (SEC-003, `clutch-security-review`)
- [X] T005 Validate every UI compliance checklist item (§6, §8, §9) in both themes; record each result in `specs/048-dashboard-popup-position/validation.md` (WEB-001, `clutch-ui-style`)
- [X] T006 Run `quickstart.md` and frontend quality gates; record results in `specs/048-dashboard-popup-position/validation.md` (ENG-001, WEB-001)

---

## Dependencies & Execution Order

- US1 → Completion Gates.
- T003 needs T001 written and failing (T002 may already pass: it guards unchanged behaviour).
- T004–T006 need every task before them.

## Parallel Opportunities

- US1: T001, T002

## Implementation Strategy

MVP = User Story 1 (the whole feature). It must pass its own tests before the gates run.
