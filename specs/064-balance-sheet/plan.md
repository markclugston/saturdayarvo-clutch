# Implementation Plan: Balance Sheet Tab

**Branch**: `064-balance-sheet` | **Date**: 2026-12-10 | **Spec**: [spec.md](spec.md)

## Summary

A read-only "Balance Sheet" page, reached from a new navigation item below Dashboard, that shows the
month-end assets and liabilities behind the Dashboard Net Position card, line by line, with a Net Position
trend from the first data (at least 13 months) and an asset allocation ring. A new pure domain calculation (`BalanceSheet`) reuses
the 049/050 account value and Savings rules and the month-end series. It is served by one new
authenticated GET endpoint and drawn by a new `features/balance-sheet` area that reuses the Net Position
boxes, list parts and chart axis.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**:

- Domain: `BalanceSheet` calculation and records ([data-model.md](data-model.md)). No schema change, no migration.
- API: `GET /api/balance-sheet?asOf=` ([contracts/balance-sheet-api.md](contracts/balance-sheet-api.md)).
- Application: `BalanceSheetService` and `BalanceSheetMetrics` (new meter, registered in `TelemetryMeters`).
  The month-end reads `CashAtBankDeltaService` already makes move to a shared reader so both pages read the same rows.
- UI: navigation item, page, total boxes (shared with the Dashboard), two line lists, trend chart, allocation ring ([contracts/balance-sheet-ui.md](contracts/balance-sheet-ui.md)).
- Tokens: six categorical chart colours for the ring, both themes ([research.md](research.md) R2).
- No new packages.

**Performance Goals**: Constitution defaults. One request per page visit; at least 13 month ends per currency, from the first data.

**Resolved unknowns** ([research.md](research.md)): R1 line icons (assets have no type), R2 ring colours (too few chart tokens), R3 the response when there is no data.

**Constraints**: Totals equal the Dashboard Net Position card to the cent (spec FR-007, SC-002); lines add up to their totals (SC-003). Read-only (FR-012).

**Scale/Scope**: One page, one endpoint, one user's accounts and assets.

## Constitution Check

*Procedure: `clutch-constitution-check` skill.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Calculation is a pure domain class; HTTP in the endpoint, EF Core in the service, UI in clutch-web; only what the spec asks. | Review | Pass |
| DOT-001 | Yes | New C# in the existing .NET 10 project with unit and integration tests. | Build, tests | Pass |
| DOT-002 | Yes | New EF Core read queries (no writes, no schema change); the moved dashboard reads keep their shape. | Independent query review; SQL Server integration tests for the endpoint | Pass |
| ENG-001 | Yes | Tests for every behaviour: domain rules, endpoint, ownership, parity with Net Position, UI components, navigation, browser states. | Test tasks, quality gates | Pass |
| OPS-001 | Yes | Structured logs with counts and status codes only; no new health check needed (no new dependency); no migration. | Logging test, review | Pass |
| SEC-001 | Yes | Endpoint requires authorization and reads only the signed-in owner's rows; `asOf` validated as on the Dashboard. | Independent OWASP and dependency review | Pass |
| SEC-003 | Yes | Amounts, names and descriptions are financial data: never logged, never in errors or metric tags. | Security review, logging test | Pass |
| SEC-004 | Yes | The only input is `asOf`, set by the app (not user-entered); server validates it and a failure names `asOf`. | Endpoint validation tests, security review | Pass |
| WEB-001 | Yes | Built from primitives and list parts; Title Case; chart and bar accessible names; both themes; new tokens added in code first. | Lint, typecheck, vitest, style-guide browser tests, UI compliance checklist | Pass |
| Perf & Observability | Yes | Loading status shown at once; new meter with described outcome counter and duration histogram. | `MetricDescriptionTests`, 500 ms feedback via loading state | Pass |

N/A: AUD-001 (no audit records read or written), SEC-002 (no secrets).

Style guide sections: §2–3 (page, cards, side navigation), §4–5 (stat boxes, charts), §6 (tokens, new chart colours), §7–9 (Title Case, reduced motion, contrast, focus), §10 (token change), §12 (the Assets and Liabilities lists). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

Lists: the Assets and Liabilities cards are lists and follow §12 except for the four approved differences in Complexity Tracking. The Asset Allocation legend is a chart legend, not a list.

*Post-design re-check*: unchanged, all Pass.

## Project Structure

### Documentation (this feature)

```text
specs/064-balance-sheet/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── balance-sheet-api.md
│   └── balance-sheet-ui.md
└── tasks.md
```

### Source Code (files this feature touches)

```text
src/Clutch.API/
├── Domain/Dashboard/BalanceSheet.cs                  # new: pure calculation
├── Application/Dashboard/MonthEndData.cs             # new: shared owner-scoped month-end reads
├── Application/Dashboard/CashAtBankDeltaService.cs   # changed: uses MonthEndData
├── Application/Dashboard/BalanceSheetService.cs      # new: reads, calculates, maps to response
├── Application/Dashboard/BalanceSheetMetrics.cs      # new: meter
├── Application/Dashboard/AsOfDate.cs                 # new: the asOf rule shared by both requests
├── Application/TelemetryMeters.cs                    # changed: export the new meter
├── Api/Endpoints/BalanceSheetEndpoints.cs            # new
└── Program.cs                                        # changed: map endpoints, register service

tests/Clutch.API.Tests/
├── Unit/Dashboard/BalanceSheetTests.cs               # new
├── Unit/Dashboard/AsOfDateTests.cs                   # new (or extend CashAtBankDeltaRequestTests)
├── Integration/Dashboard/BalanceSheetEndpointTests.cs # new, SqlServer trait
└── Integration/Dashboard/BalanceSheetLoggingTests.cs  # new

src/clutch-web/
├── src/index.css                                     # changed: --chart-category-1..6, both themes
├── src/App.tsx                                       # changed: nav item and page
├── src/lib/api/schemas.ts                            # changed: BalanceSheetSchema
├── src/features/dashboard/NetPositionCard.tsx        # changed: boxes moved to PositionBoxes.tsx
├── src/features/dashboard/PositionBoxes.tsx          # new: shared total boxes
├── src/features/balance-sheet/api.ts                 # new: useBalanceSheet
├── src/features/balance-sheet/BalanceSheetPage.tsx   # new
├── src/features/balance-sheet/BalanceLinesCard.tsx   # new: Assets and Liabilities lists
├── src/features/balance-sheet/shareText.ts           # new: share percentage and bar width
├── src/features/balance-sheet/topLines.ts            # new: list lines, top 5 + Other
├── src/features/balance-sheet/NetPositionTrendChart.tsx # new
├── src/features/balance-sheet/AssetAllocationCard.tsx   # new: ring and legend
├── src/features/balance-sheet/allocationSegments.ts     # new: top 5 + Other
├── src/features/balance-sheet/*.test.ts(x)           # new
├── e2e/balance-sheet.spec.ts                         # new (mocked API)
├── e2e/navigation.spec.ts                            # changed
└── e2e/style-guide.spec.ts                           # changed: pinnedLists and states

.claude/skills/clutch-ui-style/references/lists.md    # changed: approved differences row (then sync to .github)
```

**Structure Decision**: Existing layout. The domain and application code sit in the `Dashboard` area beside `NetPosition`, whose month-end rules they share; the UI gets its own feature folder because it is its own page.

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| §12 difference: Assets and Liabilities lists have no visible column header row (screen-reader-only `th` headers kept) | Matches the referenced mockup | User approved 2026-12-10, choosing "Approve mockup as is" for: "no visible column header row" |
| §12 difference: each list's Total sits beside the card title, not in a raised footer row | Matches the referenced mockup | User approved 2026-12-10, choosing "Approve mockup as is" for: "shows the Total beside the card title instead of in a raised, semibold footer row" |
| §12 difference: the empty Liabilities card states the fact ("There are no liabilities at this month end.") instead of what to do next | Owing nothing needs no action | User approved 2026-12-10 in /speckit-analyze, choosing "Yes, apply fixes" for finding D1 |
| §12 difference: each list shows at most 6 rows, the 5 largest and an "Other" adding up the rest, so it never scrolls (not a pinned list) | Both cards and the charts fit one screen without scrolling | Requested by the user 2026-12-10 after review; recorded in `clutch-ui-style/references/lists.md` |
