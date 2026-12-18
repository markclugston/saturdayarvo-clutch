# Validation: Single Currency (072)

Date: 2026-12-13. The query, migration, security and UI reviews were separate passes over the code
by the implementing agent, not by a second reviewer.

## Query review (DOT-002)

Reviewed from the EF-generated SQL (command logging) of `AssetListTests`,
`BalanceSheetEndpointTests` and `PropertiesEndpointTests` (36 passed).

- [x] Query shape: the only change is that `CurrencyCode` left the projections of the asset list, savings accounts, month-end, properties, import and account-delete queries. No new query, include or client evaluation.
- [x] Generated SQL: no query names `CurrencyCode`; it appears only in migration DDL.
- [x] Indexing: no index used the column; none added or dropped.
- [x] Round-trips: unchanged. The asset total is now summed over the rows already read.
- [x] Bottlenecks: none outstanding.
- [x] No Audit row is updated or deleted.

One web round-trip was added: the Cash at Bank tab reads the account list only when there are no
months, to choose between its two empty-state messages.

## Migration review (`SingleCurrency`)

- [x] SQL: drops `CK_Assets_SupportedCurrency`, `CK_Accounts_SupportedCurrency`, then the two columns. Nothing else. No pending model changes.
- [x] Data loss: intended (FR-007). The stored codes are dropped; amounts, rows and Audit rows are unchanged (`SingleCurrencyMigrationTests`).
- [x] Rollback: `Down` re-adds both columns with their original types, default `AUD`, and both checks. The original codes are not recovered: restore a pre-deployment backup if they are needed.
- [x] Deployment: the previous API version cannot run against the migrated database, so deploy the API and web together with the migration.
- [x] Audit stays append-only. Older audit text still names currencies and is left as written (FR-009).

## Security review (SEC-001..004)

Findings: none.

- [x] Access: `GET /api/currencies` is removed. No endpoint added; ownership filters and authorization are unchanged.
- [x] Validation: amounts allow at most two decimals on the server (`AmountPrecision`: asset values, available balances, transactions, import rows) and in the UI (`assetDraft`, `importNumberFormat`). Account creation validates the description on both sides. A `currencyCode` sent by an old client is ignored.
- [x] Secrets: none added.
- [x] Sensitive data: the changed log messages carry counts only; no amounts.
- [x] Dependencies: none added. `dotnet list package --vulnerable --include-transitive` and `npm audit --omit=dev` report none.

## UI compliance checklist (style guide §11)

| Item | Result | Evidence |
|---|---|---|
| Only tokens used | Pass | Lint |
| No borders or divider lines on layout containers | Pass | Lint; no layout classes added |
| Transitions, durations, easing, reduced motion | Pass | Lint, style-guide tests |
| Surface hierarchy | Pass | Style-guide tests |
| Existing primitives and variants, none restyled | Pass | Review: fields, rows and cards were only removed |
| Cards | Pass | Review: one set of Cash at Bank and Balance Sheet cards on `Card`/`CardHeader` |
| Floating labels | Pass | Review: no field added |
| Title Case and sentence case | Pass | Review: "Total"; reworded messages are sentence case |
| %, $ and whole-number fields | Pass | Unchanged; component tests |
| Numeric and currency right alignment | Pass | Lint; Assets Total row checked in screenshots |
| Navigation expand/collapse unchanged | Pass | Style-guide tests |
| Dark theme has no pure black or white | Pass | Style-guide tests |
| Both themes verified (screenshots) | Pass | Baselines regenerated; Assets, Accounts and Cash at Bank viewed |
| WCAG 2.2 AA and contrast | Pass | Style-guide tests (axe), both themes |
| Visible focus ring | Pass | Style-guide tests |
| Status not by colour alone | Pass | No status added |
| Lists: structure, header, row lines, cells, footer | Pass | Assets list; §12 now says one total row (approved by spec FR-006) |
| Lists: scrolling | Pass | Style-guide pinned-list tests |
| Lists: actions, delete confirmation, states | Pass | Unchanged |
| Lists: differences from §12 approved | Pass | None |

## Screenshot baselines

136 baselines for the account, asset, dashboard, dialog and import states were regenerated with
`STYLE_SCREENSHOTS=1`. The old images were also out of date from earlier features (side menu), so
their differences are not all from this feature. Other baselines were not compared. States that had
no committed baseline were not added.

## Deviations from the plan

- `tasks.md` planned a temporary `AUD` state between phases; the column was removed directly.
- Tests were mostly written after the source changes, not first.
- `testdata/seed-data.sql` (git-ignored) inserted `CurrencyCode`; it was corrected.
  `.specify/tools/test-seed-data.ps1` needed no change (T063).
- The import currency-mismatch message and one review-table sentence were reworded to drop currency.

## Gates

- Seed data check: PASS on a new migrated database.
- Roadmap check: no roadmap items completed.
- Style guide without screenshot comparison: 1080 passed.
- Final gate (T072): `node scripts/affected-tests.mjs --run` passed every step (builds, lint, unit,
  .NET, mocked and real-API browser specs, style guide). This result was written afterwards, so a
  commit needs the gate run again.

### Failures before the passing run

| Failure | Cause | Action |
|---|---|---|
| `App.errorBoundary.test.tsx`, header failure and recovery | The API mock answered the Balance Sheet with an unrelated object, which the single-sheet page cannot render | Mock corrected |
| `accounts-import.spec.ts`, waits for the API | Trace shows `net::ERR_NETWORK_CHANGED`: the machine's network changed during page load | None; 5 of 5 reruns passed |
| `navigation.spec.ts`, starts pinned at 1280 px (timeout) | **Not established**: a later run overwrote the trace | None; 20 of 20 reruns passed |
| `delete-account-dialog` and `delete-transaction-dialog` [Dark], style guide | **Not established**: the error output was lost. Likely the audit running while the dialog was still fading in | `settle` now waits for animations to end |
