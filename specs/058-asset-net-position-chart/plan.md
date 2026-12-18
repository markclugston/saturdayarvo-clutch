# Implementation Plan: Asset Net Position Chart

**Branch**: `058-asset-net-position-chart` | **Date**: 2026-12-07 | **Spec**: [spec.md](spec.md)

## Summary

Add, per qualifying asset, a Dashboard card with a running net position line (income less expense, accumulated by month) and a Latest Valuation card beside it. The existing dashboard read gains `assetNetPositions`, worked out by a new pure domain calculation that applies each linked account's description rule (FR-004) to transactions in the asset's currency. Edit Asset gains two save rules in both server and UI: an income account needs a description (FR-003), and one account cannot be both income and expense on one asset (FR-013).

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`), including the dashboard read and Cash at Bank line chart (045, 046, 048, 049, 051) and asset cash flow rules (055–057).

**Feature-specific changes**:
- API: `GET /api/dashboard/cash-at-bank-delta` response gains `assetNetPositions` (`contracts/dashboard-api.md`). No new endpoint.
- Domain: new `Domain/Dashboard/AssetNetPosition.cs`, a pure calculation of qualifying assets, matching and months (`data-model.md`). Matching is done in memory with ordinal ignore-case `Contains`, never by SQL collation, so server results do not depend on the database collation.
- Assets save: two new rules in `AssetValidator` and `assetCashFlowRules.ts`, held equal by the parity samples (`contracts/assets-api.md`).
- UI: new net position chart and Latest Valuation card under the existing cards (`contracts/dashboard-ui.md`); the Cash at Bank line chart's hover panel is shared, not copied.
- No schema change, no migration, no new packages.

**Performance Goals**: Constitution defaults.

**Constraints**: Amounts exact to the currency's minor units (SC-001); only owned assets and accounts read (FR-011); response carries no ids or account data.

**Scale/Scope**: Dashboard (domain, service, response, page) and Assets save rules.

## Constitution Check

*Procedure: `clutch-constitution-check` skill.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only FR-001..FR-013; calculation in `Domain/Dashboard` free of HTTP and EF; UI only in clutch-web. | Review | Pass |
| DOT-001 | Yes | .NET 10 unchanged; calculation, rules and response covered by unit and integration tests. | Build, tests | Pass |
| DOT-002 | Yes | New EF Core read queries only (no schema change), filtered by owner; provider-backed endpoint tests cover owner isolation, currency exclusion and matching. | Independent query review, SQL Server integration tests | Pass |
| ENG-001 | Yes | Unit tests for the calculation and both validator rules; integration tests for the response and the PUT rejections; component tests for chart, panel, valuation card and Cash Flow Rules messages; e2e for US1–US4; parity samples extended. | Test tasks, quality gates | Pass |
| OPS-001 | Yes | Read log adds a count of asset charts only; existing `DashboardMetrics` read metric covers the new data; no migration. | Logging review | Pass |
| SEC-001 | Yes | Existing authorized endpoints; every query filtered by the signed-in owner; no new input on the dashboard read. | Independent security review | Pass |
| SEC-003 | Yes | Amounts and descriptions never logged; response limited to FR-011 fields, no ids or descriptions. | Security review | Pass |
| SEC-004 | Yes | FR-003 and FR-013 enforced in `AssetValidator` and `assetCashFlowRules.ts` with the same keys and messages, failing fields named; no gap to record. | Parity samples, validation tests in UI and server, security review | Pass |
| WEB-001 | Yes | Title Case titles; existing `Card`, chart axis, hover panel and amount formatting reused; keyboard, screen reader text, both themes, narrow screens. | Frontend gates, UI compliance checklist | Pass |
| Perf & Observability | Yes | Data arrives with the existing dashboard read and its progress state; existing read metric. | 500 ms feedback, OpenTelemetry metrics | Pass |

N/A: AUD-001 (no audit change: save rules only refuse, and refused saves write nothing), SEC-002 (no secrets).

Style guide sections: §2 (card layout, order, side by side on wide screens and stacked on narrow), §5 (line chart in `primary`, zero line, hover panel, stat card), §6 (tokens, both themes), §7–9 (Title Case, contrast, focus, assistive text, reduced motion), §4 (error message on the Cash Flow Rules fields). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

No list or table is added or changed (§12 not applicable): the hover panel is a transient tooltip for one point.

**Post-design re-check**: Pass.

## Project Structure

### Documentation (this feature)

```text
specs/058-asset-net-position-chart/
├── plan.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── dashboard-api.md
│   ├── dashboard-ui.md
│   └── assets-api.md
└── tasks.md
```

No `research.md`: Technical Context had no open unknowns.

### Source Code (files this feature touches)

```text
src/Clutch.API/
├── Domain/Dashboard/AssetNetPosition.cs          # NEW: qualifying test, matching, months, latest valuation
├── Domain/Assets/AssetValidator.cs               # FR-003, FR-013
├── Application/Dashboard/CashAtBankDeltaService.cs  # reads linked accounts, matching transactions, valuations; assetNetPositions
└── Api/Endpoints/DashboardEndpoints.cs           # unchanged route; response type only

tests/Clutch.API.Tests/
├── Unit/Dashboard/AssetNetPositionTests.cs       # NEW
├── Unit/Assets/AssetValidatorTests.cs
├── Integration/Dashboard/CashAtBankDeltaEndpointTests.cs, CashAtBankDeltaLoggingTests.cs
├── Integration/Assets/AssetUpdateTests.cs
└── ParitySamples.cs

src/clutch-web/src/
├── lib/api/schemas.ts                            # AssetNetPositionSchema
├── features/dashboard/
│   ├── DashboardPage.tsx                         # asset cards after existing cards
│   ├── AssetNetPositionChart.tsx (+ .test.tsx)   # NEW
│   ├── LatestValuationCard.tsx (+ .test.tsx)     # NEW
│   ├── CashAtBankBalanceChart.tsx                # hover panel moved to a shared component
│   ├── ChartHoverPanel.tsx                       # NEW (extracted, look and behaviour unchanged)
│   ├── DashboardPage.test.tsx, testSupport.ts
├── features/assets/
│   ├── assetCashFlowRules.ts (+ .test.ts)        # FR-003, FR-013
│   └── CashFlowRules.test.tsx
└── test/assetCashFlowRuleSamples.json            # new cases
src/clutch-web/e2e/dashboard.spec.ts, assets.spec.ts, style-guide.spec.ts
```

**Structure Decision**: Existing layout, following sibling files. The calculation sits beside `NetPosition.cs`, and the data joins the one dashboard read as 049's `netPositions` did.

## Complexity Tracking

None.
