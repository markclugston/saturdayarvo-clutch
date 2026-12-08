# Validation: Asset Card Redesign

## Quality gates (src/clutch-web)

| Gate | Result |
|---|---|
| `npm run lint` | Pass |
| `npm run build` (includes the TypeScript compiler) | Pass (existing chunk size warning) |
| `npx vitest run` | Pass: 102 files, 2519 tests |
| `e2e/dashboard.spec.ts` (integration config) | Pass: 3 tests |
| Style guide, dashboard and pinned-list tests (after the `ContentPanel` change) | 343 of 344 passed. `available-balances card stops with a margin` [Dark, 1024] failed once, then passed on all repeated runs (12 of 12): intermittent |
| Style guide, `-g "import"` (screens that use `StatusChip`) | Pass: 106 tests |
| `npm audit --omit=dev` | Pass: 0 vulnerabilities |
| `outlay` search (SC-004) | Pass: only in assertions that it is absent |

After the chart shading became one shape: dashboard unit tests (148), lint, typecheck and the
dashboard style-guide tests (84) pass. `e2e/dashboard.spec.ts` was **not rerun**: the user's running
app held ports 5173 and 7180.

### Convergence (T025–T028)

Two class strings had lost a space: each chart month read `rounded-controlfocus-visible:focus-ring`
(no rounded corners or focus ring) and `ContentPanel` read `flexmin-h-0` (no flex or `min-h-0` on
the main panel). Both fixed, with tests: the focused month has `rounded-control` and
`focus-visible:focus-ring`, and the new `content-panel.test.tsx` checks the panel's layout classes.
No other fused classes in the dashboard files or `ContentPanel`.

| Gate | Result |
|---|---|
| `npm run lint` | Pass |
| `npx vitest run` | Pass: 103 files, 2521 tests |
| `npm run build` (includes the TypeScript compiler) | Pass (existing chunk size warning) |
| `e2e/dashboard.spec.ts` (integration config) | Pass: 3 tests |
| Style guide, `-g "dashboard"` | Pass: 84 tests |

T027 closed with no code change: `formatCurrencyAmount` always pads to the currency's decimal places
and has no whole-unit option, so `wholeAmount` keeps its own rounding and `Intl.NumberFormat`, like
`wholeAmount` in `BurnDownChart.tsx`. Adding an option to the shared helper for one card was judged
not worth the wider change; `data-model.md` Rounding now describes `wholeAmount`.

Dashboard progress and error states are unchanged: `DashboardPage.tsx` changes only which component
draws an asset, and the `dashboard-loading` and `dashboard-error` style-guide states pass.

## Reviews

- **ARC-001**: Pass. UI only, no server change. Derivation is in `assetCardFigures.ts`. Beyond the
  plan's file list: `monthEndText` in `monthText.ts`, and `relative` on `ContentPanel` to remove a
  second page scrollbar (found by the user).
- **SEC-003**: Pass, no findings. Amounts from the existing schema-checked response are only
  displayed. No logging, requests, storage, unsafe HTML or new dependency. The review was a separate
  pass by the implementing agent, not by another agent or person.

## UI compliance checklist

| Item | Result | Evidence |
|---|---|---|
| Only tokens used | Pass | Lint |
| No borders or dividers on layout containers | Pass | Lint; section and chart dividers use hairline utilities |
| Transitions and reduced motion | Pass | Lint, browser; none added |
| Surface hierarchy | Pass | Browser; card on content, tooltip raised |
| Existing primitives and variants | Pass | `Card`, `StatusChip`, `Button`, `Tooltip`; type sizes follow the other dashboard cards |
| Floating labels | N/A | No form fields |
| Title Case and sentence case | Pass | Differs from the screenshot's "You are better off" and "Total as at" (WEB-001) |
| Shared formatted entry fields | N/A | No entry controls |
| Numeric alignment | Pass | Displayed values only |
| Navigation expand/collapse | Pass | Unchanged |
| Dark theme has no pure black or white | Pass | Browser |
| Both themes verified | Pass | Browser; light and dark captures reviewed during implementation |
| WCAG 2.2 AA and contrast | Pass | Browser (axe) |
| Visible focus ring | Pass | Browser |
| Status not by colour alone | Pass | Badge words and icon, explicit signs, share labels and percentages |
| Lists (four items) | N/A | No list or table added or changed |

## Screenshot comparison (SC-003)

Matches the layout. Intended differences:

- Equity amount is valuation less debt; newest month is on the left with every month labelled; the
  popup keeps income and expense; "Outlay" is dropped (spec clarifications).
- The shaded area ends at zero (user decision during implementation).
- Title Case labels (WEB-001); the badge has no outline; colours are the theme tokens.
