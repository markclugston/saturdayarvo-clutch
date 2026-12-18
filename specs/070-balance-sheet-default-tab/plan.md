# Implementation Plan: Balance Sheet As The First And Default Dashboard Tab

**Branch**: `070-balance-sheet-default-tab` | **Date**: 2026-12-11 | **Spec**: [spec.md](spec.md)

## Summary

Move Balance Sheet to the front of the Dashboard tab strip and make it the tab every Dashboard reset lands on (FR-001..003). Frontend only: reorder `TABS` in `DashboardTabs.tsx` and replace the two `'cash-at-bank'` resets in `App.tsx` (initial state, sign-in reset, Dashboard navigation) with one exported default-tab constant, so the default is stated in one place. Tests and e2e specs that assume the old order or the old landing tab are updated.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`). Do not restate them.

**Feature-specific changes**: None beyond baseline. No packages, schema, endpoints or new UI areas. Shapes in [contracts/dashboard-ui.md](contracts/dashboard-ui.md).

**Performance Goals**: Constitution defaults. Landing now fetches `GET /api/balance-sheet` instead of the Cash at Bank endpoint first; each tab already loads only when shown (067), so the request count on landing is unchanged.

**Constraints**:
- FR-004: no tab's content, states or behaviour changes; `DashboardTab` values, labels and icons stay as they are.
- e2e specs that land on `/` with a mocked API and expect Cash at Bank content (`dashboard-fit.spec.ts`, `navigation.spec.ts`, `style-guide.spec.ts` Dashboard checks) must choose the Cash at Bank tab first, or mock `/api/balance-sheet` where they now assert the landing tab.

**Scale/Scope**: 2 source files, about 8 test files.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*
*Procedure: `clutch-constitution-check` skill.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only the requested order and default change; UI stays in clutch-web, no domain or server change. | Review | Pass |
| ENG-001 | Yes | Unit tests (`DashboardTabs.test.tsx`, `DashboardPage.test.tsx`, `App.test.tsx`) and e2e (`navigation.spec.ts`, `dashboard.spec.ts`) assert the new order and every reset to Balance Sheet; all gates rerun on the final code. | Test tasks, quality gates ([quickstart.md](quickstart.md)) | Pass |
| WEB-001 | Yes | Existing tab strip primitive reused; Balance Sheet first in DOM order so it leads keyboard order and the scroll start at 320 px; labels keep Title Case. | Frontend gates, UI compliance checklist, `style-guide.spec.ts` axe run | Pass |
| Perf & Observability | Yes | No new action; Balance Sheet keeps its existing loading state, so landing gives feedback within 500 ms. | Existing loading-state tests | Pass |

N/A: DOT-001 (no .NET change), DOT-002 (no data access), AUD-001 (no audit records), OPS-001 (no server, logging or migration change), SEC-001 (no endpoint or auth change), SEC-002 (no secrets), SEC-003 (no new handling of financial data; the Balance Sheet endpoint is unchanged), SEC-004 (no data entry).

**Style guide sections**: §3 Navigation (tab strip order, current marking, horizontal scroll start), §9 Accessibility (keyboard order follows the visual order, `aria-current`, 320 px). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

**Lists**: none added or changed; §12 not engaged.

**Post-design re-check**: Pass, no change to the rows above.

## Project Structure

### Documentation (this feature)

```text
specs/070-balance-sheet-default-tab/
├── plan.md
├── quickstart.md
├── contracts/
│   └── dashboard-ui.md
└── tasks.md             # /speckit-tasks output
```

No `research.md` (no NEEDS CLARIFICATION) and no `data-model.md` (no entities or schema).

### Source Code (files this feature touches)

```text
src/clutch-web/src/features/dashboard/
├── DashboardTabs.tsx            # TABS order; export DEFAULT_DASHBOARD_TAB
├── DashboardTabs.test.tsx       # order, first tab, keyboard order
├── DashboardPage.test.tsx       # Harness default and "opens on" test
src/clutch-web/src/
├── App.tsx                      # initial state, sign-in reset, Dashboard navigation use DEFAULT_DASHBOARD_TAB
├── App.test.tsx                 # landing, sign-in reset and navigation reset show Balance Sheet
src/clutch-web/e2e/
├── navigation.spec.ts           # strip order and keyboard step; Balance Sheet mock if needed
├── dashboard.spec.ts            # "opens on" test now expects Balance Sheet (integration)
├── dashboard-fit.spec.ts        # choose Cash at Bank before measuring
└── style-guide.spec.ts          # Dashboard checks that expect Cash at Bank current choose it first
```

**Structure Decision**: Existing layout, following sibling files. No deviation.

## Complexity Tracking

None.
