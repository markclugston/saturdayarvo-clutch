---
description: "Task list for Left-Aligned Payoff Boxes"
---

# Tasks: Left-Aligned Payoff Boxes

**Input**: `specs/054-payoff-boxes-left-align/` (plan.md, spec.md, contracts/payoff-boxes-layout.md, quickstart.md)

**Tests**: REQUIRED (ENG-001). Write tests first and confirm they fail before implementing.

All paths below are relative to the repository root. Run commands from `src/clutch-web`.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

No Setup or Foundational phase: plan.md adds nothing beyond the baseline.

---

## Phase 1: User Story 1 - Payoff boxes grouped at the left (Priority: P1) 🎯 MVP

**Goal**: The boxes above the Burndown are grouped from the left, like the dashboard's Net Position boxes.

**Independent Test**: Open a mortgage on a wide screen and compare the box layout with the dashboard's Net Position card.

- [X] T001 [P] [US1] In `src/clutch-web/src/features/mortgages/PayoffBoxes.test.tsx`, replace the last test's grid assertions with the classes in contracts/payoff-boxes-layout.md (FR-001..003); confirm it fails
- [X] T002 [P] [US1] In `src/clutch-web/e2e/style-guide.spec.ts`, in `mortgages burndown card …` at 1920 px wide, assert the contract's one-row, equal-width layout (FR-001, FR-003, SC-001, SC-002)
- [X] T003 [US1] Same test, 320 px pass: assert every `[data-slot="payoff-box"]` starts at the row's left edge (FR-002, SC-001); restore the viewport so existing screenshots are unaffected
- [X] T004 [US1] In `src/clutch-web/src/features/mortgages/PayoffBoxes.tsx`, apply contracts/payoff-boxes-layout.md and remove comments it makes obsolete (FR-001..004)
- [X] T005 [US1] Run the vitest and style-guide commands in quickstart.md; review screenshot diffs (placement and width only, FR-004), then update baselines in `src/clutch-web/e2e/style-guide.spec.ts-snapshots/`

**Checkpoint**: story's tests pass in both themes at both desktop projects.

---

## Phase 2: Completion Gates

- [X] T006 Run `npm run test:e2e:integration -- mortgages.spec.ts --reporter=line` for the mortgage journey in `src/clutch-web/e2e/mortgages.spec.ts` (WEB-001)
- [X] T007 Validate every `clutch-ui-style/references/compliance-checklist.md` item in both themes; record each in `specs/054-payoff-boxes-left-align/validation.md` (WEB-001)
- [X] T008 Run lint, build, affected tests and `npm audit --omit=dev` per `clutch-frontend`; record results in `specs/054-payoff-boxes-left-align/validation.md` (ENG-001, WEB-001)

---

## Dependencies & Execution Order

- T001 and T002 → T003 → T004 → T005 → Completion Gates.
- T003 follows T002 (same file).

## Parallel Opportunities

- US1: T001, T002

## Implementation Strategy

MVP = User Story 1, which is the whole feature.
