# Implementation Plan: Asset Card Redesign

**Branch**: `061-asset-card-redesign` | **Date**: 2026-12-08 | **Spec**: [spec.md](spec.md)

## Summary

Replace each Dashboard asset card's four figure tiles (058) with the screenshot's layout: a header with a house icon and a better/worse-off badge, three sections (Total Cash Invested, Better Off By, Ownership Structure) and the restyled Cash Invested Over Time chart. All figures are derived in the browser from the existing `assetNetPositions` data by one new pure module; no server change. "Outlay" is removed from the card, chart, popup and screen-reader text.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`), including the 058 asset card, chart and data (`specs/058-asset-net-position-chart/`).

**Feature-specific changes**:
- UI only, in `src/clutch-web/src/features/dashboard/`: new `assetCardFigures.ts` (pure derivation, `data-model.md`), new `AssetCard.tsx` replacing `AssetFigures.tsx`, new `InfoTip.tsx` (information icon on the existing `Tooltip` primitive), `AssetNetPositionChart.tsx` restyled and reworded (`contracts/dashboard-ui.md`).
- Icons from the existing `lucide-react` dependency; colours from existing tokens. No new packages, no API, schema or migration change.

**Performance Goals**: Constitution defaults.

**Constraints**: Figures exact to the whole unit against hand calculation (SC-001), derived from the decimal strings without float drift in the shown amounts; no "Outlay" on the Dashboard (SC-004).

**Scale/Scope**: One Dashboard card per asset.

Nothing needs clarification: the spec's clarifications settle every open point, so there is no `research.md`.

## Constitution Check

*Procedure: `clutch-constitution-check` skill.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only FR-001..FR-015; derivation in a pure module, UI only in clutch-web; no server change. | Review | Pass |
| ENG-001 | Yes | Unit tests for `assetCardFigures.ts` (spec figures, $0 valuation, no debt, debt ≥ valuation, negative cash invested, rounding); component tests for `AssetCard`, `InfoTip` and the chart (area, popup rows, aria text); e2e dashboard and style-guide updates; existing "Outlay" assertions rewritten. | Test tasks, quality gates (lint, typecheck, unit, e2e) | Pass |
| SEC-003 | Yes | Financial amounts are only displayed from the existing owner-scoped response; nothing logged or newly sent; no new data in the response. | Security review | Pass |
| WEB-001 | Yes | Title Case labels; existing `Card`, `StatusChip`, `Tooltip`, chart axis and hover panel reused; tokens only; keyboard, screen reader text, both themes, narrow-screen stacking; displayed amounts may be left aligned. | Frontend gates, UI compliance checklist | Pass |
| Perf & Observability | Yes | Data arrives with the existing dashboard read and its progress state; existing read metric; nothing new to measure. | 500 ms feedback, OpenTelemetry metrics | Pass |

N/A: DOT-001 (no .NET change), DOT-002 (no data access change), AUD-001 (no audit), OPS-001 (no server, logging or migration change), SEC-001 (no endpoint or auth change), SEC-002 (no secrets), SEC-004 (no data entry).

Style guide sections: §2 (card header, sections side by side on wide screens and stacked on narrow), §5 (stat figures, status chip badge, line chart with area, hover panel, tooltip), §6 (tokens, both themes, success/danger and chart colours), §7–9 (Title Case, contrast, focus, assistive text, reduced motion). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

No list or table is added or changed (§12 not applicable): the Ownership Structure labels and the hover panel are figure pairs, not lists.

**Post-design re-check**: Pass.

## Project Structure

### Documentation (this feature)

```text
specs/061-asset-card-redesign/
├── plan.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── dashboard-ui.md
└── tasks.md
```

### Source Code (files this feature touches)

```text
src/clutch-web/src/features/dashboard/
├── assetCardFigures.ts (+ .test.ts)          # NEW: data-model.md derivations
├── AssetCard.tsx (+ .test.tsx)               # NEW: header, badge, three sections, chart heading row
├── InfoTip.tsx (+ .test.tsx)                 # NEW: information icon button with Tooltip
├── AssetFigures.tsx (+ .test.tsx)            # REMOVED (replaced by AssetCard)
├── AssetNetPositionChart.tsx (+ .test.tsx)   # area, wording, popup rows
├── DashboardPage.tsx (+ .test.tsx)           # AssetRow renders AssetCard
└── testSupport.ts                            # sample asset for the spec figures
src/clutch-web/e2e/dashboard.spec.ts, style-guide.spec.ts
.specify/docs/code-index.md                              # pointer for the asset card
```

**Structure Decision**: Existing layout, following sibling files: `assetCardFigures.ts` follows `netPositionChange.ts`, the badge follows `ChangeBadge.tsx` on `StatusChip`.

## Complexity Tracking

None.
