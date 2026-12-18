---

description: "Tasks for 051 Dashboard As Of Dates"
---

# Tasks: Dashboard "As Of" Dates

**Input**: `specs/051-dashboard-as-of-date/` (plan.md, spec.md, contracts/dashboard-ui.md)

**Tests**: REQUIRED (ENG-001). Write tests first and confirm they fail before implementing.

## Phase 2: Foundational (blocks all stories)

- [X] T001 [P] Tests for `CardDescription` (renders `p`, secondary text colour, merges className) in `src/clutch-web/src/components/ui/card.test.tsx` (FR-003)
- [X] T002 [P] Tests for `asOfText` for 28/29/30/31-day months incl. Feb 2024 and Feb 2026 in `src/clutch-web/src/features/dashboard/monthText.test.ts` (FR-001, SC-001)
- [X] T003 Add `CardDescription` primitive per contracts/dashboard-ui.md in `src/clutch-web/src/components/ui/card.tsx` (FR-003)
- [X] T004 Add `asOfText(month)` in `src/clutch-web/src/features/dashboard/monthText.ts` (FR-001)

**Checkpoint**: lint, typecheck and these tests pass.

---

## Phase 3: User Story 1 - See The Date Each Card Is As Of (Priority: P1) 🎯 MVP

**Goal**: Each card shows "As of <date>" and the Cash at Bank titles drop "(End of Month)". | **Independent Test**: Nov 2026 data shows the three titles with "As of 30 Nov 2026".

- [X] T005 [P] [US1] Update and add subtitle and empty-state tests in `src/clutch-web/src/features/dashboard/NetPositionCard.test.tsx` (FR-001, FR-004, FR-005)
- [X] T006 [P] [US1] Update titles, add subtitle tests incl. multi-currency and no-data cases in `src/clutch-web/src/features/dashboard/DashboardPage.test.tsx` (FR-001, FR-002, FR-004, SC-002)
- [X] T007 [US1] Show the subtitle in `src/clutch-web/src/features/dashboard/NetPositionCard.tsx` (FR-001, FR-004, FR-005)
- [X] T008 [US1] Retitle cards and show subtitles in `src/clutch-web/src/features/dashboard/DashboardPage.tsx` (FR-001, FR-002, FR-004)
- [X] T013 [US1] Remove the box month, add box vertical padding, use the Assets menu icon, with tests, in `src/clutch-web/src/features/dashboard/NetPositionCard.tsx` (FR-006, FR-007)

**Checkpoint**: dashboard unit tests pass.

---

## Phase N: Completion Gates

- [X] T009 [US1] Update titles and assert subtitles in `src/clutch-web/e2e/dashboard.spec.ts` and `src/clutch-web/e2e/style-guide.spec.ts` (WEB-001, SC-003)
- [X] T010 Add `CardDescription` and `asOfText` to `.specify/docs/code-index.md`
- [X] T011 Validate every UI compliance checklist item in both themes; record each result in `specs/051-dashboard-as-of-date/validation.md` (WEB-001, `clutch-ui-style`)
- [X] T012 Run completion quality gates per quickstart.md and record results in `specs/051-dashboard-as-of-date/validation.md` (ENG-001, ARC-001)

---

## Dependencies & Execution Order

- Foundational → US1 → Completion Gates. T007 and T008 need T003, T004.

## Parallel Opportunities

- Foundational: T001, T002. US1: T005, T006.

## Implementation Strategy

MVP = User Story 1 (the whole feature).
