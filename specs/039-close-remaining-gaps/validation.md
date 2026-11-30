# Validation: Close Remaining Validation Gaps

**Date**: 2026-11-30 | Commands: [quickstart.md](quickstart.md) | Nothing is committed.

## Quality gates (T031)

| Gate | Result |
|---|---|
| `dotnet build saturdayarvo-clutch.slnx` | Pass, 0 warnings, 0 errors |
| `dotnet test`, affected classes including SQL Server | Pass, 1275 of 1275 |
| `dotnet list package --vulnerable --include-transitive` | Pass, none found |
| `npm run lint` | Pass |
| `npm test` | Pass, 1813 of 1813 in 79 files; files changed after that run were rerun, 396 of 396 |
| `npm run build` (includes the TypeScript compiler) | Pass after fixes below; chunk-size warning |
| `npm audit --omit=dev` | Pass, 0 vulnerabilities |
| Mocked browser: `accounts-validation`, `navigation`, `startup` | Pass, 46 of 46 |
| Style guide: sign-in, sign-up, import and categories states | Pass, 142 of 142 (4 failed on an ambiguous test selector, fixed and rerun) |
| Style guide with `STYLE_SCREENSHOTS=1` | 132 existing comparisons pass; 8 new baselines written for `sign-in-validation-errors` and `import-content-error`; 36 import baselines refreshed for the new file hint |
| Real API browser: `accounts-import`, `active-import`, `categories-groups`, `csv-file-configurations`, `accounts-transaction-delete`, `mortgages` | Pass, 34 of 34 |

`quickstart.md`'s .NET filter was run with the `Assets` and `Admin` folders added, as they use the
changed body reader. The whole .NET project and whole browser suites were not run; Preferences,
audit and exception handler tests are outside the change.

The first build failed twice over: a constructor shorthand the compiler settings forbid, and Node
types that `tokens.contrast.test.ts` had been getting only through the removed `@types/papaparse`.
Both fixed; that test now asks for the types itself.

## Browser and server agreement (T013, SC-002)

One-off comparisons, run with temporary code that is not kept.

| Comparison | Result |
|---|---|
| 600,000 generated import files, server reader against browser check | Same outcome, message, row and field, except where both refuse and the browser names an encoding fault first (spec edge case). Fixed on the way: a missing mapping-fit check, and a final unclosed quote the server accepts |
| The three bank exports in `testdata/`, two configurations each | Same outcome |
| Every character, server name key against the browser comparison | No difference after adding the Greek iota-subscript letters and leaving alone letters from Unicode 16 and later |

The name comparison depends on the server's Unicode casing data. It was verified on Windows; a
server with newer data would refuse a few newly cased letters that the browser allows.

## Tests first

| Story | Before implementation |
|---|---|
| US1 | The browser rules and the server header rule were written before the shared samples; tests were not seen failing first |
| US2 | Tests written first; not run before the code changed |
| US3 | Run against the first implementation, they found the long s and three characters in the backfill |
| US4 | Tests written first; not run before the code changed |

## Existing tests changed

Each expected behaviour that this feature replaces.

| Test | Change |
|---|---|
| `SecurityWrongTypeTests`, `RegistrationValidationTests` | Sign-in names wrong-typed and malformed input instead of answering 401; moved to `SignInValidationTests` |
| `AuthPage.test.tsx` | Added cases; the existing non-specific failure test is unchanged |
| `CategoryNodeTests` (unit) | Sibling comparison is by name key |
| `categoryNameSamples.json` | Added pairs, including ones storage used to treat as equal |
| `ImportFileSizeLimitTests`, `api.test.ts`, `schemas.test.ts` | Upload limits replace the file-size read |
| `readCsvHeaders.test.ts`, `ImportPage.test.tsx` | The server's header messages; one test file's date now fits the format it selects |

## Database review (T028)

A separate pass by the implementing agent.

| Item | Result |
|---|---|
| Query shape | No query added or changed; category and limit queries are as before |
| Generated SQL | Idempotent script reviewed: add column, backfill, make required, create index, drop old index, in one transaction |
| Indexing | Unique `(OwnerUserId, ParentId, NameKey)` replaces the same shape on `Name` |
| Round trips | Unchanged |
| Data loss | None: one column added and filled; names, parents and order kept (tested) |
| Rollback | Tested; stops without change while siblings only the new rule allows exist |
| Audit | Append only; the header rejection adds a row through the existing writer |

## Security review (T029)

A separate pass over the diff by the implementing agent; no second reviewer.

| Check | Result |
|---|---|
| Access control | Upload limits still require sign-in and omit the attempt limit; query values are parsed behind the same authorization |
| Account disclosure | Sign-in field errors are decided from the typed text before any lookup; unknown, wrong and locked out answer alike (tested); a refused input counts no failed attempt |
| Existing accounts | Identity already requires a valid email in the allowed characters, so no stored account fails the new sign-in rule |
| CSRF, rate limits, body limits | Unchanged |
| Injection | The only raw SQL is the migration's constant |
| Error disclosure (FR-013) | Fixed messages; no file content or submitted value repeated (tested) |
| Resource use | File reading is linear; patterns run on length-limited values or cannot backtrack beyond a run of spaces |
| Dependencies | `papaparse` and its types removed, none added |
| Findings | None |

## UI compliance checklist and feedback (T030)

| Item | Result | Evidence |
|---|---|---|
| Tokens only | Pass | Lint; no class added |
| No borders or divider lines on layout containers | Pass | Lint; diff review |
| Transitions and reduced motion | Pass | Lint, style-guide states; none added |
| Surface hierarchy | Pass | Style-guide surface checks, both themes |
| Existing primitives, none restyled | Pass | `FloatingField` error, `ErrorMessage` |
| Floating labels | Pass | No field added |
| Title Case and sentence case | Pass | Labels unchanged; new messages in sentence case |
| Shared formatted field | N/A | No %, $ or whole-number field changed |
| Right alignment | N/A | No numeric field, cell or standalone amount added |
| Navigation behaviour unchanged | Pass | `navigation.spec.ts` |
| No pure black or white in dark theme | Pass | Style-guide states |
| Both themes verified (screenshots) | Pass | New baselines at 1024 and 1440 px; samples inspected |
| WCAG 2.2 AA and contrast | Pass | Style-guide axe checks; `accounts-validation.spec.ts` axe in both themes |
| Visible focus ring | Pass | Style-guide focus sweep |
| Status not by colour alone | Pass | Errors show an icon and text |
| Lists: structure, scrolling, row actions, deviations | N/A | No list changed |
| Feedback within 500 ms | Pass | The pending button shows when the review is asked for (component test); the check of a 10 MB, 10,000-row file took 61 ms in the test runtime. No browser timing was taken |

A file rejection is announced by its alert; focus does not move to the file button.

## Roadmap (T032)

Ticked: the five items found by 038 that this feature set out to close, and two found and fixed
here (header rules, letter case). Still open: the registration disclosure (out of scope) and three
gaps found while specifying (mortgage name, configuration name, target-required query values).
