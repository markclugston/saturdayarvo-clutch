# Implementation Plan: Net Position Trend Hover Panel

**Branch**: `066-net-position-trend-hover` | **Date**: 2026-12-10 | **Spec**: [spec.md](spec.md)

## Summary

The domain trend already holds each month's full `MonthEndNetPosition` (Total Assets, Total Liabilities, Net), calculated as the total boxes are (`BalanceSheet.Calculate`), but `BalanceSheetService` sends only Net. The trend item gains `totalAssets` and `totalLiabilities`, the web schema reads them, and `NetPositionTrendChart` gets focusable month columns over its plot so the Dashboard's `ChartHoverPanel` (048) can open over each point with the three figures. The screen-reader table gains the two columns.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**: Two additive fields on each `GET /api/balance-sheet` trend item ([contracts/balance-sheet-api.md](contracts/balance-sheet-api.md)); hover and focus panel on the Net Position Trend chart ([contracts/balance-sheet-ui.md](contracts/balance-sheet-ui.md)). No new endpoint, package, query or schema change; no domain calculation change.

**Performance Goals**: Constitution defaults. The panel opens from data already loaded.

**Constraints**: `ChartHoverPanel` placement, hold, dismissal and styling unchanged (FR-003); chart lines, points, labels, axis and the page's other cards unchanged.

**Scale/Scope**: At least 13 trend months per currency; one response record, one schema, two components (plus the panel row moved beside the panel).

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*
*Procedure: `clutch-constitution-check` skill.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only the requested panel; totals come from the existing domain trend, mapping stays in the service, all UI in clutch-web. | Review | PASS |
| DOT-001 | Yes | C# change in `BalanceSheetService.cs` only, covered by unit and endpoint tests. | Build, tests | PENDING |
| ENG-001 | Yes | Tests for: trend items carry the three totals (null together before the first data, latest equals the boxes, assets − liabilities = net); panel on hover and focus with month and three figures in order; no panel for a null month; Escape and pointer-leave close; panel stays inside the chart at the edges; sr-only table columns. | Test tasks, quality gates | PENDING |
| SEC-001 | Yes | Changed endpoint response only; totals come from the owner-scoped read already used (`MonthEndData.ReadAsync(ownerUserId, …)`); read-only, no new input. | Independent security review | PENDING |
| SEC-003 | Yes | Financial totals are returned only to their owner and never logged; the service log stays counts-only; errors unchanged. | Security review | PENDING |
| WEB-001 | Yes | Reuses `ChartHoverPanel` and the Dashboard panel rows; token classes only; Title Case labels; month columns keyboard-focusable with focus ring and accessible names; WCAG 2.2 AA in both themes. | Frontend gates (lint, typecheck, vitest, Playwright, style-guide e2e), UI compliance checklist | PENDING |
| Perf & Observability | Yes (marginal) | The panel shows at once from loaded data; no new service behaviour, so `BalanceSheetMetrics` are unchanged. | 500 ms feedback | PASS |

N/A: DOT-002 (no query or schema change: the read and calculation already produce the totals), AUD-001 (no audit records), OPS-001 (no new service, health check or migration; logging unchanged), SEC-002 (no configuration or secrets), SEC-004 (no data entry; `asOf` validation unchanged).

Style guide sections: §5 (charts, raised panel), §6 (tokens), §7 (tabular numbers, Title Case labels), §9 (focus ring, keyboard, accessible names, contrast in both themes). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

List: none added or changed. The sr-only table repeating the chart's values is a screen-reader rendering of the chart (as in 064), not a visible list under §12; it only gains columns.

## Project Structure

### Documentation (this feature)

```text
specs/066-net-position-trend-hover/
├── plan.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── balance-sheet-api.md
│   └── balance-sheet-ui.md
└── tasks.md             # /speckit-tasks output
```

### Source Code (files this feature touches)

```text
src/Clutch.API/Application/Dashboard/BalanceSheetService.cs   # BalanceSheetTrendItem gains TotalAssets, TotalLiabilities
tests/Clutch.API.Tests/Unit/Dashboard/BalanceSheetTests.cs     # trend totals per month (domain already holds them)
tests/Clutch.API.Tests/Integration/Dashboard/BalanceSheetEndpointTests.cs

src/clutch-web/src/lib/api/schemas.ts (+ schemas.test.ts)     # trend item totals
src/clutch-web/src/features/dashboard/ChartHoverPanel.tsx      # exports PanelRow, moved from AssetNetPositionChart
src/clutch-web/src/features/dashboard/AssetNetPositionChart.tsx # imports PanelRow
src/clutch-web/src/features/balance-sheet/NetPositionTrendChart.tsx (+ .test.tsx)
src/clutch-web/src/features/balance-sheet/testSupport.ts       # trendOf fills the totals
src/clutch-web/e2e/balance-sheet.spec.ts                       # hover, focus, Escape, edges, scroll
src/clutch-web/e2e/style-guide.spec.ts                         # trend fixture totals; panel open in both themes
```

**Structure Decision**: Existing layout, following `CashAtBankBalanceChart.tsx` and `AssetNetPositionChart.tsx` for the month columns and panel.

## Complexity Tracking

None.
