# Implementation Plan: Dashboard Net Position Card

**Branch**: `049-dashboard-net-position` | **Date**: 2026-12-05 | **Spec**: [spec.md](spec.md)

## Summary

Add a Net Position card above each currency's Cash at Bank cards showing Total Assets, Total Liabilities and Net Position at the latest month end, with month-on-month change badges. A pure domain calculation (`Domain/Dashboard/NetPosition.cs`) works out the totals from account balances, available amounts and asset valuations; the existing Dashboard endpoint adds a `netPositions` list ([contracts/dashboard-api.md](contracts/dashboard-api.md)). clutch-web renders the card and works out change and percentage ([contracts/net-position-ui.md](contracts/net-position-ui.md)).

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**:

- Domain: new `NetPosition` calculation ([data-model.md](data-model.md)); the forward-reading month-end series moves out of `CashAtBankDelta.cs` into `MonthEndSeries.cs`, shared by both.
- Application: `CashAtBankDeltaService` also reads the owner's assets and their valuations dated on or before `asOf`, and returns `netPositions`. No new endpoint, input, package, migration or token.
- UI: `NetPositionCard.tsx`, `netPositionChange.ts`; badge extracted from `MonthTotals.tsx` to `ChangeBadge.tsx`; `DashboardPage.tsx` orders cards per currency.

**Unknowns**: Resolved in [research.md](research.md) (R1 asset-only currencies, R2 account with no balance, R3 valuation ties).

**Performance Goals**: Constitution defaults.

**Constraints**: charts keep their smallest height and the page scrolls when the screen is too short, as at 1920×1080 (FR-016, style-guide test); response adds only the three totals per currency and month (FR-017).

**Scale/Scope**: One card per currency, three boxes each.

## Constitution Check

*GATE: passed before Phase 0; re-checked after Phase 1 — no change.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only the specified card; calculation pure in Domain, queries in Application, UI in clutch-web; no month selector. | Review | Pass |
| DOT-001 | Yes | .NET 10 unchanged; new code builds and is tested. | Build, tests | Pending |
| DOT-002 | Yes | New EF Core read of `Assets`/`AssetValuations`, owner-filtered, no-tracking, no schema change. | Independent query review; SQL Server integration tests in `Integration/Dashboard/` | Pending |
| ENG-001 | Yes | Unit tests for every data-model rule and example; endpoint integration tests (ownership, mortgages, carry-forward, currencies, response shape); component tests for badge states, percentages, missing prior, empty state, ordering; style-guide states. | Test tasks, quality gates | Pending |
| OPS-001 | Yes | Existing read log gains a net position count only, no amounts; no migration. | Logging test (`CashAtBankDeltaLoggingTests`) | Pending |
| SEC-001 | Yes | Existing authorised endpoint; assets filtered by `OwnerUserId` like accounts. | Independent security review | Pending |
| SEC-003 | Yes | Only per-currency totals returned (FR-017); amounts never logged; errors unchanged. | Security review | Pending |
| SEC-004 | Yes | No new input; `asOf` validation unchanged and still tested. | Existing validation tests, security review | Pending |
| WEB-001 | Yes | TypeScript; existing primitives (`Card`, `StatusChip`) and tokens; direction by icon, sign and hidden word; Title Case; WCAG 2.2 AA in both themes. | Frontend gates, UI compliance checklist | Pending |
| Perf & Observability | Yes | Same single request, so the existing progress state and `DashboardMetrics` read metric cover it. | Existing metric test | Pending |

N/A: AUD-001 (no audit records); SEC-002 (no secrets).

Style guide sections: §2 (layout in the card, wrapping, fit to screen), §5 (stat boxes, `StatusChip`), §6 (status and chart tokens, both themes), §7–9 (typography, contrast, assistive text, reduced motion). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

No list or table is added or changed (§12 not applicable).

## Project Structure

### Documentation (this feature)

```text
specs/049-dashboard-net-position/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── dashboard-api.md
│   └── net-position-ui.md
└── tasks.md             # /speckit-tasks output
```

### Source Code (files this feature touches)

```text
src/Clutch.API/Domain/Dashboard/MonthEndSeries.cs              # new: series moved from CashAtBankDelta
src/Clutch.API/Domain/Dashboard/CashAtBankDelta.cs             # uses MonthEndSeries
src/Clutch.API/Domain/Dashboard/NetPosition.cs                 # new: types and calculation
src/Clutch.API/Application/Dashboard/CashAtBankDeltaService.cs # asset reads, netPositions in response, log count
tests/Clutch.API.Tests/Unit/Dashboard/NetPositionTests.cs      # new
tests/Clutch.API.Tests/Integration/Dashboard/CashAtBankDeltaEndpointTests.cs  # net position cases
tests/Clutch.API.Tests/Integration/Dashboard/CashAtBankDeltaLoggingTests.cs   # count, no amounts

src/clutch-web/src/lib/api/schemas.ts                          # NetPositionSchema
src/clutch-web/src/features/dashboard/ChangeBadge.tsx          # new: from MonthTotals, goodWhen prop
src/clutch-web/src/features/dashboard/MonthTotals.tsx          # uses ChangeBadge
src/clutch-web/src/features/dashboard/netPositionChange.ts     # new: change, percentage, status
src/clutch-web/src/features/dashboard/netPositionChange.test.ts
src/clutch-web/src/features/dashboard/NetPositionCard.tsx      # new
src/clutch-web/src/features/dashboard/NetPositionCard.test.tsx
src/clutch-web/src/features/dashboard/DashboardPage.tsx        # per-currency order, empty state
src/clutch-web/src/features/dashboard/DashboardPage.test.tsx
src/clutch-web/src/features/dashboard/testSupport.ts           # netPositions in fixtures
src/clutch-web/e2e/style-guide.spec.ts                         # card states, both themes, 1920×1080 fit
```

**Structure Decision**: Existing layout, following `CashAtBankDelta` (domain) and `MonthTotals` / `PayoffBoxes` (boxes). Seed script: no schema change, so `seed-data.sql` is unaffected.

## Complexity Tracking

None.
