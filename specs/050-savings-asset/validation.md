# Validation: Savings System Asset

Date: 2026-12-05. Branch: `main` (uncommitted).

## Quality gates (T036)

| Gate | Result |
|---|---|
| `dotnet build` | Pass, 0 warnings, 0 errors |
| Affected .NET test classes, Docker-backed included | 320 passed, 2 failed (`NameKeysMigrationTests` rollback). Test fixed; that class rerun: 10/10 pass |
| `dotnet list package --vulnerable --include-transitive` | No vulnerable packages |
| Bare `dotnet test` (quickstart) | Not run: the test cadence forbids the whole project unless asked |
| `npm run lint` | Pass |
| `npm run test` (Vitest) | 91 files, 2212 tests pass |
| `npm run build` (includes `tsc`) | Pass, with a chunk size warning |
| `npm audit --omit=dev` | 0 vulnerabilities |
| `assets.spec.ts` (mocked API) | 11 passed |
| Style-guide `-g asset`, `STYLE_SCREENSHOTS=1` | 96 passed |
| Integration browser tests `-g "assets\|dashboard\|Dashboard\|asset"` (real API) | 3 passed |
| `.specify\tools\test-seed-data.ps1` | Pass, after fixing the local seed script (see below) |

`.NET` filter: `Assets`, `Dashboard`, `SavingsTests`, `DeleteAccountTests`, `AvailableBalanceTests`,
`TargetIdTests`, `QueryValueTests`, `MigrationTests`, `StartupTests`.

Seed script (`testdata/seed-data.sql`, ignored by Git, so the fix is local only): added `NameKey`
to the asset rows; set `QUOTED_IDENTIFIER ON`; skipped the CSV configuration a migration already
creates; deferred the category parent check until all categories are inserted.

## Query review (T032)

| Item | Outcome |
|---|---|
| Shape | No-tracking, owner-filtered projections. The first version ranked every owner's rows with `ROW_NUMBER`; rewritten to correlated `TOP(1)` subqueries |
| Generated SQL | Reviewed after the rewrite |
| Indexes | `IX_Transactions_AccountId_TransactionDate_Sequence` (key lookup for `Balance`), `IX_AccountAvailableBalances_AccountId_BalanceDate`, unique `IX_Assets_OwnerUserId_NameKey` |
| Round trips | One query for assets, one for accounts; name check is one `EXISTS`; no N+1 |
| Audit rows | None updated or deleted |

## Migration review (T033): `AssetNameKeys`

| Item | Outcome |
|---|---|
| Data loss | None. `NameKey` is added nullable, backfilled from `Name`, then made required |
| Failure | Existing duplicate names fail the unique index and the whole migration rolls back |
| Rollback | `Down` drops the index and column; Up, Down, Up tested |
| Audit table | Untouched |
| Duplicate pre-check | **Not run** against any existing database. Run the quickstart query before migrating |

## Security review (T034)

No findings in the diff.

| Area | Outcome |
|---|---|
| Access control | Accounts filtered by owner; Savings has no id, so write routes return 404; name check is owner-scoped |
| Input validation | Reserved and duplicate names enforced in browser and server, held together by `assetNameSamples.json`; errors name the `name` field only |
| Injection | EF queries; the migration's SQL takes no user input |
| Sensitive data | No amounts or names logged (tested); only per-currency sums returned |
| Secrets, dependencies, third-party UI | None added |

Validation gap: the asset name part of the roadmap's white space trimming item is fixed; the item
stays open, narrowed to description and CSV direction values.

`AssetMetrics` (T031): refused names are recorded as `invalid`, asserted in `AssetLoggingTests`;
`AssetMetricsTests` is unchanged.

## UI compliance checklist (T035)

| Item | Result | Evidence |
|---|---|---|
| Only tokens used | Pass | Lint |
| No borders or divider lines on layout containers | Pass | Lint; diff review |
| Transitions and reduced motion | Pass | Lint; no motion added |
| Surface hierarchy | Pass | Style-guide `-g asset` |
| Existing primitives, none restyled | Pass | Review: existing list and `Chip` |
| Floating labels | Pass | Review: no new fields |
| Title Case and sentence case | Pass | Review |
| %, $ and whole-number fields | N/A | No new entry fields |
| Numbers right aligned | Pass | Lint; Savings row uses the existing value cell |
| Navigation expand/collapse unchanged | Pass | No navigation code in the diff; navigation specs not rerun |
| Dark theme no pure black or white | Pass | Style-guide |
| Both themes screenshots | Pass | Style-guide with screenshot comparison |
| WCAG 2.2 AA and contrast | Pass | Axe, both themes |
| Visible focus ring | Pass | Style-guide |
| Status not by colour alone | Pass | `System` chip is text, with a screen-reader label |
| Lists: structure matches Assets list | Pass | Component tests; review |
| Lists: `usePinnedList` | Pass | Component and style-guide tests |
| Lists: actions, confirmation, states | Pass | Savings has no actions; empty state removed because the list always has Savings |
| Lists: differences approved | Pass | Approved in the plan, 2026-12-05 |
