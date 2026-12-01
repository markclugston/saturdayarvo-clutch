# Validation: Interest-Aware Forecast Balance

**Date**: 2026-12-01 | Commands: [quickstart.md](quickstart.md) | Nothing is committed.

## Tests first

The tests for the rate helper and schema (T001, T003), the domain payment totals (T006, a compile
failure), the forecast (T011-T014, 39 failing) and the hook (T016, 5 failing) failed before their
implementation and passed after it. The integration tests (T007) were written before the
implementation but first run after it. The component tests (T018, T020) were written in the same
step as the props (T019).

Older tests that expected the straight-line forecast now give payment totals and rate changes. The
Disbursal Date journey in `MortgagesPage.test.tsx` now adds the opening rate after the date edit:
the date is editable only without rate changes, and the forecast needs one.

## Quality gates (T026)

| Gate | Result |
|---|---|
| `dotnet build saturdayarvo-clutch.slnx` | Pass, 0 warnings, 0 errors |
| `dotnet test`, `Unit.Mortgages`, `Integration.Mortgages` and the two transaction delete classes (SQL Server included) | Pass, 257 of 257 |
| `dotnet list package --vulnerable --include-transitive` | Pass, none found |
| `npm run lint` | Pass |
| `npm run typecheck` | Pass |
| `npm test` | Pass, 1972 of 1972 in 80 files |
| `npm run build` | Pass; chunk-size warning |
| `npm audit --omit=dev` | Pass, 0 vulnerabilities |
| Mocked browser: `error-boundary.spec.ts` | Pass, 8 of 8 |
| Real API browser: `mortgages.spec.ts` | Pass, 6 of 6 |
| Style guide `-g "mortgage"`, without and with `STYLE_SCREENSHOTS=1` | Pass, 192 of 192 each |

The whole .NET test project and the whole browser suites in the quickstart were not run: the test
cadence (`clutch-dotnet-service`, `clutch-frontend`) allows only the affected tests. An earlier run
of the period balance tests used `-c Release` while a debug session held the Debug build.

The journey test in `mortgages.spec.ts` logs SQL error 3980 ("Operation cancelled by user") and an
EF Core retry when a page reload cancels a request. That journey links no account, so it does not
run the query this feature changed.

| Scenario | Evidence |
|---|---|
| Unchanged without a linked account (SC-005) | Component and style-guide tests pass; no unlinked baseline changed |
| 500 ms at 1,560 periods (SC-004) | `AmortizationScheduleAccount.test.tsx` timing test, with every later row forecast at a non-zero rate |
| Extra payment never delays zero (SC-002) | `forecastBalances.test.ts` |
| Matches the Bank Schedule (SC-003) | `forecastBalances.test.ts`, all three frequencies; existing `calculateSchedule` tests unchanged and passing |

## Browser mocks and snapshots (T021)

`style-guide.spec.ts` mocks give `payments`. The forecast mock pays $2,725.00 a period, so the
forecast still starts at row 121 and reaches $0.00 at row 250; row 249 is now $2,666.01 (was
$2,000.00). `mortgages.spec.ts` now imports the second statement row as a $100.00 payment, and
expects $803.94 in row 3, $20.17 in row 11 and $0.00 in row 12.

**Updated baselines (40)**: every `mortgages-burndown-forecast*` and `mortgages-schedule-forecast*`
image, because they show the new forecast values and line. The old images also passed, within the
2% pixel tolerance. A sample of the new images was inspected in both themes.

## Convergence tasks (T027, T028)

Both ran after the results above. The new chart, page and draft tests (7) failed first and passed
after the implementation. The `LoanPayoffTimeline.test.tsx` table case now gives the rate changes
without a calculation.

- T027: the Burndown balance axis covers the forecast values (`BurnDownChart.test.tsx`).
- T028: the table's rate changes come from `rateChangeInputs`, which ignores the Opening Balance
  and Name; the chart still takes them from the calculation inputs (`MortgagesPage.test.tsx`,
  `loanDraft.test.ts`).

| Gate (rerun) | Result |
|---|---|
| `npm run lint`, `npm run typecheck` | Pass |
| `npm test` | Pass, 1979 of 1979 in 80 files |
| `npm run build` | Pass; chunk-size warning |
| `npm audit --omit=dev` | Pass, 0 vulnerabilities |
| Mocked browser: `error-boundary.spec.ts` | Pass, 8 of 8 |
| Real API browser: `mortgages.spec.ts` | Pass, 6 of 6 |
| Style guide `-g "mortgage"`, without and with `STYLE_SCREENSHOTS=1` | Pass, 192 of 192 each; no baseline changed |

No .NET code or package changed, so the .NET gates above were not rerun.

**Security review**: a separate pass over the added diff by the implementing agent; no second
reviewer. Browser-only derivation: no endpoint, request, input field, validation rule, markup,
logging or dependency changed, and what is saved is validated as before. No findings and no
validation gap.

**UI compliance checklist**: revalidated; every result below stands (no class, token, markup or
wording changed). No style-guide state shows a forecast above the Opening Balance or an invalid
Opening Balance; component tests cover both.

## Query review (T023)

A separate pass by the implementing agent; no second reviewer. Changed query: the Transactions read
in `PeriodBalanceService`.

```sql
SELECT [t].[TransactionDate], [t].[Amount], [t].[Direction], [t].[Balance]
FROM [Transactions] AS [t]
WHERE [t].[AccountId] = @accountId
ORDER BY [t].[TransactionDate], [t].[Sequence]
```

| Check | Result |
|---|---|
| Query shape | Four-column projection, `AsNoTracking`, filter and order on the server. The balance and direction splits are in memory by design (the direction depends on the first non-zero balance); EF evaluates nothing on the client |
| Generated SQL | As above, from `ToQueryString` |
| Indexing | The unique `(AccountId, TransactionDate, Sequence)` index serves the filter and order. It covered no selected value column before this change either. No execution plan was captured |
| Round-trips | Unchanged: the account lookup and one transactions query |
| Bottlenecks | The read now includes rows without a balance, and the fallback mode reads two columns it does not use. Both are bounded by one account's history; the 360-period, 10,000-transaction test passes its 2 s limit. Totals are one linear pass |
| Audit rows | None read or written; no schema change or migration |

## Security and dependency review (T024)

A separate pass over the full diff by the implementing agent; no second reviewer.

| Check | Result |
|---|---|
| Access control, authentication, CSRF | No endpoint or access rule added or changed. Totals come only after `AccountService.GetOwnedAsync`; another user's account is 404 (integration test) |
| Input validation (SEC-004) | No input or query parameter added. The client schema requires `payments` and rejects negative, grouped, exponent and non-string values (schema tests) |
| Injection, SSRF, integrity | Parameterised EF query; no outbound request, markup or deserialisation added |
| Sensitive data | Amounts are returned only to the owner, never stored or logged; log messages and error shapes unchanged |
| Cost and failure | Response gains one string per balance entry. The forecast ends at `rowCount`, 31 Dec 9999 or a non-finite balance, and does not throw; rate changes are capped by the existing rules |
| Logging and monitoring | Existing structured log and balance read metric |
| Secrets and dependencies | None added; both scans clean; no third-party UI code |
| Findings | None; no entry added to `specs/vulnerability-roadmap.md` |

## UI compliance checklist (T025)

| Item | Result | Evidence |
|---|---|---|
| Tokens only | Pass | Lint; no class added |
| No borders or divider lines on layout containers | Pass | Lint; no markup changed |
| Transitions and reduced motion | Pass | Lint, style-guide states |
| Surface hierarchy | Pass | Style-guide surface checks |
| Existing primitives, none restyled | Pass | No markup changed |
| Floating labels | N/A | No field added or changed |
| Title Case and sentence case | Pass | No label or message wording changed |
| Shared formatted field | N/A | No %, $ or whole-number field changed |
| Right alignment | Pass | Lint, component test; values only changed |
| Navigation behaviour unchanged | N/A | No navigation code changed |
| No pure black or white in dark theme | Pass | Style-guide Dark states |
| Both themes verified (screenshots) | Pass | See T021 |
| WCAG 2.2 AA and contrast | Pass for what this feature changes | Style-guide axe and card contrast tests; `mortgages.spec.ts` axe. 027's accepted Burndown exception is unchanged |
| Visible focus ring | Pass | Style-guide focus sweep |
| Status not by colour alone | Pass for what this feature changes | 027's accepted legend exception is unchanged |
| Lists: structure | Pass | Schedule component tests; values only changed |
| Lists: scrolling | Pass | Style-guide schedule scrolling tests |
| Lists: row actions and states | Pass | Unchanged; component tests |
| Lists: deviations | N/A | No new difference from the list standard |
