# Validation: Net Position Trend Hover Panel

Run 2026-12-10 on branch `main` (uncommitted).

## T016 Quality gates

| Gate | Command | Result |
|---|---|---|
| .NET build | `dotnet build saturdayarvo-clutch.slnx -v q -clp:ErrorsOnly` | PASS (0 errors, 0 warnings) |
| .NET tests | `dotnet test tests/Clutch.API.Tests --no-build --filter "FullyQualifiedName~BalanceSheet"` (Docker-backed included) | PASS, 39 of 39 |
| NuGet vulnerabilities | `dotnet list saturdayarvo-clutch.slnx package --vulnerable --include-transitive` | 2 moderate transitive advisories (GHSA-47j5-f64q-w7xc) in `Clutch.API.Tests`: `Microsoft.AspNetCore.Identity.EntityFrameworkCore` and `Microsoft.Extensions.Identity.Core` 10.0.14. Not introduced by this feature (no package changed); not fixed here. |
| Lint | `npm run lint` | PASS |
| Typecheck | `npm run typecheck` | PASS |
| Unit and component | `npx vitest run src/features/balance-sheet src/features/dashboard src/lib/api` | PASS, 330 of 330 |
| Browser (mocked API) | `npx playwright test e2e/balance-sheet.spec.ts` | PASS, 24 of 24 (includes the 4 new panel tests and axe in both themes with the panel open) |
| Browser (style guide) | `npx playwright test --config playwright.style-guide.config.ts -g balance-sheet` | PASS, 28 of 28 (includes the new `balance-sheet-trend-hover`, both themes, 1024 and 1440) |
| Browser (Dashboard, real API) | `npx playwright test --config playwright.integration.config.ts e2e/dashboard.spec.ts` | PASS, 3 of 3 (T012: the asset chart's panel rows are asserted there; no assertion added) |
| Build | `npm run build` | PASS |
| Dependency audit | `npm audit --omit=dev` | PASS, 0 vulnerabilities |

Notes:

- `e2e/dashboard.spec.ts` runs only under `playwright.integration.config.ts`; `playwright.config.ts` ignores it. The quickstart's `playwright test e2e/dashboard.spec.ts` therefore finds no tests.
- A style-guide failure found during the run (`scrollable-region-focusable` on `balance-sheet-empty`) was fixed: with no month having data the scrolling region keeps `tabIndex={0}`; the contract and a component test record this.

## T015 UI compliance checklist

Both themes were run by the style-guide states and the axe test (panel open).

| Item | Result |
|---|---|
| Only tokens used | PASS (lint); panel and columns use `rounded-control`, `focus-visible:focus-ring`, existing `ChartHoverPanel` classes |
| No borders or divider lines on layout containers | PASS: none added |
| Transitions, durations, easing; reduced motion | PASS: none added; style-guide run uses reduced motion |
| Surface hierarchy | PASS: panel is the existing raised surface (`bg-raised`) over the card |
| Built from existing primitives | PASS: `Card`, `ChartHoverPanel`, `PanelRow` reused; `PanelRow` moved, unchanged |
| Floating labels | N/A: no form field |
| Title Case labels, headings | PASS: "Total Assets", "Total Liabilities", "Net Position"; table headers likewise |
| Formatted number fields | N/A: no entry field |
| Numbers right aligned | PASS: sr-only table amounts `text-right`; panel figures `tabular-nums` in the unchanged panel rows |
| Navigation behaviour unchanged | PASS: untouched |
| Dark theme: no pure black or pure white text | PASS: tokens only; style-guide run |
| Both themes verified | PASS: `balance-sheet-trend-hover` Light and Dark |
| WCAG 2.2 AA (axe), contrast | PASS: axe in both themes with the panel open (`balance-sheet.spec.ts`), and the style-guide states |
| Visible focus ring on every interactive element | PASS: month columns `focus-visible:focus-ring` with inset offset; empty-state region likewise |
| Status not conveyed by colour alone | PASS: no status colour; values are labelled text |
| Lists (four items) | N/A: no list added or changed; the sr-only table is a screen-reader rendering of the chart (plan, as in 064) |

## T014 Independent security review

Reviewed by a separate reviewer (the `dotnet-claude-kit:security-auditor` agent) against `clutch-security-review`: no findings at any severity.

- SEC-001: the endpoint is authorized; the new totals come from the same owner-scoped `MonthEndData.ReadAsync(ownerUserId, …)` trend already used for Net. No new query or endpoint.
- SEC-003: no logger calls added; the two existing log lines still carry counts and status codes only.
- SEC-004: no new input. The browser schema now validates both new amounts and requires the three totals to be null together.
- XSS: no `dangerouslySetInnerHTML`; server values reach the DOM only as React text and `aria-label` strings.
- Secrets and dependencies: none added or changed.
