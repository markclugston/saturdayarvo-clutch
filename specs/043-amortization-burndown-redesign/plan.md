# Implementation Plan: Amortization Burndown Redesign

**Branch**: `043-amortization-burndown-redesign` | **Date**: 2026-12-01 | **Spec**: [spec.md](spec.md)

## Summary

Redesign the Burndown view of the Loan Payoff Timeline card: a subtitle, three information boxes, a restyled balance chart with callouts and an interest-saved annotation, and a payoff timeline. A new pure function derives the Payoff Summary ([data-model.md](data-model.md)) in the browser from the Bank Schedule and the Actual and Forecast Balances already loaded by `useActualBalances`; nothing is stored and no endpoint changes.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**:

- New pure module `payoffSummary.ts` (Payoff Summary, [data-model.md](data-model.md)) and its unit tests.
- New UI parts in `features/mortgages/`: information boxes and payoff timeline; `BurnDownChart.tsx` restyled (gradient areas, dashed forecast, dots, callouts, annotation, "Year" axis, dashed guides both ways, dashed legend sample). Shapes in [contracts/burndown-ui.md](contracts/burndown-ui.md).
- Chart colour tokens in `index.css` replaced for both themes (single series colours, area opacity; hatch tokens removed); box and badge tints from tokens. The Actual and Forecast lines share one area.
- `LoanPayoffTimeline` takes the current interest rate from `MortgagesPage` (`currentInterestRate`, `loanDraft.ts`) for the Today callout; the Actual Balances query is lifted from `BurnDownChart` to `LoanPayoffTimeline` so the boxes, chart and timeline share one result (still the one shared query, `actualBalances.ts`).
- No new packages, schema or endpoints.

**Unknowns**: none open. Interest on periods with a blank Actual Balance (R1) and unit conversion between Actual Balance amounts and Bank Schedule cents (R2) are resolved in [research.md](research.md).

**Performance Goals**: Constitution defaults; the summary is memoised with the plot so hovering redraws only the overlay (as today).

**Constraints**: Bank Schedule, Actual Balance and Forecast Balance values, the 042 forecast calculation, hover label, keyboard reading and Schedule view unchanged (spec Assumptions).

**Scale/Scope**: One card in clutch-web; up to the longest schedule the form allows (weekly, 30+ years).

## Constitution Check

*GATE: passed before Phase 0; re-checked after Phase 1 — no change.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only the specified boxes, chart and timeline; calculation is a pure module separate from the components; UI stays in clutch-web. | Review | Pass |
| ENG-001 | Yes | Unit tests for `payoffSummary.ts` (every spec edge case, hand-calculated values); component tests for boxes, chart callouts, timeline, dashes and text alternatives; e2e style-guide states for the redesigned card. | Test tasks, `npm run lint`, `typecheck`, `test`, `test:e2e`, `test:e2e:style-guide` | Pass |
| SEC-003 | Yes | Balances, savings and rates are rendered only in the signed-in user's page; nothing is logged, sent or stored. | Security review (`clutch-security-review`) | Pass |
| WEB-001 | Yes | TypeScript; tokens only; Title Case text; displayed box and callout figures left aligned, as constitution 1.12.0 allows (user decision, 2026-12-01); WCAG 2.2 AA in both themes; boxes expose label/value pairs. | Frontend gates, UI compliance checklist | Pass |

N/A: DOT-001 (no .NET change), DOT-002 (no data access), AUD-001 (no audit records), OPS-001 (no service or migration), SEC-001 (no endpoint, auth or input change), SEC-002 (no secrets), SEC-004 (no data entry), Perf & Observability (no new user-initiated action; display only).

Style guide sections: §2–3 (card layout), §5 (charts, stat cards), §6 (tokens, both themes), §7–9 (Title Case, reduced motion, contrast, assistive text). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

The §5 chart rule ("faint horizontal guides only") conflicted with FR-008 (vertical dashed year guides). Resolved by the user on 2026-12-01 ("update the style guide to match this style"): §5 Mortgage Burndown and the stat card pattern in `clutch-ui-style/references/forms-components.md` now describe this design. WEB-001 requires the code side in the same change: tasks must add the tokens in `index.css` and the contrast checks in `e2e/style-guide.spec.ts` that the updated guidance names.

No list or table is added or changed (§12 not applicable).

## Project Structure

### Documentation (this feature)

```text
specs/043-amortization-burndown-redesign/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── burndown-ui.md
└── tasks.md             # /speckit-tasks output
```

### Source Code (files this feature touches)

```text
src/clutch-web/src/index.css                                   # chart series and area tokens, both themes
src/clutch-web/src/features/mortgages/
├── payoffSummary.ts                                           # new: Payoff Summary
├── payoffSummary.test.ts                                      # new
├── PayoffBoxes.tsx                                            # new: three information boxes
├── PayoffBoxes.test.tsx                                       # new
├── PayoffTimeline.tsx                                         # new: Bank Schedule / Your Forecast bars
├── PayoffTimeline.test.tsx                                    # new
├── BurnDownChart.tsx                                          # restyle, callouts, annotation, axis title
├── BurnDownChart.test.tsx                                     # updated
├── chartGeometry.ts                                           # callout placement (non-overlapping, inside chart)
├── chartGeometry.test.ts                                      # updated
├── LoanPayoffTimeline.tsx                                     # subtitle, order, shared balances, rate prop
├── LoanPayoffTimeline.test.tsx                                # updated
└── MortgagesPage.tsx                                          # passes current interest rate
src/clutch-web/e2e/style-guide.spec.ts                         # redesigned Burndown in both themes
src/clutch-web/e2e/mortgages.spec.ts                           # boxes, timeline, behind-schedule dashes
.claude/skills/clutch-ui-style/references/forms-components.md # §5 Burndown and stat cards (updated in planning; synced to .github)
```

**Structure Decision**: Existing layout, following sibling files (`forecastBalances.ts` for the pure module, `CurrentInterestRate.tsx` for label/value markup).

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| Burndown uses vertical year guides, unlike other charts' horizontal-only guides. Approved by the user on 2026-12-01: "update the style guide to match this style". Recorded as a §5 exception for this chart. | FR-008 and the reference image require dashed vertical year guides | Horizontal-only guides would not match the reference image (SC-002) |
