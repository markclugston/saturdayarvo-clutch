# Implementation Plan: Dashboard Month Change Badges

**Branch**: `047-dashboard-month-change` | **Date**: 2026-12-04 | **Spec**: [spec.md](spec.md)

## Summary

Add a month-change badge to the Latest Month and Prior Month boxes on the Cash at Bank (End of Month) card, and make the boxes content-width and left aligned. clutch-web only: the change is the `delta` the Dashboard response already carries per month (`src/Clutch.API/Domain/Dashboard/CashAtBankDelta.cs`). The badge reuses `StatusChip` (success, danger, warning) and the existing `signedAmount` formatting. UI shape in [contracts/month-change-ui.md](contracts/month-change-ui.md).

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**:

- `MonthTotals.tsx`: boxes laid out as a wrapping, left-aligned row of content-width boxes; each box gains the badge and its "vs" line beside the amount.
- No API, schema, endpoint, package or token change. The Latest Month badge uses the last month's `delta`; the Prior Month badge uses the month before's `delta`, and is absent when the chart has only one month (FR-007).

**Unknowns**: None. No `research.md`.

**Performance Goals**: Constitution defaults.

**Constraints**: Dashboard still fits 1920×1080 without vertical scrolling (SC-003, existing style-guide test).

**Scale/Scope**: Two boxes per currency card.

## Constitution Check

*GATE: passed before Phase 0; re-checked after Phase 1 — no change.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only the specified badges and layout, in clutch-web; no new data or request. | Review | Pass |
| ENG-001 | Yes | Component tests for increase, decrease, no change, one-month chart (no Prior badge), accessible text and layout classes; style-guide states for the badges in both themes. | Test tasks, quality gates | Pending |
| SEC-003 | Yes | Shows amounts the owner already receives; nothing logged or newly disclosed. | Security review | Pending |
| WEB-001 | Yes | TypeScript; reuses `StatusChip` and tokens only; direction carried by icon, sign and screen-reader text as well as colour; Title Case unchanged; WCAG 2.2 AA in both themes. | Frontend gates, UI compliance checklist | Pending |

N/A: DOT-001, DOT-002, OPS-001 (no .NET, data access or migration change); AUD-001 (no audit records); SEC-001, SEC-004 (no endpoint, auth or input change); SEC-002 (no secrets); Perf & Observability (no new action or server operation).

Style guide sections: §5 (stat cards / information boxes, status via `StatusChip`, not colour alone), §6 (status tokens, both themes), §7–9 (contrast, assistive text, reduced motion), §2 (layout within the card). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

No list or table is added or changed (§12 not applicable).

## Project Structure

### Documentation (this feature)

```text
specs/047-dashboard-month-change/
├── plan.md
├── quickstart.md
├── contracts/
│   └── month-change-ui.md
└── tasks.md             # /speckit-tasks output
```

No `data-model.md`: no entity or schema change.

### Source Code (files this feature touches)

```text
src/clutch-web/src/features/dashboard/MonthTotals.tsx        # badges, content-width left-aligned boxes
src/clutch-web/src/features/dashboard/MonthTotals.test.tsx   # new: badge and layout tests
src/clutch-web/src/features/dashboard/DashboardPage.test.tsx # box text now includes the badge
src/clutch-web/e2e/style-guide.spec.ts                       # increase, decrease, no-change badge states, both themes
```

**Structure Decision**: Existing layout. Badge built from `components/ui/status-chip.tsx`; amount text from `signedAmount` in `features/dashboard/chartAxis.ts`; box pattern per `features/mortgages/PayoffBoxes.tsx`.

## Complexity Tracking

None.
