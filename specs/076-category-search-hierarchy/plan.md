# Implementation Plan: Category Search Hierarchy

**Branch**: `076-category-search-hierarchy` | **Date**: 2026-12-19 | **Spec**: [spec.md](spec.md)

## Summary

The Budget screen category picker filters `pickerOptions` by name and drops non-matching parents. A new pure helper in `budgetTree.ts` keeps every match plus its ancestors, in tree order, and flags which options matched. `CategoryPicker` renders that list unchanged in style and starts the highlight on the first match (FR-005). Both entry points (row pill and bulk bar) share `CategoryPicker`, so FR-006 needs no per-site change.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**: Client-only change in `src/clutch-web/src/features/budget`. No new packages, schema, endpoints or UI areas. Helper and option shape: [contracts/category-picker.md](contracts/category-picker.md).

**Performance Goals**: Constitution defaults (filtering is in-memory over the loaded summary).

**Constraints**: Ancestors come from `BudgetCategory.parentId` in the already-loaded `BudgetReview`; a top-level category (`parentId === null`) is the "group". Matching rule unchanged (spec Assumptions).

**Scale/Scope**: Two source files, their unit tests, one browser test.

No NEEDS CLARIFICATION items: Phase 0 skipped, no `research.md`.

## Constitution Check

*Procedure: `clutch-constitution-check` skill.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only the requested filtering change, in clutch-web; no new styling, highlighting or settings. | Review | Pass |
| ENG-001 | Yes | Tests first: unit tests for the helper (scenarios 1–4, edge cases), picker tests (scenarios 5–7, current marking), one browser test covering row and bulk bar (FR-006); the existing "filters by name" expectation changes to the full chain. | Test tasks, `node scripts/affected-tests.mjs --run` | Pass (planned) |
| WEB-001 | Yes | TypeScript; same option markup, indentation and ARIA combobox/listbox pattern; `aria-activedescendant` follows the first-match highlight. | Frontend gates, UI compliance checklist | Pass (planned) |
| Perf & Observability | Yes | Selection feedback and progress unchanged; filtering is synchronous in memory. | 500 ms feedback | Pass |

N/A: DOT-001 (no .NET change), DOT-002 (no data access), AUD-001 (no audit records), OPS-001 (no service or migration), SEC-001 (no endpoint, auth or input handling change), SEC-002 (no secrets), SEC-003 (no new data shown or logged), SEC-004 (search text is a client-side filter, never submitted).

Style guide sections: §4 Form controls (search box), §5 Components (popover, listbox, 40px targets), §9 Accessibility. Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

The picker is a listbox, not a list or table under the list standard; its rows are unchanged, so no list deviation arises.

## Project Structure

### Documentation (this feature)

```text
specs/076-category-search-hierarchy/
├── plan.md
├── quickstart.md
├── contracts/category-picker.md
└── tasks.md             # /speckit-tasks output
```

No `research.md` (no open unknowns) and no `data-model.md` (no entity or schema change).

### Source Code (files this feature touches)

```text
src/clutch-web/src/features/budget/
├── budgetTree.ts              # add filterPickerOptions (contract)
├── budgetTree.test.ts         # helper unit tests, local multi-group fixture
├── CategoryPicker.tsx         # use filterPickerOptions; highlight starts on first match
└── CategoryPicker.test.tsx    # scenarios 5–7, current marking; update "filters by name"
src/clutch-web/e2e/
└── budget-review.spec.ts      # search shows the parent chain from a row and the bulk bar
```

**Structure Decision**: Existing layout, following sibling files. `sampleSummary` in `testSupport.ts` stays unchanged; multi-group and same-name cases use a fixture local to `budgetTree.test.ts`.

## Complexity Tracking

None.
