# Validation: Dashboard Properties Tab

Run 2026-12-11. Only the checks named in quickstart.md were run, not whole-project suites.

## T035 Query review (DOT-002, `clutch-data-access`)

Independent reviewer (separate subagent, read-only): **PASS**.

- The asset read and its mapping moved into `PropertiesService.cs` unchanged. Every query is owner-scoped (assets by `OwnerUserId`; accounts through `MonthEndData`; linked accounts kept only when the owner holds them; transactions and valuations filtered by those ids), `AsNoTracking`, parameterised, set-based, no N+1.
- `CashAtBankDeltaService.cs` lost only reads and mapping; nothing was widened.
- Low, not changed (carried over from before the split): `MonthEndData.ReadAsync` still runs all its reads for both endpoints, so each endpoint reads rows it does not use. Transactions and valuations have no lower date bound, as before.

## T036 OWASP review (SEC-001, SEC-003, SEC-004, `clutch-security-review`)

Independent reviewer (separate subagent, read-only): **PASS, no findings.**

- `/properties` is in the `RequireAuthorization` group; a missing user id gives 401; the owner comes from the claim only.
- `asOf` is validated by `AsOfDate.Parse` (400 naming `asOf`).
- Logs carry counts and status codes; metric tags are `outcome` only; no amounts or names in logs or errors.
- The response holds only the caller's own asset figures; the Cash at Bank response is narrower.
- Frontend validates with `PropertiesSchema`; no raw HTML; no package or secret changes.

## T037 UI compliance checklist (`clutch-ui-style`, both themes)

| Item | Result | Evidence |
|---|---|---|
| Only tokens | Pass | `npm run lint` clean |
| No layout borders | Pass | Lint clean; new tab uses existing spacing only, no containers added |
| Transitions, reduced motion | Pass | No new transitions; style-guide specs run with `reducedMotion: 'reduce'` |
| Surface hierarchy | Pass | Cards are the existing `Card`/`AssetCard`; no new surface |
| Existing primitives only | Pass | `AssetCard`, `Button`, `ErrorMessage`, tab strip button class unchanged |
| Floating labels | N/A | No form fields |
| Title Case / sentence case | Pass | Tab label "Properties"; body text sentence case |
| Formatted number fields | N/A | No entry fields |
| Right-aligned numbers | N/A | No lists or tables added; card figures unchanged |
| Navigation unchanged | Pass | `navigation.spec.ts` passes (strip now lists four tabs) |
| Dark theme no pure black or white | Pass | `style-guide.spec.ts` dashboard states, Dark |
| Both themes verified | Pass | Style-guide dashboard states (loading, error, empty, data, hover, focus, info, tab current) in Light and Dark at 1024 and 1440. These assert layout and axe, but no new screenshot baselines were written for them. |
| WCAG 2.2 AA and contrast | Pass | Axe run in `runChecks` for every state, both themes, plus `dashboard-tabs-*` at 320 px |
| Visible focus ring | Pass | `dashboard-tabs-focus` and `dashboard-properties-focus` |
| Status not by colour alone | Pass | Asset badge text unchanged |
| Lists (4 items) | N/A | No list added or changed (plan: §12 not engaged) |

## T038 Completion quality gates

| Gate | Result |
|---|---|
| `dotnet build` | Pass, 0 errors, 0 warnings |
| Backend tests (PropertiesRequest, DashboardMetrics, MetricDescription, CashAtBankDeltaRequest, PropertiesEndpoint, PropertiesLogging, CashAtBankDeltaEndpoint, CashAtBankDeltaLogging, BalanceSheetEndpoint), Docker-backed included | Pass |
| `dotnet list package --vulnerable --include-transitive` | Reports two moderate transitive advisories (GHSA-47j5-f64q-w7xc) in `Microsoft.AspNetCore.Identity.EntityFrameworkCore` and `Microsoft.Extensions.Identity.Core` 10.0.14. This feature changes no package; not addressed here. |
| `npm run lint` | Pass |
| `npm run typecheck` / `npm run build` | Pass |
| `vitest` (schemas, dashboard, balance-sheet, App) | Pass, 395 tests |
| Playwright `dashboard-fit`, `navigation`, `balance-sheet` | Pass, 63 tests (fit at 1920×913 included) |
| Playwright style-guide, `-g dashboard` | Pass, 104 tests |
| Playwright integration `dashboard.spec.ts` | Pass, 4 tests |
| `npm audit --omit=dev` | 0 vulnerabilities |

Notes:
- `BalanceSheetEndpointTests` was not unchanged as T020 expected: one test compared the sheet to the removed `netPositions` field, so it now asserts the expected month-end totals directly. The Balance Sheet response is unchanged.
- `NetPositionMonthItem` stays (in `CashAtBankDeltaService.cs`) because `BalanceSheetService` uses it.
- Whole-project test runs were skipped, per the project's test cadence.
