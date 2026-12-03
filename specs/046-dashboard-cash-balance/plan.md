# Implementation Plan: Dashboard Cash At Bank Balance Chart

**Branch**: `046-dashboard-cash-balance` | **Date**: 2026-12-03 | **Spec**: [spec.md](spec.md)

## Summary

Add a second card per currency to Dashboard, directly below that currency's delta card, holding a line chart of the month-end cash at bank, and retitle the delta card. The API already returns each charted month's `total` (`specs/045-dashboard-cash-delta/contracts/cash-at-bank-delta-api.md`), over exactly the months the delta chart shows, so the line chart is a clutch-web change. FR-009 also changes the month-end calculation in `Domain/Dashboard/CashAtBankDelta.cs`; FR-010 changes `App.tsx`; FR-011 sizes the plots to the room in the content panel (`usePlotHeight.ts`) and reduces the totals boxes' padding. The line chart reuses the delta chart's amount axis, scroll layout and focus/hover pattern, with a month-and-value hover panel ([contracts/dashboard-ui.md](contracts/dashboard-ui.md)).

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `docs/code-map.md`).

**Feature-specific changes**:

- FR-009: an account's month-end value is its available amount, else its balance when not below zero, else zero. Reported account values stay as recorded, so the delta hover still shows the balance.
- No API shape, schema, endpoint, query or package change: `months[].total` in the existing `GET /api/dashboard/cash-at-bank-delta` response is the Month-End Total entity (FR-003, FR-004). No `data-model.md`.
- New `CashAtBankBalanceChart.tsx` in `features/dashboard/`; `DashboardPage.tsx` renders it per currency below the delta card and changes the titles (FR-001, FR-002, FR-007).
- The axis (zero always included, FR-008), month width and amount formatting move from `CashAtBankDeltaChart.tsx` into a shared `chartAxis.ts` used by both charts; the delta chart's behaviour is unchanged.

**Performance Goals**: Constitution defaults.

**Constraints**: Delta card unchanged apart from its title, FR-009 and FR-011 sizing (spec Assumptions); totals boxes not repeated on the new card; hover shows month and value only.

**Scale/Scope**: One extra card per currency over data already loaded.

## Constitution Check

*GATE: passed before Phase 0; re-checked after Phase 1 — no change.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only the specified card and title change; no point labels, totals or per-account breakdown beyond the spec; UI in clutch-web. | Review | Pass |
| ENG-001 | Yes | Component tests for the line chart (points from `total`, no first month, carry-forward value, negative and zero, single point, newest left, 12 in view and scroll, hover and focus, Escape) and page (titles, order per currency, empty states); e2e and style-guide states updated. | Test tasks, quality gates | Pending |
| SEC-003 | Yes | Shows only the owner's existing response data; nothing new logged or sent. | Security review | Pending |
| WEB-001 | Yes | TypeScript; tokens only; Title Case titles; each point focusable with month and value as its accessible name, hover panel on focus and dismissible with Escape (WCAG 2.2 AA, both themes); line and points distinguishable without colour alone. | Frontend gates, UI compliance checklist | Pending |
| DOT-001 | Yes | Domain-only calculation change on the existing target (FR-009). | Unit and endpoint tests, build | Pass |
| Perf & Observability | Yes | Shares the page's existing loading state and query; no new server read, so the existing `Clutch.API.Dashboard` meter covers it. | Component test for progress | Pending |

N/A: DOT-002 (no data access change), AUD-001 (no audit records), OPS-001 (no server or migration change), SEC-001 (no endpoint, auth or input change), SEC-002 (no secrets or configuration), SEC-004 (no entered or new client-supplied data).

Style guide sections: §2 (card layout and order), §5 (charts: line in `primary`, faint horizontal guides and zero line as the delta chart), §6 (tokens, both themes), §7–9 (Title Case, reduced motion, contrast, focus, assistive text). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

No list or table is added or changed (§12 not applicable): the hover panel is a transient tooltip for one point.

## Project Structure

### Documentation (this feature)

```text
specs/046-dashboard-cash-balance/
├── plan.md
├── quickstart.md
├── contracts/
│   └── dashboard-ui.md
└── tasks.md             # /speckit-tasks output
```

### Source Code (files this feature touches)

```text
src/clutch-web/src/features/dashboard/
├── chartAxis.ts                       # new: amount axis, tick text, month width, signed amount (moved from the delta chart)
├── CashAtBankDeltaChart.tsx           # uses chartAxis.ts; behaviour unchanged
├── CashAtBankBalanceChart.tsx         # new: line, points, scroll, hover panel
├── CashAtBankBalanceChart.test.tsx    # new
├── DashboardPage.tsx                  # second card per currency, titles
└── DashboardPage.test.tsx             # titles, card order, empty states
src/clutch-web/e2e/dashboard.spec.ts   # retitled delta card; line card values against the real API
src/clutch-web/e2e/style-guide.spec.ts # line card states, both themes
```

**Structure Decision**: Existing layout, following `CashAtBankDeltaChart.tsx` for SVG markup, scrolling and the hover panel.
