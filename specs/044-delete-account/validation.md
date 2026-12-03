# Validation: Delete Account

**Date**: 2026-12-03 | Commands: [quickstart.md](quickstart.md) | Nothing is committed.

## Query review (T023, DOT-002, AUD-001)

Reviewed as a separate pass by the implementing agent, with the SQL EF Core generated in the
integration tests.

| Query in `AccountService.DeleteAsync` | Shape and SQL | Index |
|---|---|---|
| Lock the account (no-op `UPDATE`, `Id` and `OwnerUserId`) | One set-based update | Primary key |
| Lock its import reviews (no-op `UPDATE`) | One set-based update | `(AccountId, State)` |
| Processing check | `EXISTS` | `(AccountId, State)` |
| Description, currency and three counts | One query with three `COUNT` subqueries | Leading `AccountId` of each index |
| Linked mortgage ids | Projects `Id` only | `AccountId` |
| Delete reviews, transactions, available balances | One `DELETE` each; review rows by cascade | Leading `AccountId` |
| Unlink mortgages | One `UPDATE`, `AccountId = NULL`, `Version + 1` | `AccountId` |
| Delete the account; insert the audit row | One statement each | Primary key |

No per-row round trips, no client evaluation. No audit row is updated or deleted.

**Lock order**: account, then its import reviews. The claim race is covered with read committed
snapshot on; the test fails when step 1b is removed.

**Finding (low, accepted, not tested)**: confirming, ending and cancelling an import lock the
review row first and the account row second, the reverse of delete. A delete running at the same
moment can deadlock with one of them. SQL Server then rolls one back whole, and
`EnableRetryOnFailure` retries operations run through the execution strategy, so no partial data
results. Creating a review already locks the account first, so no one order suits every path.

**Observation**: an available balance saved while its account is being deleted fails on the foreign
key and returns the generic 500, not 404. Nothing is stored.

## Security review (T024)

Separate pass over the full diff by the implementing agent.

| Check | Result |
|---|---|
| Access control | Endpoint is in the authorised group; ownership is in the locking query; foreign, unknown and deleted ids return the same 404. Tested. |
| CSRF, authentication | Missing token 400, signed out 401. Tested. |
| Input | Route id only, `:guid` constraint; no body read. No UI-entered data, so no UI rule (SEC-004). No validation gap found. |
| Injection, XSS | EF Core parameters only; the description is rendered as React text. |
| Sensitive data | Logs hold account id, status code and exception type; metrics hold the outcome. The audit text holds ids, counts, currency and the description, no amounts. Tested for the failure path. |
| Secrets | None added. |
| Dependencies | `dotnet list package --vulnerable --include-transitive`: none. `npm audit --omit=dev`: 0. No package added. |
| Third-party UI code | None. |

No findings.

## UI compliance checklist (T025, WEB-001)

| Item | Result |
|---|---|
| Only tokens used | Pass (lint) |
| No borders or divider lines on containers | Pass (lint; none added) |
| Transitions and reduced motion | Pass (no new transitions) |
| Surface hierarchy | Pass (style-guide tests) |
| Existing primitives and variants | Pass (`Button` `danger`, `DeleteDialog`; only `ml-auto` and icon size added) |
| Floating labels | N/A (no field) |
| Title Case | Pass ("Delete Account"; body text in sentence case) |
| Shared formatted fields | N/A |
| Numeric alignment | N/A |
| Navigation expand/collapse unchanged | Pass (not touched) |
| No pure black or white in dark | Pass (style-guide tests) |
| Both themes verified (screenshots) | Pass (baselines below) |
| WCAG 2.2 AA (axe) and contrast | Pass (style-guide tests and the delete journey) |
| Visible focus ring | Pass (style-guide tests) |
| Status not by colour alone | Pass (icon and text; messages are text) |
| Lists: all four items | N/A (no list added or changed) |

**Screenshot baselines**: four `delete-account-dialog` images are new. The `account-details*`,
`delete-transaction-dialog` and `delete-available-balance-dialog` images were regenerated because
the page now shows Delete Account.

## Commands (T026)

| Command | Result |
|---|---|
| `dotnet build` | Pass, 0 warnings |
| Affected .NET test classes, Docker-backed included | Pass, 106 of 106 |
| `dotnet test` (whole project) | **Not run**: `clutch-dotnet-service` allows it only on the user's request |
| `npm run lint`, `npm run typecheck`, `npm run build` | Pass |
| `npm run test` | Pass, 2091 of 2091 |
| Integration journeys: accounts-delete, available-balance, import, transaction-delete | Pass, 22 of 22 |
| Integration journeys: active-import, csv-file-configurations, mortgages | Pass, 15 of 15 (after the retries below) |
| `navigation.spec.ts` (mocked API) | Pass, 36 of 36 |
| Style guide, account and delete-dialog states, with and without `STYLE_SCREENSHOTS=1` | Pass |

Integration runs failed to start several times before any test ran: port 5173 in use, a connection
reset during user setup, a leftover `clutch-e2e-sql-integration` container, and an "email already
exists" setup error. Each passed or cleared on a rerun without a code change.

## Tests first

The mortgage unlink tests and the web tests failed before their code existed. The metrics and
User Story 1 .NET tests were written first but not run until the code was in place.

## Decisions to note

- The UI contract says a 401 "follows the existing sign-out handling of `apiRequest`", but
  `apiRequest` has none. The control calls `returnToSignIn` (used by Mortgages) instead.
- `accounts-delete.spec.ts` is also listed in `playwright.config.ts` `testIgnore`, so the mocked
  run does not pick up a journey that needs a backend.
