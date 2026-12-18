# Implementation Plan: Left-Aligned Payoff Boxes

**Branch**: `054-payoff-boxes-left-align` | **Date**: 2026-12-06 | **Spec**: [spec.md](spec.md)

## Summary

Make the grid in `PayoffBoxes.tsx` left grouped with equal-width boxes and the gap used by `NetPositionCard.tsx` (FR-001 to FR-003). A layout-only change; contract in [contracts/payoff-boxes-layout.md](contracts/payoff-boxes-layout.md).

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**: None beyond baseline.

**Performance Goals**: Constitution defaults.

**Constraints**: FR-004.

**Scale/Scope**: One component and its tests.

## Constitution Check

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only the requested layout changes, inside clutch-web. | Review | PASS |
| ENG-001 | Yes | Component and browser tests cover the new layout. | Test tasks, `clutch-frontend` quality gates | PENDING |
| WEB-001 | Yes | Follows the dashboard's left grouping and gap; no new classes outside the tokens, no text or control changes. | Frontend gates, `clutch-ui-style/references/compliance-checklist.md` | PENDING |

N/A: DOT-001 (no C#), DOT-002 (no data access), AUD-001 (no audit), OPS-001 (no service change), SEC-001 (no endpoint, input or dependency), SEC-002 (no secrets or configuration), SEC-003 (display of existing data unchanged), SEC-004 (no data entry), Perf & Observability (no new action).

Style guide sections: §2, §3 (cards and layout), §4, §5 (stat cards), §8, §9 (wrapping, accessibility), §11 (checklist). No list or table changes.

Post-design re-check: unchanged.

## Project Structure

### Documentation (this feature)

```text
specs/054-payoff-boxes-left-align/
├── plan.md
├── quickstart.md
├── contracts/payoff-boxes-layout.md
└── tasks.md             # /speckit-tasks output
```

### Source Code (files this feature touches)

```text
src/clutch-web/
├── src/features/mortgages/PayoffBoxes.tsx
├── src/features/mortgages/PayoffBoxes.test.tsx     # last test asserts the old grid
└── e2e/
    ├── style-guide.spec.ts                          # box positions, wide and narrow
    └── style-guide.spec.ts-snapshots/               # baselines showing the boxes
```

**Structure Decision**: Existing layout, following sibling files.
