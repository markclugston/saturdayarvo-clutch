# Validation: 070 Balance Sheet Default Tab

Run from `src/clutch-web` on the final code. The diff reorders `TABS`, exports `DEFAULT_DASHBOARD_TAB` and uses it for the three resets in `App.tsx`, plus tests. No styling, markup or server change.

## Quickstart commands (T015, rerun after T016)

Rerun on the final code after T016 (convergence) added the first-load and sign-in reset page assertions to `App.test.tsx`. The rerun found the T009 320 px check failing in the `dashboard-tabs-properties at 320 px` states (both themes, desktop-1024 and desktop-1440): choosing Properties scrolls the strip, so Balance Sheet was out of view. The check now resets the strip's scroll to its start before asserting Balance Sheet is visible, then every gate below was rerun.

| Command | Result |
|---|---|
| `npm run lint` | PASS (0 warnings) |
| `npm run typecheck` | PASS |
| `npx vitest run src/features/dashboard src/App.test.tsx src/App.errorBoundary.test.tsx` | PASS, 16 files, 223 tests |
| `npx playwright test e2e/navigation.spec.ts e2e/dashboard-fit.spec.ts e2e/balance-sheet.spec.ts` | PASS, 64 tests |
| `npx playwright test --config playwright.style-guide.config.ts -g "dashboard\|balance-sheet"` | PASS, 132 tests (every state that opens the Dashboard or Balance Sheet) |
| `npx playwright test --config playwright.integration.config.ts e2e/dashboard.spec.ts` | PASS, 4 tests |
| `npm run build` | PASS |
| `npm audit --omit=dev` | PASS, 0 vulnerabilities |
| `git grep -n "'cash-at-bank'" -- src/clutch-web/src/App.tsx` | No matches |

Also run during convergence: `e2e/error-boundary.spec.ts`, `e2e/startup.spec.ts`, `e2e/accounts-validation.spec.ts` and `e2e/assets.spec.ts`, which land on the Dashboard: PASS, 40 tests.

## UI compliance checklist (T012)

| Item | Result |
|---|---|
| Tokens only | PASS: no style change; lint clean |
| No layout borders | PASS: no markup change |
| Motion within allowed set | PASS: unchanged |
| Surface hierarchy | PASS: unchanged |
| Existing primitives | PASS: tab strip untouched apart from order |
| Floating labels, Title Case, formatted fields, right alignment, lists (§12) | N/A: no forms or lists changed; tab labels remain Title Case |
| Navigation expand/collapse unchanged | PASS: `navigation.spec.ts` |
| Dark theme surfaces | PASS: style-guide checks, both themes |
| Both themes verified | PASS: style-guide states run in Light and Dark |
| WCAG 2.2 AA (axe) and contrast, both themes | PASS: style-guide `dashboard-tabs-*` states, also at 320 px |
| Visible focus ring | PASS: `dashboard-tabs-focus` |
| Status not by colour alone | N/A: unchanged |

## Gates

- T011: `dashboard.spec.ts` (opens on Balance Sheet) and `navigation.spec.ts` pass.
- T013: landing now loads the Balance Sheet instead of Cash at Bank, one read either way, so there is no extra request. The loading state is the existing Balance Sheet one (`balance-sheet-loading` state passes). Not timed separately against the 500 ms figure.
- T014: diff is order, default and tests only (ARC-001). No domain or server change.
