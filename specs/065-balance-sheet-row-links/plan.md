# Implementation Plan: Balance Sheet Row Links

**Branch**: `065-balance-sheet-row-links` | **Date**: 2026-12-10 | **Spec**: [spec.md](spec.md)

## Summary

Each Balance Sheet line already knows its asset or account inside the domain (`BalanceSheet.Ordered` sorts by it) but drops the id on the way out. The domain line and the API line item carry it (null for Savings), the web schema reads it, and `BalanceLinesCard` makes each line with an id a clickable row. `BalanceSheetPage` hands the click to `App.tsx`, which opens the asset through the existing Assets route or selects the account as the Accounts tab does, keeping the Balance Sheet underneath so Back returns to it (research R1).

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**: An additive `id` field on each `GET /api/balance-sheet` line ([contracts/balance-sheet-api.md](contracts/balance-sheet-api.md)); clickable Balance Sheet rows and open callbacks ([contracts/balance-sheet-ui.md](contracts/balance-sheet-ui.md)). No new endpoint, package or schema change.

**Performance Goals**: Constitution defaults. Opening is a client-side page change; the edit screen shows its own loading state as today.

**Constraints**: Figures, order, grouping and layout unchanged (FR-007). Back from an asset returns to the Balance Sheet: ~~NEEDS CLARIFICATION~~ resolved in research R1 (the spec's assumption did not match `App.tsx`).

**Scale/Scope**: At most 6 lines per list per currency; one domain record, one response record, one schema, two components, `App.tsx`.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*
*Procedure: `clutch-constitution-check` skill.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only the requested links; the id is added in the domain line, mapped in the service, and all UI stays in clutch-web. | Review | PASS |
| DOT-001 | Yes | C# changes in `BalanceSheet.cs` and `BalanceSheetService.cs`, covered by unit and endpoint tests. | Build, tests | PENDING |
| ENG-001 | Yes | Tests for: ids on asset and liability lines, null on Savings, ids in the JSON; clickable rows, Other and Savings not clickable, keyboard and accessible name; App opening asset and account, Back to the Balance Sheet. | Test tasks, quality gates | PENDING |
| SEC-001 | Yes | Changed endpoint response only; the ids come from the owner-scoped read already used (`MonthEndData.ReadAsync(ownerUserId, …)`), and the opened screens keep their own ownership checks. | Independent security review | PENDING |
| SEC-003 | Yes | Ids are not logged; the service log stays counts-only; no amounts or names added to logs or errors. | Security review | PENDING |
| WEB-001 | Yes | Rows built on `ListRow`/`ListCell` with token classes; Title Case unchanged; WCAG 2.2 AA via a real button per clickable row; approved §12 difference recorded below. | Frontend gates (lint, typecheck, vitest, Playwright, style-guide e2e), UI compliance checklist | PENDING |
| Perf & Observability | Yes (marginal) | A new user action that changes page in the client at once; no new service behaviour, so the existing `BalanceSheetMetrics` are unchanged. | 500 ms feedback via the edit screens' own loading states | PASS |

N/A: DOT-002 (no query or schema change: the read already selects ids), AUD-001 (no audit records), OPS-001 (no new service, health check or migration; logging unchanged), SEC-002 (no configuration or secrets), SEC-004 (no data entry or validation change).

Style guide sections: §9 (accessibility: focus ring, keyboard, accessible names), §12 (lists: row interaction is a difference, approved below), §5 (button primitive for the row's control). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

List: `balance-sheet/BalanceLinesCard.tsx` follows §12 and its approved 064 differences, plus the clickable-row difference approved below. Add it to the §12 Approved differences table in `clutch-ui-style/references/lists.md` (then run `.\.specify\tools\sync-agent-config.ps1 -From claude`).

## Project Structure

### Documentation (this feature)

```text
specs/065-balance-sheet-row-links/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── balance-sheet-api.md
│   └── balance-sheet-ui.md
└── tasks.md             # /speckit-tasks output
```

### Source Code (files this feature touches)

```text
src/Clutch.API/Domain/Dashboard/BalanceSheet.cs              # BalanceSheetLine gains Id
src/Clutch.API/Application/Dashboard/BalanceSheetService.cs  # BalanceSheetLineItem gains Id
tests/Clutch.API.Tests/Unit/Dashboard/BalanceSheetTests.cs
tests/Clutch.API.Tests/Integration/Dashboard/BalanceSheetEndpointTests.cs

src/clutch-web/src/lib/api/schemas.ts                        # line id
src/clutch-web/src/features/balance-sheet/topLines.ts        # Other has no id
src/clutch-web/src/features/balance-sheet/BalanceLinesCard.tsx (+ .test.tsx)
src/clutch-web/src/features/balance-sheet/BalanceSheetPage.tsx (+ .test.tsx)
src/clutch-web/src/App.tsx (+ App.test.tsx)                  # open asset / account, Back (R1)
src/clutch-web/e2e/balance-sheet.spec.ts                     # click through and Back

.claude/skills/clutch-ui-style/references/lists.md           # approved difference row (+ .github sync)
```

**Structure Decision**: Existing layout, following sibling files.

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| §12 list difference in `balance-sheet/BalanceLinesCard.tsx`: rows with an asset or account are clickable as a whole, with pointer and hover tint across the row (§12 has no clickable rows and no row hover tint). Approved by the user on 2026-12-10, choosing "Whole row clickable". | The spec asks for the lines themselves to open the asset or account. | Name-only button, and a §12 Edit button column: offered on 2026-12-10, the user chose the whole row. |
