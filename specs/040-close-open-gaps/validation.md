# Validation: Close Open Gaps

**Date**: 2026-11-30 | Commands: [quickstart.md](quickstart.md) | Nothing is committed; the
uncommitted feature 039 is in the same working tree.

User Story 1 was replaced after a first completion run (see [spec.md](spec.md)); the sign-up
switch built for it was removed.

## Quality gates (T017)

| Gate | Result |
|---|---|
| `dotnet build saturdayarvo-clutch.slnx` | Pass, 0 warnings, 0 errors (`-c Release` after the change, as a running debug session held the Debug build) |
| `dotnet test`, all affected classes including SQL Server (before the change) | 1316 of 1319; 3 failed on tests that renamed rows without the new key or assumed a one-transaction rollback. After fixing the tests, the three classes passed, 147 of 147 |
| `dotnet test`, `Security` and `Accounts` (after the change) | Pass, 169 of 169; the 5 new or changed registration tests failed before it |
| `dotnet ef migrations has-pending-model-changes` | None |
| `dotnet list package --vulnerable --include-transitive` | Pass, none found |
| `npm run lint` | Pass |
| `npm test` (after the change) | Pass, 1857 of 1857 in 80 files |
| `npm run build` | Pass; chunk-size warning |
| `npm audit --omit=dev` | Pass, 0 vulnerabilities |
| Mocked browser (after the change): `accounts-validation`, `startup`, `error-boundary` | Pass, 18 of 18, on port 5199 |
| Mocked browser (before the change): the above and `navigation` | Pass, 54 of 54 |
| Style guide with screenshots (after the change): sign-in and sign-up states | Pass, 28 of 28 |
| Style guide with screenshots (before the change): import, categories and mortgage states | Pass, within a run of 338 |
| Real API browser (after the change): `accounts-import`, `accounts-transaction-delete`, `categories-groups` | Pass, 20 of 20 |
| Real API browser (before the change): the seven specs in `quickstart.md` | 35 of 36; `accounts-import` "waits for the API to become available" counted one session request where it expects two. It reads the count as soon as the heading shows, which is before the retry; it passed on 5 repeats and in the later run |

## Database review (T014)

A separate pass by the implementing agent.

| Item | Result |
|---|---|
| Query shape | The two name lookups compare `NameKey` instead of `Name`, still scoped to the owner (and system rows). Registration adds one Identity lookup by normalized email |
| Generated SQL | Per table: add column, backfill, make required, create index, drop old index, in the migration's transaction |
| Indexing | Unique `(OwnerUserId, NameKey)` serves both name lookups; Identity's email and user name indexes serve registration |
| Round trips | One added per well-formed registration |
| Data loss | None; existing names and the system configuration kept (tested) |
| Rollback | Tested for both tables; changes nothing while names only the new rule allows exist |
| Audit | No audit write added or changed |

## Security review (T015)

A separate pass by the implementing agent; no second reviewer.

| Check | Result |
|---|---|
| Account disclosure | Registration now says an address has an account. A user-approved exception to SEC-003 and SEC-004 ([plan.md](plan.md), Complexity Tracking); accepted in the roadmap; the constitution is unchanged |
| Rate limit | Unchanged; it counts every registration attempt, which bounds probing per source address |
| Sign-in | Unchanged and non-specific for unknown, wrong and locked out (tested) |
| Access control, CSRF, body limits | Unchanged |
| Concurrency | Simultaneous registrations of one address create one account and no server error (tested) |
| Injection | The only raw SQL is the migration's constant expression |
| Error disclosure | Fixed messages; no submitted value repeated (tested) |
| Secrets and dependencies | None added |
| Findings | None open; the approved exception does not block completion |

## UI compliance checklist and feedback (T016)

| Item | Result | Evidence |
|---|---|---|
| Tokens only | Pass | Lint; no class added |
| No borders or divider lines on layout containers | Pass | Lint; diff review |
| Transitions and reduced motion | Pass | Lint, style-guide states |
| Surface hierarchy | Pass | Style-guide surface checks |
| Existing primitives, none restyled | Pass | Existing field errors |
| Floating labels | Pass | No field added |
| Title Case and sentence case | Pass | New messages in sentence case |
| Shared formatted field | N/A | No %, $ or whole-number field changed |
| Right alignment | N/A | No numeric field, cell or amount added |
| Navigation behaviour unchanged | Pass | `navigation.spec.ts` |
| No pure black or white in dark theme | Pass | Style-guide states |
| Both themes verified (screenshots) | Pass | Existing sign-in and sign-up baselines match |
| WCAG 2.2 AA and contrast | Pass | Style-guide axe checks; `accounts-validation.spec.ts` axe with the duplicate message |
| Visible focus ring | Pass | Style-guide focus sweep |
| Status not by colour alone | Pass | Errors show an icon and text |
| Lists: structure, scrolling, row actions, deviations | N/A | No list changed |
| Feedback within 500 ms | Pass | Name checks run in the submit handler; registration shows its pending button at once |

## Roadmap (T018)

Ticked: mortgage names, configuration names and target ids, and one trim difference found and fixed
here. Accepted by the user, left unticked: registration disclosure. Added, open: the trim
difference on asset fields and direction values.
