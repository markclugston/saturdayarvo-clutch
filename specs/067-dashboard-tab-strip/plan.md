# Implementation Plan: Dashboard Tab Strip

**Branch**: `067-dashboard-tab-strip` | **Date**: 2026-12-10 | **Spec**: [spec.md](spec.md)

## Summary

Dashboard becomes a shell with no page heading (user decision, convergence): a `nav` tab strip (Cash at Bank, Balance Sheet, Mortgages) modelled on `MortgageTabs.tsx`, and the chosen tab's content. Today's Dashboard body becomes the Cash at Bank tab; `BalanceSheetPage` and `MortgagesPage` render inside the shell unchanged apart from the Balance Sheet page heading (FR-010). `App.tsx` replaces `showBalanceSheet` / `showMortgages` with one Dashboard tab value and drops the two navigation items. Frontend only; no API or data change.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`). Do not restate them.

**Feature-specific changes**:
- New UI: `DashboardTabs` tab strip and a `CashAtBankTab` body split out of `DashboardPage` (shapes in [contracts/dashboard-tabs.md](contracts/dashboard-tabs.md)).
- `App.tsx`: one `dashboardTab` state in place of `showBalanceSheet` and `showMortgages`; `PrimaryNavigation` loses Balance Sheet and Mortgages (FR-005).
- `BalanceSheetPage`: page heading removed, section labelled "Balance Sheet" for assistive technology; "As of" subtitle kept.
- No packages, endpoints, schema or migrations.

**Performance Goals**: Constitution defaults (tab change is a local state change).

**Constraints**:
- Tab state stays at the root URL; it sits underneath Assets like `showBalanceSheet` does today, so Back from an asset returns to the Balance Sheet tab (FR-009, 065 R1).
- Every tab change goes through `useUnsavedChanges().run` (FR-008).
- With no `PageHeading`, nothing moves focus on mount (user decision: a tab focused on load showed its focus ring). Tab changes keep the shell mounted, so focus stays on the chosen tab.
- `usePlotHeight` measures from the Cash at Bank content element to `main`; the strip above it must be inside that measured layout (no change to the hook expected).
- A tab's load error and render crash stay inside that tab: the shell wraps tab content in a `PageErrorBoundary` keyed by tab, so the strip survives and changing tab clears the error.

**Scale/Scope**: 3 tabs; about 6 source files and their tests.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | UI-only change in clutch-web; no feature beyond the spec. | Review | Pass |
| ENG-001 | Yes | Vitest for `DashboardTabs`, `DashboardPage` shell, `BalanceSheetPage` heading and `App` navigation; Playwright for navigation, dashboard, balance-sheet and mortgages flows through the new tabs. | Test tasks, lint, typecheck, relevant tests | Pass (planned) |
| SEC-003 | Yes | Same owner-scoped financial data, same queries; nothing new logged or shown in errors. | Security review | Pass (planned) |
| WEB-001 | Yes | Reuses the mortgage tab-strip pattern and tokens; Title Case labels; WCAG 2.2 AA in both themes; no list added or changed. | Frontend gates, UI compliance checklist, style-guide browser spec | Pass (planned) |

N/A: DOT-001 (no .NET change), DOT-002 (no data access change), AUD-001 (no audit records), OPS-001 (no service, logging or migration change), SEC-001 (no endpoint or auth change), SEC-002 (no secrets), SEC-004 (no data entry added or changed), Perf & Observability (no new user action needing progress; no server metrics).

**Style guide sections**: §3 Navigation (left navigation items, current marking), §5 Components (tab strips), §7 Typography (single `h1`, Title Case), §9 Accessibility (keyboard, focus, `aria-current`, contrast in both themes, 320 px). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

**Lists**: none added or changed; §12 not engaged.

*Post-design re-check*: contracts add no endpoint, data or list; all rows still Pass.

## Project Structure

### Documentation (this feature)

```text
specs/067-dashboard-tab-strip/
├── plan.md
├── quickstart.md
├── contracts/
│   └── dashboard-tabs.md
└── tasks.md             # /speckit-tasks output
```

No `research.md` (no NEEDS CLARIFICATION) and no `data-model.md` (no entities or schema).

### Source Code (files this feature touches)

```text
src/clutch-web/src/
├── App.tsx                                   # dashboardTab state, nav items, render, sign-out reset
├── App.test.tsx                              # navigation lists 4 items; Dashboard current on every tab
├── features/dashboard/
│   ├── DashboardPage.tsx                     # shell: region, DashboardTabs, tab content
│   ├── DashboardPage.test.tsx
│   ├── DashboardTabs.tsx                     # new, beside MortgageTabs pattern
│   ├── DashboardTabs.test.tsx                # new
│   └── CashAtBankTab.tsx                     # new: today's Dashboard body
├── features/balance-sheet/
│   ├── BalanceSheetPage.tsx                  # heading removed (FR-010)
│   └── BalanceSheetPage.test.tsx
src/clutch-web/e2e/
├── navigation.spec.ts                        # 4 navigation items, tab strip, Back to Balance Sheet tab
├── dashboard.spec.ts
├── balance-sheet.spec.ts                     # reached through Dashboard tab
├── mortgages.spec.ts                         # reached through Dashboard tab; unsaved prompt on tab change
└── style-guide.spec.ts                       # Dashboard tab strip states, both themes, 320 px
```

**Structure Decision**: Existing layout, following sibling files. `DashboardTabs` follows `features/mortgages/MortgageTabs.tsx`; no shared tab primitive is extracted (two tab strips with different items and Add behaviour).

## Complexity Tracking

None.
