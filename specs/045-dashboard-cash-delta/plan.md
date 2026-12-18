# Implementation Plan: Dashboard Cash At Bank Delta

**Branch**: `045-dashboard-cash-delta` | **Date**: 2026-12-03 | **Spec**: [spec.md](spec.md)

## Summary

Add a Dashboard page, reached from a new navigation item above Accounts, holding the "Cash At Bank Delta" bar chart. A new read-only endpoint works out, per currency, each month-end value of every owned account (available amount first, else transaction balance, carried forward) and the monthly change in their total ([data-model.md](data-model.md)). clutch-web draws the bars as SVG, 12 months in view, scrolling horizontally for older months, with a per-account hover panel. No schema change.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**:

- New endpoint `GET /api/dashboard/cash-at-bank-delta?asOf=yyyy-MM-dd` ([contracts/cash-at-bank-delta-api.md](contracts/cash-at-bank-delta-api.md)), authorised, owner-scoped through the user's accounts.
- New pure domain module for the month-end and delta calculation, independent of EF and HTTP; a service reads owned accounts, their balance-bearing transactions and available amounts with `AsNoTracking` projections (new queries, no schema change).
- New meter `Clutch.API.Dashboard` (read outcome and duration), registered in `Program.cs`.
- New clutch-web feature `features/dashboard/` (page, chart, hover panel, query hook) and response schema in `lib/api/schemas.ts`; "Dashboard" navigation item above Accounts in `App.tsx`. UI shapes in [contracts/dashboard-ui.md](contracts/dashboard-ui.md).
- No new packages.

**Unknowns**: which date ends the current month — resolved in [research.md](research.md) (R1).

**Performance Goals**: Constitution defaults (progress within 500 ms, SC-004).

**Constraints**: Balances are never derived from transaction amounts; nothing is stored; the sign-in landing page stays Accounts (spec Assumptions).

**Scale/Scope**: All of one user's accounts and their full history; one chart per currency.

## Constitution Check

*GATE: passed before Phase 0; re-checked after Phase 1 — no change.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only the specified page and chart; calculation is a pure domain module, the service handles data access, the endpoint only HTTP; UI in clutch-web. | Review | Pass |
| DOT-001 | Yes | New C# in the existing .NET 10 API project. | `dotnet build`, `dotnet test` | Pending |
| DOT-002 | Yes | EF Core projections only, filtered to the owner's accounts; no schema change; month-end rules covered by SQL Server–backed integration tests. | Independent query review, `Category=SqlServer` tests | Pending |
| ENG-001 | Yes | Unit tests for every spec edge case of the calculation (hand-calculated values, SC-002); integration tests for the endpoint (ownership, validation, currencies); component tests for page, chart, scroll and hover; e2e navigation and style-guide states. | Test tasks, quality gates | Pending |
| OPS-001 | Yes | Structured logs for read and rejection without amounts or ids beyond the existing pattern; no migration; existing health checks unchanged. | Review | Pending |
| SEC-001 | Yes | Endpoint requires authorisation, reads only the caller's accounts; `asOf` validated on the server via `QueryValue`, ProblemDetails naming the field. | Independent security review, dependency review | Pending |
| SEC-003 | Yes | Balances returned only to their owner; never logged or put in error responses. | Security review | Pending |
| SEC-004 | Yes | `asOf` is client-supplied, not user-entered: the server validates it (valid date, within the window of R1) and names the field on failure; there is no UI entry, so no UI validation applies. | Validation tests on the server, security review | Pending |
| WEB-001 | Yes | TypeScript; tokens only; Title Case; increases and decreases by position against the zero line and a signed text label, not colour alone; each bar focusable with its amount as text and the hover panel also shown on focus, dismissible with Escape (WCAG 2.2 AA, both themes). | Frontend gates, UI compliance checklist | Pending |
| Perf & Observability | Yes | Loading state shown at once; new meter for the read. | Component test for progress; meter registered | Pending |

N/A: AUD-001 (no audit records), SEC-002 (no secrets or configuration).

Style guide sections: §2 (page and card layout), §3 (new navigation item, Lucide icon, behaviour unchanged), §5 (charts: `primary`/`accent-navy`, faint horizontal guides only; Button for Retry), §6 (tokens, both themes), §7–9 (Title Case, reduced motion, contrast, focus, assistive text). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

No list or table is added or changed (§12 not applicable): the hover panel is a transient tooltip for one bar, not a list.

## Project Structure

### Documentation (this feature)

```text
specs/045-dashboard-cash-delta/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── cash-at-bank-delta-api.md
│   └── dashboard-ui.md
└── tasks.md             # /speckit-tasks output
```

### Source Code (files this feature touches)

```text
src/Clutch.API/Domain/Dashboard/CashAtBankDelta.cs                 # new: pure month-end and delta calculation
src/Clutch.API/Application/Dashboard/CashAtBankDeltaService.cs     # new: owned data reads, asOf validation, logging
src/Clutch.API/Application/Dashboard/DashboardMetrics.cs           # new: meter
src/Clutch.API/Api/Endpoints/DashboardEndpoints.cs                 # new: GET endpoint
src/Clutch.API/Program.cs                                          # map endpoints, add meter
src/Clutch.API/Infrastructure/DependencyInjection.cs               # register service
tests/Clutch.API.Tests/Unit/Dashboard/CashAtBankDeltaTests.cs      # new
tests/Clutch.API.Tests/Integration/Dashboard/CashAtBankDeltaEndpointTests.cs  # new
src/clutch-web/src/lib/api/schemas.ts                              # response schema
src/clutch-web/src/features/dashboard/
├── api.ts                                                         # new: query hook
├── DashboardPage.tsx                                              # new
├── CashAtBankDeltaChart.tsx                                       # new: bars, axis, scroll, hover panel
└── *.test.ts(x)                                                   # new
src/clutch-web/src/App.tsx                                         # Dashboard nav item and page
src/clutch-web/e2e/navigation.spec.ts                              # Dashboard above Accounts
src/clutch-web/e2e/dashboard.spec.ts                               # new: real-API journey
src/clutch-web/e2e/style-guide.spec.ts                             # Dashboard states, both themes
```

**Structure Decision**: Existing layout, following sibling files (`PeriodBalanceService.cs` and `Domain/Mortgages/PeriodBalances.cs` for the service and pure calculation, `AvailableBalanceEndpoints.cs` for the endpoint, `BurnDownChart.tsx` for SVG chart markup).
