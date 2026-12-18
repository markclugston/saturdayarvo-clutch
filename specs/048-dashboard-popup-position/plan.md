# Implementation Plan: Dashboard Popup Covers Hovered Point

**Branch**: `048-dashboard-popup-position` | **Date**: 2026-12-04 | **Spec**: [spec.md](spec.md)

## Summary

Move the Cash at Bank (End of Month) line chart's hover panel from beside the hovered point to centred over it, clamped inside the chart (FR-001, FR-002). clutch-web only: one change to the panel's `useLayoutEffect` placement in `CashAtBankBalanceChart.tsx`. What opens, holds and closes the panel is unchanged (FR-003, FR-005). Shape in [contracts/popup-position-ui.md](contracts/popup-position-ui.md).

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**:

- `CashAtBankBalanceChart.tsx`: the layout effect centres the panel on the hovered month's point (column middle, point `y`) and clamps it to the frame; the "whichever side has room" rule is removed. Keyboard focus already goes through the same `show` path, so FR-004 follows.
- Hold behaviour needs no new code: the panel is a child of the frame, not of a month, so the pointer moving onto it fires no frame `pointerleave` and no month `pointerenter`; the panel keeps default pointer events so it holds (clarification 2026-12-04).
- No API, schema, endpoint, package or token change.

**Unknowns**: None. No `research.md`.

**Performance Goals**: Constitution defaults.

**Constraints**: jsdom has no layout, so placement (SC-001, SC-002) is proven in the real browser by the dashboard Playwright integration test; component tests cover unchanged show, hold and hide behaviour.

**Scale/Scope**: One panel on one chart.

## Constitution Check

*GATE: passed before Phase 0; re-checked after Phase 1 — no change.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only the specified repositioning, in clutch-web; no new behaviour. | Review | Pass |
| ENG-001 | Yes | Playwright checks every month's point lies inside its panel and every panel lies inside the chart, including first, last, highest and lowest, by hover and by focus; component tests that hovering onto the panel keeps it and hovering a neighbour switches it. | Test tasks, quality gates | Pending |
| SEC-003 | Yes | Shows amounts the owner already receives; nothing logged or newly disclosed. | Security review | Pending |
| WEB-001 | Yes | TypeScript; panel content, tokens and styling unchanged; tooltip role, `aria-describedby`, focus and Escape unchanged; WCAG 2.2 AA in both themes. | Frontend gates, UI compliance checklist | Pending |

N/A: DOT-001, DOT-002, OPS-001 (no .NET, data access or migration change); AUD-001 (no audit records); SEC-001, SEC-004 (no endpoint, auth or input change); SEC-002 (no secrets); Perf & Observability (no new action or server operation).

Style guide sections: §9 (tooltip content on hover and focus, dismissable, hoverable and persistent — WCAG 1.4.13), §8 (no motion added), §6 (tokens unchanged, both themes). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

No list or table is added or changed (§12 not applicable).

## Project Structure

### Documentation (this feature)

```text
specs/048-dashboard-popup-position/
├── plan.md
├── quickstart.md
├── contracts/
│   └── popup-position-ui.md
└── tasks.md             # /speckit-tasks output
```

No `data-model.md`: no entity or schema change.

### Source Code (files this feature touches)

```text
src/clutch-web/src/features/dashboard/CashAtBankBalanceChart.tsx       # centred, clamped panel placement
src/clutch-web/src/features/dashboard/CashAtBankBalanceChart.test.tsx  # hold on panel, switch to neighbour
src/clutch-web/e2e/dashboard.spec.ts                                   # point inside panel, panel inside chart
```

**Structure Decision**: Existing layout; the change stays in the panel's existing layout effect.

## Complexity Tracking

None.
