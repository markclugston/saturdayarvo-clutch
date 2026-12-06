# Validation: Asset Multiple Accounts

Run 2026-12-06.

## Quality gates

| Gate | Result |
|---|---|
| `dotnet build` | Pass, 0 warnings, 0 errors |
| Server tests: `Unit.Assets`, `Integration.Assets`, `Integration.Accounts`, `Integration.Persistence` (SQL Server ones included) | 311 passed |
| `dotnet list package --vulnerable --include-transitive` | No vulnerable packages |
| `dotnet ef migrations has-pending-model-changes` | None |
| `npm run lint`, `npm run typecheck` | Pass |
| Unit and component tests (whole Vitest run) | 2419 passed |
| `npm run build` | Pass (existing chunk-size warning) |
| `npm audit --omit=dev` | 0 vulnerabilities |
| `e2e/assets.spec.ts` (mocked API) | 16 passed |
| `e2e/asset-edit-lease.spec.ts` (real API) | 2 passed |
| Style-guide browser tests, `-g asset` | 124 passed, 4 failed on an ambiguous selector in the new state; fixed, then the cash flow and edit states passed (12) |
| Style-guide screenshots, edit and cash flow states | Baselines rewritten (`--update-snapshots`); `asset-cash-flow-rules-limit` added |
| Seed data check | Pass, after the changes below |

Seed data: `testdata/seed-data.sql` (not tracked by git) lost the two dropped `Assets` columns (all were NULL), gained `SET QUOTED_IDENTIFIER ON`, and had its category rows reordered parent-first.

The whole-run and server counts predate one added shared parity sample (account id format). Both sides' sample tests were rerun after it and passed (33 each).

After T048 (account id rule), rerun for the code it covers:

| Gate | Result |
|---|---|
| New shared samples before the fix | Server sample test failed, as expected |
| `dotnet build` | Pass, 0 warnings, 0 errors |
| Server tests: `Unit.Assets`, `Integration.Assets` | 211 passed |
| `assetCashFlowRules` and `assetDraft` tests | 93 passed |
| `npm run lint` | Pass |
| Security review of the change (separate pass by the implementing agent) | No findings: the rule only refuses more, messages do not repeat the value, ownership check unchanged |

## Task notes

- Tests were not written first: the source preceded the new tests, so they were never seen failing.

- T040: the refused-list `invalid` outcome is asserted through the real service in `AssetLoggingTests`, not in `AssetMetricsTests`, where it could only repeat its own input.
- Ownership is checked with one query for all submitted accounts (`AccountService.GetOwnedIdsAsync`), not one per entry.
- Each entry is a group named `Income Entry N` or `Expense Entry N`, so repeated description controls can be told apart.

## Audit (AUD-001, T041)

Asset save appends to the new `AssetUpdate` row's text and account delete to the new `AccountDelete` row's text. No audit row is updated or deleted.

## Query review (DOT-002, T042)

Separate pass by the implementing agent, not by a second reviewer. SQL read from EF command logging.

| Query | Result |
|---|---|
| Edit lease detail and save load | Split query, one per collection, no cartesian product; seeks on the `AssetId` indexes |
| Account ownership at save | One owner-filtered `IN` query, at most 10 ids |
| Ownership re-check after a foreign key refusal | Same query; failure path only |
| List replace | Only a changed list; deletes and inserts in one `SaveChanges`; at most 5 + 25 + 5 rows each way |
| Linked asset ids at account delete | `UNION` of two id projections on the `AccountId` indexes |
| Link removal at account delete | Database cascade; no per-row calls |

No findings.

## Migration review (OPS-001, T043)

`AssetMultipleAccounts`

- Order: creates the tables, copies, then drops.
- Data loss on Up (FR-013, accepted): descriptions past the fifth, and descriptions on an asset with no income account.
- Rollback: Down restores the old shape from the first entry of each list. Other entries are lost. Back up the database first if they matter.
- Up, Down, Up verified on SQL Server (`AssetMultipleAccountsMigrationTests`).
- The audit table is not touched.

## Security review (SEC-001, SEC-003, SEC-004, T044)

Separate pass over the diff by the implementing agent, not by a second reviewer.

- Access: the existing authorized, CSRF-protected PUT. Account ids are accepted only when the caller owns them; an account deleted before the commit is refused by the foreign key.
- Input: a list over its limit is refused before its entries are checked; the 64 KB limit is unchanged; queries are parameterised.
- Validation parity: shared samples hold the rules. One gap (account id format), recorded in `specs/vulnerability-roadmap.md`: first fixed only in part (the server still accepted padding and `+` / `0x` inside a group), closed by T048.
- Sensitive data: descriptions are not logged and messages do not repeat them (`AssetLoggingTests`).

## Scope (ARC-001, T045)

The diff stays within FR-001 to FR-013. No transaction matching.

## UI compliance checklist (T046)

| Item | Result |
|---|---|
| Only tokens used | Pass (lint) |
| No borders on layout containers | Pass: entries separated by `hairline-t` |
| Transitions and reduced motion | Pass: none added (lint) |
| Surface hierarchy | Pass (style-guide tests) |
| Existing primitives and variants | Pass: `FloatingField`, `TagField`, `Button`, `Tooltip` |
| Floating labels | Pass |
| Title Case and sentence case | Pass (review) |
| %, $ and whole-number fields | N/A |
| Numeric right alignment | N/A |
| Navigation behaviour | Unchanged |
| Dark theme has no pure black or white | Pass (style-guide tests) |
| Both themes verified | Pass: screenshots captured, a sample viewed in each theme |
| WCAG 2.2 AA and contrast | Pass (axe, both themes) |
| Visible focus ring | Pass (style-guide tests) |
| Status not by colour alone | Pass: errors and limits are text |
| Lists: structure, scrolling, controls | The approved §12 difference (plan, Complexity Tracking) |
| Lists: every difference approved | Pass |
| Narrow screens | Pass: panels stack, no sideways scroll, keyboard order (`assets.spec.ts`) |
