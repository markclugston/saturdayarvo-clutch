# Validation: 075 Certain Matches And Allocation Confidence

## UI compliance (WEB-001, T068, T076)

Surfaces checked: the Confidence column, `AllocationConfidence`, `RelearnControl` and its toasts. Evidence run on 2026-12-18:
`npm run lint` clean; `playwright.style-guide.config.ts -g budget` 192 passed (Light and Dark); `budget-review.spec.ts`
14 passed; Budget component tests 98 passed. Screenshots of the detail list and the three active relearn states were
captured in both themes at 1024 px and 1440 px; a Light detail and a Dark running state were inspected by eye.

| Checklist item | Result | Evidence |
|---|---|---|
| Only tokens used | Pass | Lint (`clutch/style-tokens`), no suppressions |
| No borders or divider lines on layout containers | Pass | No layout container added; lint |
| Transitions and reduced motion | Pass | Only the indeterminate bar animates, with `motion-reduce:animate-none` |
| Surface hierarchy | Pass | `expectSurfaces` in every Budget style-guide state |
| Existing primitives and variants | Pass | `Button` (neutral), `Tooltip`, shared toast, list primitives. The progress bar is two token-styled `div`s: no progress primitive exists |
| Cards | Pass (unchanged) | The Transactions card's header and padding are as before; one column added |
| Floating labels | Not applicable | No form field added |
| Title Case and sentence case | Pass | "Relearn", "Waiting To Start", "Relearn Completed"; tooltips and error toasts in sentence case |
| Shared formatted fields | Not applicable | No entry field added |
| Right alignment of list numbers and their headers | Pass | The Confidence header and cells are right aligned (user decision, T086): `BudgetTransactionsCard.test.tsx`, seen to fail first; `contracts/ui.md` amended |
| Navigation behaviour unchanged | Pass | No navigation code changed |
| Dark theme has no pure black or white | Pass | `expectNoPureBlackOrWhite`, Dark states |
| Both themes verified (screenshots) | Pass | Captured as above; no committed Budget screenshot baselines exist |
| WCAG 2.2 AA and contrast | Pass | axe in every Budget style-guide state, both themes, and in `budget-review.spec.ts` |
| Visible focus ring | Pass | `expectFocusRings` in every Budget style-guide state |
| Status not conveyed by colour alone | Pass | Phases and results are text; the manual mark is an icon with an accessible name; the bar has value attributes and a "done of total" count |
| Lists: structure, header, row lines, cells, footer | Pass | `ListHeaderCell` and `ListCell`; `BudgetTransactionsCard.test.tsx` |
| Lists: pinned scrolling | Pass | `budget-transactions-list-pinned` states |
| Lists: edit and remove buttons, confirmations, loading, error and empty states | Pass (unchanged) | No list action or state added |
| Lists: differences from §12 approved in the plan | Pass | The new column adds no difference |

## Query review (clutch-data-access, T065, T078)

Run on 2026-12-18 by a separate reviewer agent that did not write the code. It read the diff and the generated SQL captured from test runs. It saw no execution plans, timings or lock behaviour under load.

| # | Severity | Finding | Outcome |
|---|---|---|---|
| 1 | High | One `UPDATE` per step 3 row inside the batch transaction | Fixed: one `OPENJSON` update per batch (`A_batch_of_new_confidences_is_written_in_one_statement`, seen to fail first). Re-reviewed |
| 2 | Medium | Merchant matching scanned every signal for every row | Largely fixed: gathered once per direction and merchant key. Left: `Match` still copies a family's signals for each row, which matters only for very large single merchants |
| 3 | Medium | 074 code cannot write a row the migration backfilled (the check constraint refuses a manual allocation that keeps a confidence) | Open, a release rule: no old instance may run after `Up`, and a code rollback needs `Down` first |
| 4 | Medium | A relearn takes the user's lease and then waits for a background slot, so that user's other engine work waits with it | Fixed (T085): slots are taken without waiting, before the lease; otherwise the relearn stays `Waiting` |
| 5 | Low to medium | With `READ_COMMITTED_SNAPSHOT` off, a poll could mark a live relearn `Failed` | Open |
| 6 | Low | `RelearnService.InsertAsync` cannot be retried after a transient error | Open |
| 7 | Low | Batch rows are not locked in one `Id`-ordered pass | Open in a minor form; a deadlock picks the engine |
| 8 | Low | One user's failing age-rule check stops the loop for later users | Open |

- [x] Query shape reviewed.
- [x] Generated SQL reviewed. The reviewer covered all changed paths it could find SQL for, except `RelearnService.ReplaceAsync`, which no test ran against SQL Server. `Starting_again_after_a_relearn_ends_replaces_it` was then added and its SQL (one conditional `UPDATE` by owner, relearn id and ended state) read by the implementer, not the independent reviewer.
- [x] Indexing impact reviewed from predicates; no plans seen. The plan of the `OPENJSON` join is unverified.
- [x] Avoidable round-trips removed (finding 1).
- [x] Known bottlenecks resolved (findings 1 and 2, with the remainder noted).
- [x] No audit row is updated or deleted.

## Migration review (T066)

- [x] Data loss: only adds columns and a table; the `AutomaticConfidence` check constraint rejects a non-null value for a non-automatic row, including a NULL source.
- [x] Backfill: existing Exact and Merchant automatic rows get 1.0; every user gets an `All` work item and `ScoringPending`, so the new rules re-evaluate every key once. Rollback: drop the added columns, table and constraint (`Down`).
- [x] Audit table untouched.
- Release note (query review finding 3): stop every old instance before `Up`; roll the schema back with `Down` before rolling the code back. The backfill is one unbatched update, so check the row count and command timeout before release.

## Security (SEC-001, T067, T077)

Run on 2026-12-18 by a separate reviewer agent. Static review only: no tests or requests.

OWASP Top 10: broken access control, injection, misconfiguration, component, data integrity and logging categories pass; cryptography, authentication and SSRF are not affected; insecure design had findings F1 and R1, both closed. Input validation: the new endpoints read no body or query. No secrets found in added lines.

Dependencies (both exit 0): `dotnet list package --vulnerable --include-transitive` found no vulnerable packages in either project; `npm audit` found 0 vulnerabilities.

| Finding | Severity | Outcome |
|---|---|---|
| F1: relearn has no rate limit and holds one of 4 instance-wide background slots, so a few accounts looping it could delay other users' engine work | Low | Fixed (T085, user decision): one relearn at a time per instance. Re-reviewed: closed |
| R1: with one at a time and no queue order, one account pressing again and again could keep everyone else waiting | Low | Fixed (T087): waiting relearns start oldest first. Re-reviewed: closed |
| R2: if the oldest waiting relearn can never start (its owner's start or backfill keeps failing), younger ones wait until it is fixed or cancelled | Low, robustness | Open. The reviewer does not treat it as a security blocker; no way for an attacker to cause it was seen |
| Start without CSRF only asserted "not 202"; anonymous POSTs untested | Info | Fixed in `RelearnEndpointTests` |

## Layering and timing (ARC-001, SC-008, T069)

- No `Domain/Categorisation` or `Domain/Transactions` file references `Application`, `Infrastructure` or `Api`. `Certainty`, `MatchWeighting`, `Confidence` and `CategorisationRelearn` are pure domain; the runner, `RelearnService` and the hub sit in `Application`; the worker, classifier and mapping in `Infrastructure`; the three endpoints and the event in `Api`.
- Relearn feedback: the `POST` response is the new status, shown at once (`budget-review.spec.ts` sees "Waiting To Start" straight after the press).
- Progress: a running relearn's heartbeat is written at least every 5 s in each phase (`RelearnCancelTests` holds training for 6 s and reads a heartbeat under 5.5 s old); a `Waiting` one has none. The page follows through the `relearn` event (`BudgetEventsTests`).
- The heartbeat test added under T072 found gaps of over 5 s in Checking; the runner now beats one poll early.

## Final checks (ENG-001, T070, T084)

`node scripts/affected-tests.mjs --run` on the final code (after T085–T087), 2026-12-18: all passed (task files, .NET build, web build, lint, unit tests, all .NET tests, mocked-API browser specs, full style guide, real-API browser specs). Seed check: `seed-data.sql` ran on a newly migrated database. Roadmap check: no items completed.

One earlier run of `BudgetEventsTests.A_stream_ends_when_its_sign_in_expires` failed under load (`OK` instead of `Unauthorized`); it passed alone and in every later full run, so treat it as timing-sensitive.

The security, query and UI records above were made before the final run; the reviewers did not run tests themselves.
