# Validation: 064 Balance Sheet Tab

## T044 Query review (DOT-002)

`MonthEndData.ReadAsync` (moved from `CashAtBankDeltaService`, shared with the Balance Sheet):

- Every read filters by `OwnerUserId` (accounts, assets directly; transactions, available balances and valuations through an owned-id subquery). PASS
- All reads use `AsNoTracking` and project to small records. No entity is loaded whole. PASS
- Date filters (`<= date`) are applied in the database. PASS
- One read serves the latest month, the prior month and all 13 trend months, so the trend adds no queries. PASS
- No writes, so no audit records (AUD-001 not applicable). PASS
- Residual: balances and valuations are read from the start of history to the as-of date, as the Dashboard already did. No change in cost for the Dashboard.

## T045 Security review (SEC-001, SEC-003, SEC-004)

- `GET /api/balance-sheet` requires authorization; a missing user id gives 401. Covered by `BalanceSheetEndpointTests` (401, ownership). PASS
- The only input is `asOf`, parsed on the server by `AsOfDate.Parse` (range check, 400 on bad input). PASS
- Logs carry counts and status codes only, never amounts or names. Covered by `BalanceSheetLoggingTests`. PASS
- No writes (POST and DELETE return 405). No secrets, no new packages. PASS
- Frontend renders text through React only; no `dangerouslySetInnerHTML`. Response validated with zod (`BalanceSheetSchema`). PASS
- `npm audit --omit=dev`: 0 vulnerabilities. `dotnet list package --vulnerable`: one moderate transitive advisory (GHSA-47j5-f64q-w7xc) on `Microsoft.AspNetCore.Identity.EntityFrameworkCore` and `Microsoft.Extensions.Identity.Core` 10.0.14. It is in the test project's existing dependencies; this feature adds no package. Reported, not changed.

## T046 Architecture, operations, performance (ARC-001, OPS-001)

- `BalanceSheet.Calculate` is pure domain code, built on `NetPosition.Calculate`; no HTTP or EF types. PASS
- Service registered in `DependencyInjection.cs`; endpoint mapped in `Program.cs`. PASS
- Meter `Clutch.API.BalanceSheet` is in `TelemetryMeters.Names`; both instruments have descriptions; `MetricDescriptionTests` passes. PASS
- Structured log templates. PASS
- UI shows a loading state ("Loading Balance Sheet…") and an error state. PASS

## T047 UI compliance (WEB-001)

Checked with `npm run lint` (style tokens, numeric alignment), the filtered style-guide browser tests in Light and Dark (pinned-list behaviour, loading, error, empty and populated states, axe), `e2e/balance-sheet.spec.ts` (axe in both themes) and review:

- Tokens only, new `chart-category-1..6` tokens defined for both themes. PASS
- Currency and share cells right aligned. PASS
- Title Case headings and labels. PASS
- Lists follow §12 with the three approved differences recorded in `references/lists.md`. PASS
- Axe: no violations after giving the trend chart's scroller a name, role and focus ring. PASS

## T048 Quality gates

| Gate | Result |
|---|---|
| `dotnet build saturdayarvo-clutch.slnx` | 0 warnings, 0 errors |
| `dotnet test` filter BalanceSheet, AsOfDate, NetPosition, CashAtBankDelta, MetricDescription (Docker-backed included) | 137 passed |
| `npm run lint` | clean |
| `npm run typecheck` | clean |
| `vitest` balance-sheet, dashboard, App | 272 passed |
| Playwright `balance-sheet.spec.ts`, `navigation.spec.ts` | 45 passed |
| Style-guide config, `-g balance` | 200 run; 198 passed, 2 failed once, both passed on `--last-failed` (one was an unrelated list, so timing under load) |
| `dotnet list package --vulnerable` | One pre-existing moderate transitive advisory, see T045 |
| `npm audit --omit=dev` | 0 vulnerabilities |

Style-guide test changes needed by the new lists: the Balance Sheet fixture has 100 rows per list so a page-sized key press stays within the rows left, and two shared pinned-list tests now wait for the page to follow the list.

## Post-review changes (user requests, 2026-12-10)

- Trend shows newest on the left, and every month from the first data (at least 13), so the API trend is now 13 or more months (`BalanceSheet.MinTrendMonths`; schema `min(13)`).
- Assets and Liabilities list the 5 largest and an Other that adds up the rest (client side, `topLines.ts`), so they never scroll. Recorded as an approved difference in `references/lists.md`; the two lists were removed from the pinned-list browser tests.
- Assets and Liabilities cards are the same height, and so are Net Position Trend and Asset Allocation. The allocation is as wide as its ring and legend need; the trend takes the rest. Names are never cut off or wrapped.
- Fits without vertical scroll at 1440 x 900 and 1920 x 1080 (browser test); this needed the hidden screen-reader table in the trend wrapped in a clipped container.
- Re-run: backend filter 138 passed; vitest (balance-sheet, dashboard, App, components) 378 passed; lint and typecheck clean; `balance-sheet.spec.ts` 14 passed; `navigation.spec.ts` 37 passed; style-guide `-g balance-sheet` 16 passed.
- The build into the default folder failed because a `dotnet.exe` I did not start (pid 28184, running `Clutch.API.dll`) locked the file; I built and tested into a separate artifacts folder instead.
