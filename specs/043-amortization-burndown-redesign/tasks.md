---

description: "Amortization Burndown Redesign task list"
---

# Tasks: Amortization Burndown Redesign

**Input**: `specs/043-amortization-burndown-redesign/` (plan.md, spec.md, data-model.md, contracts/, research.md, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

Paths below are under `src/clutch-web/` unless they start with `specs/` or `.claude/`.

## Phase 1: Foundational (blocks all stories)

- [X] T001 Replace the three-stop and hatch chart tokens with the series, area-opacity and badge tint tokens per contracts/burndown-ui.md Tokens, both themes, in `src/index.css` (FR-005)
- [X] T002 [P] Unit tests per data-model.md and spec Edge Cases, hand-calculated (R1/R2), in `src/features/mortgages/payoffSummary.test.ts` (FR-003, FR-004, FR-010, FR-011, FR-015, SC-004)
- [X] T003 Implement pure `payoffSummary` per data-model.md and research.md R1/R2, reusing `scheduleCalculation.ts` rate helpers, in `src/features/mortgages/payoffSummary.ts` (FR-003, FR-004, FR-015)
- [X] T004 [P] Tests: one `useActualBalances` call shared by children, `currentRate` passed through, in `src/features/mortgages/LoanPayoffTimeline.test.tsx` and `MortgagesPage.test.tsx`
- [X] T005 Lift `useActualBalances` and a memoised summary into `LoanPayoffTimeline.tsx` with `currentRate` (contract); pass it from `src/features/mortgages/MortgagesPage.tsx`

**Checkpoint**: lint, typecheck and fast tests pass; Bank Schedule, Actual and Forecast values unchanged.

---

## Phase 2: User Story 1 - See how far ahead my mortgage is (Priority: P1) 🎯 MVP

**Goal**: Three information boxes give payoff date, interest saved and time saved | **Independent Test**: spec US1 Independent Test

- [X] T006 [P] [US1] Component tests: ahead, behind, same month, paid off, null (dashes), right-aligned `dl` pairs, in `src/features/mortgages/PayoffBoxes.test.tsx` (FR-002, FR-010, FR-011, FR-013, WEB-001)
- [X] T007 [P] [US1] Tests for heading, subtitle and section order (boxes, chart, timeline) and Title Case text in `src/features/mortgages/LoanPayoffTimeline.test.tsx` (FR-001, FR-012)
- [X] T008 [US1] Build `PayoffBoxes` per contracts/burndown-ui.md and the stat card pattern in `clutch-ui-style` forms-components.md, in `src/features/mortgages/PayoffBoxes.tsx` (FR-002, FR-010, FR-011, FR-013, FR-014)
- [X] T009 [US1] Add the "Your Mortgage Balance Over Time" subtitle and render boxes above the chart in `src/features/mortgages/LoanPayoffTimeline.tsx` (FR-001, FR-012, FR-014, SC-001)

**Checkpoint**: T002, T004, T006, T007 pass.

---

## Phase 3: User Story 2 - Read the balance chart at a glance (Priority: P1)

**Goal**: Restyled balance chart with callouts and interest-saved annotation | **Independent Test**: spec US2 Independent Test

- [X] T010 [P] [US2] Callout placement tests: no overlap with each other, the legend or the chart edge, negative balances, in `src/features/mortgages/chartGeometry.test.ts` (FR-006)
- [X] T011 [P] [US2] Chart tests for every contract SVG Test Hook, dashed forecast and no hatch in `src/features/mortgages/BurnDownChart.test.tsx` (FR-005..008)
- [X] T012 [P] [US2] Chart tests: behind (dash), paid off, no balances, text alternative, in `src/features/mortgages/BurnDownChart.test.tsx` (FR-010, FR-013, FR-015)
- [X] T013 [US2] Add non-overlapping, in-bounds callout placement in `src/features/mortgages/chartGeometry.ts` (FR-006)
- [X] T014 [US2] Take `balances`, `summary`, `currentRate` props, remove own query, hatch pattern and mask, draw gradient areas and dashed forecast in `src/features/mortgages/BurnDownChart.tsx` (FR-005, FR-015)
- [X] T015 [US2] Add points, callouts, interest-saved annotation, "Year"/"Balance ($)" titles, dashed guides both ways, dashed legend sample in `src/features/mortgages/BurnDownChart.tsx` (FR-006..008, FR-010, FR-012)
- [X] T016 [US2] Extend the chart's text alternative with payoff dates and savings or their absence in `src/features/mortgages/BurnDownChart.tsx` (FR-013)

**Checkpoint**: T010, T011, T012 pass; hover label, keyboard reading and announcements tests unchanged.

---

## Phase 4: User Story 3 - Compare payoff dates on a timeline (Priority: P2)

**Goal**: Bank Schedule vs Your Forecast payoff timeline | **Independent Test**: spec US3 Independent Test

- [X] T017 [P] [US3] Tests: one scale, end labels, difference text, dashes, paid off, names, in `src/features/mortgages/PayoffTimeline.test.tsx` (FR-009, FR-010, FR-013)
- [X] T018 [US3] Build `PayoffTimeline` per contracts/burndown-ui.md in `src/features/mortgages/PayoffTimeline.tsx` (FR-009, FR-010, FR-012, FR-013)
- [X] T019 [US3] Render `PayoffTimeline` below the chart, full card width, in `src/features/mortgages/LoanPayoffTimeline.tsx` (FR-001, FR-014)

**Checkpoint**: T017 passes; all mortgage unit and component tests pass.

---

## Phase 5: Completion Gates

- [X] T020 Browser test: ahead and behind-schedule boxes, chart callouts and timeline in `e2e/mortgages.spec.ts` (WEB-001, SC-003, SC-004)
- [X] T021 Redesigned Burndown states in both themes, axe checks, and 3:1 contrast checks for the new series tokens named in the style guide, in `e2e/style-guide.spec.ts` (WEB-001, SC-002, SC-005)
- [X] T022 Update the Burndown and new component pointers in `.specify/docs/code-index.md`
- [X] T023 Run `.\.specify\tools\sync-agent-config.ps1 -From claude` for the updated `clutch-ui-style` forms-components.md and confirm `.github/` matches
- [X] T024 Independent security review of the full diff; record in `specs/043-amortization-burndown-redesign/validation.md` (SEC-003, `clutch-security-review`)
- [X] T025 Validate every UI compliance checklist item in both themes against the reference image; record in `specs/043-amortization-burndown-redesign/validation.md` (WEB-001, ARC-001, SC-002)
- [X] T026 Run `quickstart.md` commands; record results in `specs/043-amortization-burndown-redesign/validation.md` (ENG-001)

---

## Dependencies & Execution Order

- Foundational → US1 → US2 → US3 → Completion Gates.
- T002 before T003; T003 before T005; T001 before T008, T014, T018; T005 before T009, T014, T019; T013 before T015; T014 before T015, T016; T019 before T020, T021.

## Parallel Opportunities

- Foundational: T002, T004 (T001 alongside T003)
- US1: T006, T007
- US2: T010, T011, T012
- US3: T017 (US3 can start alongside US2 once T005 is done)

## Implementation Strategy

MVP = Foundational + User Story 1 (boxes on the existing chart). Then US2 restyles the chart and US3 adds the timeline; each must pass its own tests before the next starts.

---

## Phase 6: Convergence

- [X] T027 Keep the interest-saved annotation inside the plot, clear of the axis labels, axis title and callouts, when the Bank Schedule and the Actual and Forecast lines share an x range narrower than the label (one or a few Actual Balances with no forecast), with failing tests first, in `src/features/mortgages/chartGeometry.ts`, `chartGeometry.test.ts`, `BurnDownChart.tsx` and `BurnDownChart.test.tsx` per FR-007 and Edge Case "One Actual Balance only" (partial)

---

## Phase 7: Convergence

- [X] T028 Keep the interest-saved annotation clear of every line and callout when the lines are long enough to hold it but too close together, placing it under them, with failing tests first, in `src/features/mortgages/chartGeometry.ts`, `chartGeometry.test.ts`, `BurnDownChart.tsx` and `BurnDownChart.test.tsx` per FR-007 (partial)

---

## Phase 8: Convergence

- [X] T029 CRITICAL Describe the Forecast Assumptions box (rate and repayment at one smaller size, stays beside its icon in columns) in the stat card rule of `.claude/skills/clutch-ui-style/references/forms-components.md`, which still requires a large `text-2xl` number over a smaller line, and sync to `.github` per Constitution WEB-001 and Governance, FR-002 (contradicts)
- [X] T030 Add a card-level test that a paid off mortgage (an Actual Balance at or below $0) shows a dash for both Forecast Assumptions values, in `src/clutch-web/src/features/mortgages/LoanPayoffTimeline.test.tsx` per FR-002, FR-015 and Constitution ENG-001 (partial)
- [X] T031 Replace "Years Saved" and the old `PayoffBoxes` props with Forecast Assumptions (`summary`, `terms`, `currencyCode`) in `specs/043-amortization-burndown-redesign/contracts/burndown-ui.md`, add the forecast terms to `data-model.md` and correct the same-month row of `quickstart.md` per FR-002, US1/AC3 (partial)
- [X] T032 Run the quickstart gates, the independent security review and the UI compliance checklist for the Forecast Assumptions change and record the results in `specs/043-amortization-burndown-redesign/validation.md`, which has no record of it, per Constitution ENG-001, SEC-003, WEB-001 (missing)
