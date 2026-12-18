# Validation: 074 Intelligent Transaction Categorisation Engine

Date: 2026-12-17

## Gates

`node scripts/affected-tests.mjs --run` on the final code, after the convergence tasks (T094-T097) and
the fixes from their independent query and security reviews (see Phase 10 below; nothing changed
afterwards except documentation):

| Step | Result |
|---|---|
| Coverage map, script tests | Passed |
| .NET build, web build, lint (changed files) | Passed |
| Unit tests related to the changed files | Passed |
| .NET tests (all) | Passed |
| Browser specs, mocked API (`budget-review`, `navigation`, `accounts-validation`, `error-boundary`) | Passed |
| Style guide (`account\|available balance\|available-balance\|budget\|categor\|import\|transaction`) | Passed |
| Browser specs, real API (all) | Passed |
| Vulnerable NuGet packages | Passed |

An earlier run could not do the real-API specs because a local debug session held port 7180.

`npm audit` and `npm audit --omit=dev`: 0 vulnerabilities. `npm audit` first reported a critical `vite`
8.3.5 advisory (GHSA-p4f5-76q4-ffq7, a network-exposed development server permits remote code execution,
reached through the runtime dependency `@tailwindcss/vite`). At the user's request `npm audit fix` updated
nine packages in `package-lock.json` only (`package.json` unchanged), which also closed the open `cross-spawn`
and `minimatch` entries; all three are marked fixed in `specs/vulnerability-roadmap.md`. The lock file
change made the selector run every web unit test and the whole style guide, and the gates were run again.
The first run after it failed two tests in areas this feature does not touch, each passing when run alone
(3 of 3 and 12 of 12): the schedule timing budget in `AmortizationScheduleAccount.test.tsx` (556 ms
against 500 ms) and `style-guide.spec.ts` "available-balances card stops with a margin" at 1024 px, Light.
Both look load sensitive; they are reported here rather than waived. A second run failed a different
style-guide test (Mortgages Amortization Schedule width at 1024 px), again passing alone, which showed the
full style guide fails one test by timing under the default of one worker per core. With six workers all
1,080 passed, so `playwright.style-guide.config.ts` now caps local workers at 6 (the other two configs
already cap theirs; CI is unchanged and keeps its retries).

Final run of `node scripts/affected-tests.mjs --run` on the final code: every step passed (coverage map,
script tests, .NET build, web build, lint (all), unit tests (all), .NET tests (all), mocked and real-API
browser specs, style guide (all), `npm audit`, vulnerable NuGet packages). No step was waived.

## Phase 10: Convergence (T094-T098)

Fixes: a merchant name added or removed by rows that teach nothing now re-evaluates its family (T094); rows
written after the start-up backfill are keyed and dated by that user's next run, and a run holds for them
only until then (T095); a replaced run's training stops (T096); the page opens the event stream again after
the browser gives up on it (T097). Tests were written first and seen to fail, except the review-fix tests
below that were written with their fix; those were checked by the reviewer, who removed each fix in turn and
saw its test fail.

Independent query and security reviews (a reviewer who did not write the code; it ran queries against SQL
Server with 402,000 rows, a vulnerability scan and fix-by-fix mutation checks), two rounds, both now pass:

| Finding | Severity | Result |
|---|---|---|
| Allocations an old instance records with no source were not protected | Medium | Fixed: the backfill and the held check treat them as manual; a run never changes a row with a category and no source |
| Two removals at once lost the family re-evaluation | Low | Fixed: a removal always records the work. Two imports at once into different accounts can still miss a new family: accepted |
| A stage 3 run could erase a scoring request made during it | Low | Fixed: any newer work item keeps it, unless it is waiting for a retry |
| The runtime fill could miss rows next to a live `All` item | Low | Fixed |
| The runtime fill had no single flight, slot or backoff, and no low deadlock priority | Low | Fixed |
| A failed lease renewal ended renewal for good | Low | Fixed: logged and tried again. `Fit` cannot be interrupted, so a replaced run's training ends at its fold: accepted |
| Reconnecting stream kept an idle sign-in alive (A07) | Medium | Fixed: the events path never renews the cookie, by sliding expiry or by the security stamp check |
| Stream retries every 60 s after sign-out | Low | Accepted: small, bounded load |
| The adopt step lacked low deadlock priority and a null owner filter | Low | Fixed |

Query review: the held check, key fill, decision-time fill, name check, transaction delete, account delete
and scoring request all seek on existing indexes; reads grow with the user's own rows only. The state row
is written last, and no audit row is changed. OWASP 2021: A01-A10 pass or not affected; A06 is the `vite`
advisory above, outside the diff.

Accepted: during a rolling release, a change an old instance makes to an `Automatic` allocation leaves its
source as it was, so the engine may change it back. Do not run old and new instances side by side.

Gates: see above.

## Changes after first completion

At the user's request, after trying the feature on their own data:

- FR-022: one learning signal is now enough for merchant matching.
- FR-024 (new): a merchant name seen by itself in the user's transactions covers the longer names that
  start with it, so no list of chains is kept.
- The merchant rules version is 2, so existing transactions are keyed and evaluated again at next start.

Accepted risks: one mistaken allocation now spreads to the whole merchant until corrected; and a short
name such as `COLES` covers a longer one until the longer one has its own decision. Automatic
categorisations in a family are withdrawn when its decisions disagree.

Tests were written first and seen to fail, then passed. The accuracy replay (SC-001, SC-003, SC-004)
needed more local businesses in its synthetic history, because it now reaches 100 manual categorisations
later; its targets are unchanged.

Query review of the change: known names are read per batch and decided merchant keys once per run, as distinct keys,
then signals only for related keys. A `Keys` run also reads the user's distinct merchant keys once per
direction. All are filtered by owner.

## Measured criteria

- SC-001, SC-003, SC-004: `Unit/Categorisation/ReferenceHistoryTests.cs` replays a synthetic history. The
  user labels what the engine leaves and corrects what it gets wrong. All three stages are exercised.
- SC-002: measured in use from `clutch.categorisation.corrections`; not measurable before release.
- SC-005: 1,000 matching rows categorised within 2 s (`ExactMatchingTests`).

## Test notes

- The domain code was written before its tests, so the tests were not seen to fail first.
- Tests are grouped into fewer files than tasks.md names.
- The categorisation worker is off in `TestApiFactory` unless a test turns it on.
- T010: the source and decision-time assertions are in `WorkRecordingTests`, not `AllocationTests`.
- Convergence (T087-T092) added tests for unallocating the only decision, an interruption at every batch
  of an `All` item and during stage 3, an overdue run on a read-committed-snapshot database, and the end
  of a stream at sign-out and sign-in expiry. The behaviour already existed for the first three, so those
  tests passed when written and were not seen to fail first.

## Query review (DOT-002)

Independent review by a separate reviewer agent with no part in writing the code. It read actual
execution plans on SQL Server 2022 with read-committed snapshot, all migrations, and 160,000 synthetic
transactions across 21 users. It re-checked each fix the same way.

Passed: every query is filtered by owner; leases, the poll, revision reads and the conditional batch
update seek on primary keys; EF's large-list fallback works with the binary key columns; no audit row is
updated or deleted.

Fixed:

- F1 (High): every batch read (Keys, Account, All, stage 3) scanned the whole `Transactions` table, all
  users included, with memory grants up to 161 MB. A batch now picks its ids with one seek per owner
  account and filter, on the new `IX_Transactions_Batch` or a key index, merges them in SQL Server's
  order, then fetches by id. Measured: 8,990 reads to about 2,100, almost all of it the 500-row fetch,
  and no longer growing with other users' data. The batch walk was compared with the old order: same
  order, no gaps or duplicates.
- V1 (Low, from the fix): a row deleted between reading ids and rows could end a walk early. Whether a
  batch is full, and the next cursor, now come from the ids.
- V2, V3 (Low, from the fix): an Account item queried every account; the Keys description filter sought
  over the account's whole keyed range. Both narrowed.
- F2 (Medium): the release backfill rescanned keyed rows each batch (quadratic). It now continues after
  the last Id.
- F3 (Medium): each batch re-read all of the owner's decided merchant keys. Now read once per run; a
  manual action starts a newer run.
- F4 (Medium): category delete scanned an index across all users. `IX_Transactions_CategoryNodeId` now
  includes `AllocationSource`: 3,077 reads to 23, and the clear update seeks.
- F6 (Low): batch updates now lock rows in SQL Server's Id order, as plan.md says.

Accepted, with the reviewer's agreement:

- F5 (Low): one update statement per (category, stage, version, previous category) group, so a mixed
  batch has many statements; each seeks.
- F7 (Low): each run start checks the backfill is done for the owner (about 1,000 reads).
- F8 (Low): stage 3's training read is a full scan of `Transactions`, once per stage 3 run, so it grows
  with the whole table, not only the user's rows.
- F9 (Low): the release backfill scans `Audit` once per owner, once.
- Migration (Low): the mass `Manual` update runs after the new indexes are built; indexes are built
  offline.

## Migration review (OPS-001, AUD-001)

- Additive: new nullable or defaulted columns, three new tables, indexes and check constraints. No drop,
  narrowing or new required column without a default.
- Backfill: the migration marks existing allocations `Manual` and records one `All` work item per user;
  `CategorisationBackfill` fills keys and decision times, and a user's runs wait for it.
- Rollback: migrate down to `20261212193641_SingleCurrency`. Category allocations are kept; sources,
  decision times, keys, models and pending work are lost. Automatic categorisations remain as ordinary
  allocations, and a later re-release would mark them `Manual`, so restore from backup if that matters.
- `20261214092203_CategorisationEngineIndexes` (after the query review): adds `IX_Transactions_Batch`
  and rebuilds `IX_Transactions_CategoryNodeId` with an include. Additive; down then up checked by the
  query reviewer. Rollback: migrate down to the engine migration; the foreign key is briefly unindexed
  while the index is rebuilt.
- Fixed in review: `CK_Transactions_AutomaticStage` allowed an automatic row with no stage (SQL treats
  the null comparison as passing). Found by `CategorisationEngineMigrationTests`.

## Security review (SEC-001, SEC-003)

Independent review by a separate reviewer agent with no part in writing the code, then a re-check of
the fixes by the same reviewer.

| OWASP 2021 | Result |
|---|---|
| A01 Broken access control | F1, fixed. `/events` is authorised and takes the owner from the sign-in; every engine query is filtered by owner; destinations are limited to the owner's own categories (FR-051); models are per owner. |
| A02 Cryptographic failures | N/A |
| A03 Injection | Pass: EF only; the only raw SQL is the constant `SET DEADLOCK_PRIORITY LOW`. The client parses the revision with zod. |
| A04 Insecure design | F2 and F3, fixed. |
| A05 Security misconfiguration | Pass |
| A06 Vulnerable components | Pass: `Microsoft.ML` 6.0.0; no vulnerable NuGet packages; `npm audit --omit=dev` 0. |
| A07 Identification and authentication | F1, fixed. |
| A08 Software and data integrity | Pass: models are made by the server, stored per owner, never accepted from a request; a model that fails to load is discarded. |
| A09 Logging and monitoring | Pass: logs carry ids and counts only; metric tags are bounded; audit rows are written in the change's transaction. |
| A10 SSRF | N/A |

Input validation, secrets, sensitive data, dependencies and third-party UI: pass or N/A.

Findings, all fixed and re-checked as closed:

- F1 (Medium): an open stream outlived sign-out and sign-in expiry. A stream now ends at the earliest of
  sign-in expiry, 10 minutes, or sign-out on this instance; `EventSource` reconnects and is authorised
  again (`BudgetEventsTests`). A stream on another instance can send only revision numbers for at most 10
  minutes after sign-out, which the reviewer accepted.
- F2 (Low): no limit on streams across users. Now at most 1,000 per instance, 429 beyond.
- F3 (Low): every write started its own run. `UserRunGate` keeps at most 2 runs in flight per user and
  folds further wake-ups into one; a retry's wait holds no slot.
- Condition for later: an endpoint that deletes a user, changes a password or updates the security stamp
  must call `BudgetEventsHub.EndAll`.
- Outside the diff: logout does not invalidate a copied cookie on the server. Added to
  `specs/vulnerability-roadmap.md`.

## Scope (ARC-001)

The domain code has no HTTP, persistence or provider dependency. The source diff follows plan.md Project
Structure; `api.ts` needed no change because the refetch is in `useCategorisationEvents.ts`.

## Other checks

- Seed data check: `.specify/tools/test-seed-data.ps1` passed.
- Roadmap check: no roadmap items completed.
- T080: no new visual state, so `style-guide.spec.ts` is unchanged.

## UI compliance checklist

The feature adds no element, text, class or layout (FR-070). "Unchanged" means no code in the diff
touches what the item covers.

| Item | Result |
|---|---|
| Tokens only | Pass: lint; no class added |
| No borders or divider lines | Unchanged |
| Transitions and reduced motion | Unchanged |
| Surface hierarchy | Unchanged |
| Existing primitives | Pass: none added |
| Cards | Unchanged |
| Floating labels | Unchanged: no field added |
| Title Case and sentence case | Unchanged: no text added |
| Formatted number fields | Unchanged |
| Right-aligned numbers | Unchanged |
| Navigation behaviour | Unchanged |
| No pure black or white in dark theme | Pass: style guide run |
| Both themes verified | Pass: style guide run; no new screenshots, as nothing looks different |
| WCAG 2.2 AA and contrast | Pass: style guide run and `budget-review.spec.ts` axe test |
| Visible focus ring | Unchanged |
| Status not by colour alone | Unchanged |
| Lists: structure, scrolling, actions, approved differences | Unchanged; a failed background refetch now keeps the list instead of showing the load error (contracts/ui.md) |
