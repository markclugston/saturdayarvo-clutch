# Validation: Asset Net Position Chart

## Reviews (T038–T040)

| Review | Result |
|---|---|
| Query review (DOT-002) | The asset, link and description read is projected from `Assets` filtered by `OwnerUserId`. Linked account ids are kept only when they are among the caller's own accounts, so the transaction read (`accountIds.Contains`) and the valuation read (`assetIds.Contains`) can only reach owned rows. All reads are `AsNoTracking`; no schema change. The provider-backed tests (`CashAtBankDeltaEndpointTests`) cover owner isolation, other-currency exclusion, account deletion and ordering. |
| Security review (SEC-001, SEC-003, SEC-004) | No new endpoint or input; the dashboard read stays authorized. The response carries only the FR-011 fields (test asserts the exact property names), no ids, account names or descriptions. The read log adds `AssetChartCount` only (test asserts no amounts, descriptions or asset names are logged). FR-003 and FR-013 messages never echo submitted text; server (`AssetValidator`) and browser (`assetCashFlowRules.ts`) share `assetCashFlowRuleSamples.json`, run by both. No findings. |
| Scope and architecture review (ARC-001) | Changes stay within FR-001–FR-013. `Domain/Dashboard/AssetNetPosition.cs` has no HTTP or EF dependency. The hover panel is one shared component (`ChartHoverPanel.tsx`). |

## UI compliance checklist (T041)

| Item | Result |
|---|---|
| Only tokens used | Pass: `npm run lint` (`clutch/style-tokens`) clean. |
| No borders or divider lines on layout containers | Pass: existing `Card` and chart classes only; no new borders. |
| Transitions and reduced motion | Pass: none added; style-guide states pass. |
| Surface hierarchy | Pass: `Card`, and the shared `bg-raised` hover panel. |
| Existing primitives | Pass: `Card`, `CardTitle`, `CardDescription`, `chartAxis`, `usePlotHeight`, `ChartHoverPanel`, `formatCurrencyAmount`. |
| Floating labels | N/A: no form fields added (Cash Flow Rules fields unchanged). |
| Title Case and sentence case | Pass: `Valuation`, `Outlay`, `Debt`, `Net Position`, asset name titles; body text in sentence case. |
| Formatted number fields | N/A: no entry fields added. |
| Right-aligned numbers | N/A: no list or table; hover rows use `tabular-nums`. |
| Navigation behaviour unchanged | Pass: not touched. |
| Dark theme surfaces | Pass: style-guide `dashboard-assets*` states in Dark. |
| Both themes verified | Pass: `dashboard-assets`, `dashboard-assets-hover`, `dashboard-assets-focus` in Light and Dark. |
| WCAG 2.2 AA (axe) and contrast | Pass: the same states run axe in both themes. |
| Visible focus ring | Pass: points reuse the Cash at Bank focus ring; `dashboard-assets-focus`. |
| Status not conveyed by colour alone | Pass: positions carry `+` and `−` signs; the line is one colour. |
| Lists (§12) | N/A: no list or table added or changed. |
| Narrow screens | Pass: valuation card stacks above the chart at 390px (`dashboard.spec.ts`, real API). |

## Quality gates (T042)

| Gate | Result |
|---|---|
| `dotnet build` | Pass (0 warnings, 0 errors). |
| Affected .NET tests (Dashboard, Assets, Accounts delete, migrations, Parity; Docker SQL Server included) | Pass. `DeleteAccountTests` and `AssetLoggingTests` fixtures were changed because they linked one account as income and expense on one asset, which FR-013 now refuses. |
| `dotnet list package --vulnerable --include-transitive` | No vulnerable packages. |
| `npm run lint` | Pass. |
| `npm run typecheck` / `npm run build` | Pass. |
| `npx vitest run` (whole unit suite) | 100 files, 2470 tests pass. |
| `npm audit --omit=dev` | 0 vulnerabilities. |
| Browser: `assets.spec.ts` (mocked API) | Pass (22). |
| Browser: `dashboard.spec.ts` (real API) | Pass (2). |
| Browser: `style-guide.spec.ts -g dashboard` | Pass (76). |
| Extension hooks | Seed check: no schema change. Roadmap check: no roadmap item completed by this feature. |

## Post-implementation changes (FR-013 refinements, FR-014, Outlay)

Account on both sides with descriptions, direction rules, one card per asset with Valuation, Outlay, Debt and Net Position tiles, and the Outlay label were added after the first pass. Results of the latest runs:

| Gate | Result |
|---|---|
| .NET `AssetNetPositionTests`, `AssetValidatorTests`, dashboard endpoint and logging tests, asset update tests | Pass (73 and 77 tests across two runs, built with a separate artifacts path because the running API locks its DLL) |
| Frontend lint, `tsc`, full Vitest (100 files, 2476 tests) | Pass |
| Style-guide `dashboard-assets*` (Light and Dark, 1024 and 1440) | Pass, 12 tests, rerun after the Outlay rename |
| Real-API `dashboard.spec.ts` (convergence T043–T045) | Pass (2), 2026-12-07. Corrected to the current figures: Outlay is the newest month's position (+$700.00), Debt -$700.00 from the loan account's latest balance, and Net Position $1,200.00 in green. Also checks that a newer valuation saved under a new edit shows on the card when the user returns to Dashboard (US4/AC4). |

## Convergence T046 (Valuation tile with no valuation)

`AssetFigures.tsx` now shows the blue Valuation tile with "No valuation yet." inside it when an asset has no valuation, instead of a bare paragraph (FR-012, US4/AC3). The `dashboard-assets` style-guide state was updated to expect a Valuation tile on both assets.

| Gate | Result |
|---|---|
| `AssetFigures.test.tsx` (failed first, then passed) and related tests | Pass (29) |
| `npm run lint`, `npm run typecheck`, `npm run build` | Pass |
| Full Vitest | Pass (100 files, 2476 tests) |
| Style-guide `dashboard-assets*` (Light and Dark, 1024 and 1440) | Pass, 12 tests, 2026-12-07 |
| Real-API `dashboard.spec.ts` | Not rerun: its asset has a valuation, so the changed path is not on that screen |
| `npm audit --omit=dev` | Not rerun: no dependency change |

## Convergence T047–T048 (and T050)

No code changed in this pass: the tests below were already in place and were run here for the first time.

| Gate | Result |
|---|---|
| T047 `An_account_on_both_sides_saves_when_its_expense_entry_has_a_description` (`AssetUpdateTests`, Docker SQL Server) | Pass (1), 2026-12-07 |
| T050 `AssetValidatorTests` with the both-sides-described parity sample, run together with T047 | Pass (42 tests including T047), 2026-12-07 |
| T050 `assetCashFlowRules.test.ts` with the same sample | Pass (48), 2026-12-07 |
| T048 real-API `dashboard.spec.ts` "an asset gets a card only once it has both an income and an expense account" | Pass (1), 2026-12-07 |
