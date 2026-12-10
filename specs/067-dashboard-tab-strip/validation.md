# Validation: Dashboard Tab Strip

Run 2026-12-10 on branch `main` (uncommitted). Frontend only: no .NET, API, schema or package change.

## T022 Quality gates

| Gate | Command | Result |
|---|---|---|
| Lint | `npm run lint` | PASS |
| Typecheck | `npm run typecheck` | PASS |
| Unit and component | `npx vitest run src/App.test.tsx src/App.errorBoundary.test.tsx src/features/dashboard src/features/balance-sheet src/features/mortgages` | PASS, 975 of 975 |
| Browser (mocked API) | `npx playwright test e2e/navigation.spec.ts e2e/balance-sheet.spec.ts e2e/mortgages.spec.ts` | PASS, 62 of 62 (after one fix below) |
| Browser (error boundary) | `npx playwright test e2e/error-boundary.spec.ts` | PASS, 8 of 8 |
| Browser (style guide) | `npx playwright test --config playwright.style-guide.config.ts -g "nav\|balance-sheet\|mortgage\|dashboard\|page-failed"` | PASS, 336 of 336 (includes the new `dashboard-tabs-*` states, both themes, 1024 and 1440) |
| Browser (Dashboard, real API) | `e2e/dashboard.spec.ts` | NOT RUN: needs `playwright.integration.config.ts` and the real API. The new test is written and lints. |

Notes:

- `balance-sheet.spec.ts` "fits the page with no vertical scroll at 1440 x 900" failed by 10 px once the strip replaced the page heading. Fixed by a `gap-2` flex column in `DashboardPage` and a screen-reader-only Dashboard `h1`; it now passes.
- Dashboard heading is visually hidden on request (`sr-only`), so the page still has one `h1`.
- The tab strip shows an icon per tab, on request: `$` (Cash at Bank), scale (Balance Sheet), landmark (Mortgages), as the old navigation items had.
- The 320 px strip states are covered by the mortgage-strip scroll tests' pattern, but a dedicated 320 px Dashboard strip scenario was not added.

## T021 UI compliance checklist

| Item | Result |
|---|---|
| Only tokens used | PASS (lint `clutch/style-tokens`); classes copied from `MortgageTabs` |
| No borders or divider lines on layout containers | PASS: none added |
| Transitions and reduced motion | PASS: none added |
| Built from existing primitives | PASS: `PageHeading`, `PageErrorBoundary`; strip mirrors `MortgageTabs` |
| Title Case labels | PASS: "Cash at Bank", "Balance Sheet", "Mortgages" |
| Keyboard reach and focus ring | PASS: `DashboardTabs.test.tsx`, `navigation.spec.ts`, `dashboard-tabs-focus` state |
| `aria-current` on the current tab; Dashboard current in the navigation | PASS |
| Axe, both themes | PASS: style-guide states run axe in Light and Dark |
| Icons decorative | PASS: `aria-hidden`, name comes from the text |

## T020 Security review (OWASP)

Not an independent reviewer: this agent reviewed its own diff, because it may not start subagents unasked. A separate reviewer is still owed to satisfy SEC-003.

Findings: none. The change moves client-side view state (`dashboardTab`) and renders existing pages inside a shell. No new input, request, endpoint, storage, `dangerouslySetInnerHTML` or secret. Tab values are a closed union rendered from a constant list. Sign-out resets the tab to `cash-at-bank`, and the shell is keyed by user, so no state carries to the next user.
