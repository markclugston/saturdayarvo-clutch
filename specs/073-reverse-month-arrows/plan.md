# Implementation Plan: Budget Month Arrows, Heading And Breadcrumb

**Branch**: `073-reverse-month-arrows` | **Date**: 2026-12-13 | **Spec**: [spec.md](spec.md)

## Summary

Three front-end-only changes to the Budget page (feature 071). `MonthSelector` swaps which button steps which way: the left button (still `ChevronLeft`) moves to the next month, the right button (still `ChevronRight`) to the previous one, with names and disabled limits following. `BudgetPage` drops its category-derived heading and always renders "Budget". The Category Path breadcrumb moves out of `CategoryDetail` into the page header, under the heading, placed as [contracts/budget-header.md](contracts/budget-header.md) defines.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**: None beyond baseline. No API, schema, package or route change. UI changes only in `src/clutch-web/src/features/budget/`.

**Performance Goals**: Constitution defaults.

**Constraints**:
- Breadcrumb buttons keep `min-h-10 min-w-10` (FR-007); the gap is taken up with a negative vertical margin on the list so the visible text sits at the Accounts description's `mt-2` (contract).
- The month arrows stay in the header row; the breadcrumb lives in the heading's column, so the arrows' height cannot widen the gap.
- Keyboard order stays DOM order, left to right: Next Month, month name, Previous Month.

**Scale/Scope**: Three components, their unit tests and the Budget browser spec.

## Constitution Check

*Procedure: `clutch-constitution-check` skill.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only the three requested changes, all in clutch-web; no new feature. | Review | Pass |
| ENG-001 | Yes | Unit tests (`MonthSelector.test.tsx`, `BudgetPage.test.tsx`) and `e2e/budget-review.spec.ts` updated for arrow side, fixed heading and breadcrumb placement; selector run before commit. | Test tasks, `node scripts/affected-tests.mjs --run` | Pass |
| WEB-001 | Yes | Builds from `PageHeading` and existing button classes; Title Case names "Next Month"/"Previous Month"; 40px targets kept (WCAG 2.5.8); focus order left to right. | Lint, style-guide browser tests, UI compliance checklist | Pass |
| Perf & Observability | Yes | Month change keeps 071's immediate loading state; no new metric (UI only). | 500 ms feedback | Pass |

N/A: DOT-001 (no .NET change), DOT-002 (no data access), AUD-001 (no audit records), OPS-001 (no service or migration), SEC-001 (no endpoint or auth change), SEC-002 (no secrets), SEC-003 (no new data handling or disclosure), SEC-004 (no data entry).

Style guide sections: §2 (page layout and header spacing), §3 (breadcrumb navigation), §4 (icon buttons), §7 (heading and secondary text), §9 (accessible names, focus order, target size). No list or card changes (§12 and the card standard unaffected; the breadcrumb leaves the detail's stack, not a card). Gate: every item in `.claude/skills/clutch-ui-style/references/compliance-checklist.md`.

Post-design re-check: no change; all gates pass.

## Project Structure

### Documentation (this feature)

```text
specs/073-reverse-month-arrows/
├── plan.md
├── quickstart.md
├── contracts/
│   └── budget-header.md
└── tasks.md             # /speckit-tasks output
```

### Source Code (files this feature touches)

```text
src/clutch-web/src/features/budget/
├── MonthSelector.tsx          # swap button directions, names, limits
├── MonthSelector.test.tsx
├── BudgetPage.tsx             # fixed "Budget" heading; header column holds the breadcrumb
├── BudgetPage.test.tsx
├── CategoryPath.tsx           # new: the breadcrumb, moved out of CategoryDetail
└── CategoryDetail.tsx         # breadcrumb removed
src/clutch-web/e2e/
└── budget-review.spec.ts      # arrow side, heading, breadcrumb gap
```

**Structure Decision**: Existing layout. The breadcrumb becomes its own component beside `CategoryDetail` because both `BudgetPage` (render) and the path helpers in `budgetTree.ts` (data) are already in the folder; `BudgetPage` computes the path from the summary it already holds. No coverage-map entry needed: no new spec or feature folder.

## Complexity Tracking

None.
