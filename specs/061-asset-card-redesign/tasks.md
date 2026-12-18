---

description: "Task list for 061-asset-card-redesign"
---

# Tasks: Asset Card Redesign

**Input**: `specs/061-asset-card-redesign/` (plan.md, spec.md, data-model.md, contracts/, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.

All paths below are under `src/clutch-web/` unless they start with `specs/` or `docs/`.

## Phase 2: Foundational (blocks all stories)

The pure derivation every section reads, and the spec's sample asset.

- [X] T001 [P] Add a sample asset with the spec US1/US2 figures (valuation 1594000, newest position -136356, debt -925815) to `src/features/dashboard/testSupport.ts`
- [X] T002 [P] Unit tests per quickstart.md "Expected" and data-model.md (spec figures, no months, no valuation, $0 valuation with and without debt, debt ≥ valuation, negative cash invested, half-away rounding of amounts and shares) in `src/features/dashboard/assetCardFigures.test.ts` (FR-004–FR-007, FR-013, SC-001)
- [X] T003 Implement `AssetCardFigures` per data-model.md (fields, Shares order, Rounding) on the decimal strings, following `netPositionChange.ts`, in `src/features/dashboard/assetCardFigures.ts` (FR-004–FR-007, FR-013)

**Checkpoint**: lint, typecheck and `assetCardFigures.test.ts` pass.

---

## Phase 3: User Story 1 - See At A Glance Whether The Asset Leaves Me Better Off (Priority: P1) 🎯 MVP

**Goal**: Card header with icon, title, "As of" and badge, then Total Cash Invested and Better Off By. | **Independent Test**: The spec sample shows "You Are Better Off", $136,356 and +$531,829.

- [X] T004 [P] [US1] Component tests per contracts/dashboard-ui.md "Parts" for Icon, Title, Subtitle, Badge, Total Cash Invested, Better Off By and Sentence (better, worse, no valuation, no months) in `src/features/dashboard/AssetCard.test.tsx` (FR-001–FR-005, FR-013, SC-002)
- [X] T005 [P] [US1] Component tests: each asset row renders `AssetCard`; the old tile test ids are gone, in `src/features/dashboard/DashboardPage.test.tsx` (FR-014)
- [X] T006 [US1] Create the card per contracts/dashboard-ui.md "Structure" with header, badge on `StatusChip` (as `ChangeBadge.tsx`) and the first two sections, stacking below md, in `src/features/dashboard/AssetCard.tsx` (FR-001–FR-005, FR-013, FR-015)
- [X] T007 [US1] Render `AssetCard` in `AssetRow` in `src/features/dashboard/DashboardPage.tsx`; delete `src/features/dashboard/AssetFigures.tsx` and `AssetFigures.test.tsx` per contracts/dashboard-ui.md "Removed" (FR-014)

**Checkpoint**: story's tests pass; phase gates per test cadence.

---

## Phase 4: User Story 2 - See How The Asset Is Owned Between Debt And Equity (Priority: P1)

**Goal**: Ownership Structure bar with Debt and Your Equity shares and amounts. | **Independent Test**: The spec sample shows a 58/42 bar, Debt 58% $925,815 and Your Equity 42% $668,185.

- [X] T008 [P] [US2] Component tests per contracts/dashboard-ui.md "Ownership Structure" and "Bar" (spec sample, no debt, $0 valuation, debt ≥ valuation with red negative equity, no valuation, bar `aria-label`) in `src/features/dashboard/AssetCard.test.tsx` (FR-006, FR-007, FR-013, SC-001)
- [X] T009 [US2] Add the Ownership Structure section per contracts/dashboard-ui.md, bar widths from `debtShare` / `equityShare`, in `src/features/dashboard/AssetCard.tsx` (FR-006, FR-007, FR-015)

**Checkpoint**: story's tests pass.

---

## Phase 5: User Story 3 - Follow Cash Invested Over Time (Priority: P2)

**Goal**: Chart heading row with the "Total As At" figure, and the chart restyled with a shaded area and "cash invested" wording. | **Independent Test**: Latest month Nov 2026 shows "Total As At Nov 2026: $136,356"; the newest point sits at −$136,356.

- [X] T010 [P] [US3] Component tests per contracts/dashboard-ui.md "Chart changes": `data-part="area"` per month, point `aria-label` and popup rows say Cash Invested / Income / Expense at full precision, no "Outlay" in text or aria, in `src/features/dashboard/AssetNetPositionChart.test.tsx` (FR-009–FR-011)
- [X] T011 [P] [US3] Component tests for the chart heading row (`asset-chart-total`): heading, "Total As At" with whole-unit amount, total omitted with no months, in `src/features/dashboard/AssetCard.test.tsx` (FR-008, FR-013)
- [X] T012 [US3] Add the shaded area, reword point labels and popup rows, and remove the chart's own title per contracts/dashboard-ui.md "Chart changes" in `src/features/dashboard/AssetNetPositionChart.tsx` (FR-009–FR-011)
- [X] T013 [US3] Add the horizontal divider and chart heading row above `AssetNetPositionChart` in `src/features/dashboard/AssetCard.tsx` (FR-008, FR-011)

**Checkpoint**: story's tests pass.

---

## Phase 6: User Story 4 - Understand Each Figure (Priority: P3)

**Goal**: An information icon on each of the four headings explains its figure. | **Independent Test**: Focusing the Better Off By icon by keyboard shows its tooltip; Escape closes it.

- [X] T014 [P] [US4] Component tests per contracts/dashboard-ui.md "Information icons": button name `About <heading>`, tooltip on hover and focus, closes on leave and Escape, in `src/features/dashboard/InfoTip.test.tsx` (FR-012, SC-005)
- [X] T015 [P] [US4] Component tests: each of the four headings has its `InfoTip` with the contract's tooltip text, in `src/features/dashboard/AssetCard.test.tsx` (FR-012)
- [X] T016 [US4] Create `InfoTip` on the existing `Tooltip` primitive with lucide `Info` per contracts/dashboard-ui.md in `src/features/dashboard/InfoTip.tsx` (FR-012, FR-015)
- [X] T017 [US4] Add `InfoTip` to the four section headings with the contract's texts in `src/features/dashboard/AssetCard.tsx` (FR-012)

**Checkpoint**: story's tests pass.

---

## Phase 7: Completion Gates

- [X] T018 Rewrite the asset card browser tests per quickstart.md "Expected" (spec figures, badge, narrow viewport stacking, info tooltip by keyboard, page text has no "Outlay") in `e2e/dashboard.spec.ts` (WEB-001, FR-001–FR-012, FR-015, SC-002, SC-004)
- [X] T019 Update the asset card and open popup states (both themes, focus, axe) and replace "Outlay" in `e2e/style-guide.spec.ts`; `pinnedLists` unchanged per plan.md (WEB-001, FR-011, SC-005)
- [X] T020 Point the asset card entry at `AssetCard.tsx` and `assetCardFigures.ts` in `.specify/docs/code-index.md` (ARC-001)
- [X] T021 Review the diff stays within FR-001–FR-015, derivation stays in `assetCardFigures.ts`, no server change (ARC-001)
- [X] T022 Independent security review of the full diff: amounts only displayed, nothing logged or sent (SEC-003, `clutch-security-review`)
- [X] T023 Validate every UI compliance checklist item and the screenshot layout in both themes and narrow screens; record each in `specs/061-asset-card-redesign/validation.md` (WEB-001, SC-003, SC-005, `clutch-ui-style`)
- [X] T024 Run quickstart.md commands, including the "outlay" search, and confirm dashboard progress and error states unchanged; record results in `specs/061-asset-card-redesign/validation.md` (ENG-001, Perf & Observability, SC-004)

---

## Dependencies & Execution Order

- Foundational → US1 → US2 → US3 → US4 → Completion Gates.
- T003 needs T002; T004, T008, T011 need T001; T006 needs T003; T007 needs T006.
- `AssetCard.tsx` (T006, T009, T013, T017) and `AssetCard.test.tsx` (T004, T008, T011, T015) are shared across stories: never run their tasks together.
- T017 needs T016; T018, T019 need T007, T012, T017.

## Parallel Opportunities

- Foundational: T001, T002
- US1: T004, T005
- US2: T008
- US3: T010, T011
- US4: T014, T015

## Implementation Strategy

MVP = Foundational + User Stories 1–2 (both P1); US3 then US4 follow. Each story must pass its own tests before the next starts.

## Phase 8: Convergence

- [X] T025 Restore the missing space in the chart month class (`rounded-controlfocus-visible:focus-ring` → `rounded-control focus-visible:focus-ring`) so each month keeps its rounded corners and visible focus ring, and add a test that a focused month carries `focus-visible:focus-ring`, in `src/features/dashboard/AssetNetPositionChart.tsx` and `AssetNetPositionChart.test.tsx` per FR-015, SC-005 (contradicts)
- [X] T026 Restore the missing space in the main panel class (`flexmin-h-0` → `flex min-h-0`) so the content panel stays a flex column that scrolls, keeping the added `relative`, in `src/components/ui/content-panel.tsx` per FR-015, plan: UI only, no regression outside the asset card (contradicts)
- [X] T027 Format the rounded whole-unit amount with `formatCurrencyAmount` instead of a separate `Intl.NumberFormat` in `wholeAmount`, keeping half-away-from-zero rounding and existing tests green, in `src/features/dashboard/assetCardFigures.ts` per data-model.md Rounding (partial)
- [X] T028 Rerun lint, typecheck, unit tests, `e2e/dashboard.spec.ts` and the style-guide dashboard and focus states after T025–T027 (the dashboard e2e was not rerun after the final chart change) and update the results in `specs/061-asset-card-redesign/validation.md` per T024, ENG-001, SC-005 (partial)
