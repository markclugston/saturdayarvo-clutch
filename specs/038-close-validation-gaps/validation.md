# Validation: Close Validation Gaps

**Date**: 2026-11-30 | Commands: [quickstart.md](quickstart.md) | Nothing is committed.

## Quality gates (T051)

| Gate | Result |
|---|---|
| `dotnet build saturdayarvo-clutch.slnx` | Pass, 0 warnings, 0 errors |
| `dotnet test`, affected classes including SQL Server | Pass, 883 of 883 |
| `dotnet list package --vulnerable --include-transitive` | Pass, none found |
| `npm run lint` | Pass |
| `npm test` | Pass, 1582 of 1582 in 77 files |
| `npm run build` (includes the TypeScript compiler) | Pass; chunk-size warning |
| `npm audit --omit=dev` | Pass, 0 vulnerabilities |
| Mocked browser: `accounts-validation`, `navigation`, `startup` | Pass, 45 of 45 |
| Style guide: sign-in, sign-up, accounts, account details, categories, import states | Pass, 174 of 174; categories rerun after the last change, 16 of 16, with `navigation` 36 of 36 |
| Real API browser: the nine integration specs other than `theme-selector` | Pass, 42 of 42; `categories-groups` rerun after the last change, 1 of 1 |

The .NET filter covers the unit classes for the JSON reader, accounts, security, categories,
imports and transaction balance, and the integration folders Accounts, Admin, Assets, Categories,
Imports, Mortgages, Security and Transactions. The whole .NET project and whole browser suites were
not run; Preferences, Persistence, audit and exception handler tests are outside the change.

`quickstart.md` named `Clutch.slnx`, which does not exist; corrected to `saturdayarvo-clutch.slnx`.

## Tests first

| Story | Before implementation |
|---|---|
| US1 | Tests were written first but not run before the code changed |
| US2 | 14 component tests failed and the rules module did not exist |
| US3 | 13 component tests failed and neither validator existed |
| US4 | 14 web tests and both server tests failed |
| US5 | 77 of 79 server tests failed |
| Review fix | Both cut-off body tests failed |

## Existing tests changed

Each expected behaviour that the contract replaces.

| Test | Change |
|---|---|
| `AvailableBalanceTests` | Wrong-typed and `1e400` rows moved to `AccountWrongTypeTests`; the range message is now shown for a storable out-of-range amount; undecodable text expects the generic body error |
| `MortgageCreateTests` | Text for a number and `1e30` are now wrong-typed (`MortgageWrongTypeTests`); the rules are checked with storable values |
| `FamilyAccountAuthorizationTests` | A weak password now names its rules, so it no longer answers like an existing email with a valid password |
| `AccountsPage.test.tsx` | A rejected description is kept, not cleared (FR-003) |
| `AccountDetailsForm.test.tsx`, `CategoriesPage.test.tsx` | Rules now stop in the browser, so server errors are forced with values the browser accepts |
| `categories-groups.spec.ts` | The duplicate message is on the name field |

## Feedback time (T050)

Pass. Every browser rule runs synchronously in the submit handler, or during render for the file
size, before any request. Component tests read the field error straight after the click or file
choice, with no request made. No timed browser measurement was taken.

## Security review (T048)

A separate pass over the diff after implementation, by the implementing agent; no second reviewer.

| Check | Result |
|---|---|
| Access control | The new `GET /api/import-limits/file-size` requires a signed-in user and returns only the file size; the administrator endpoint is unchanged |
| CSRF | The `/api` anti-forgery middleware in `Program.cs` is unchanged and applies to every content type |
| Input validation | Body limits unchanged and enforced; the reader reads at most the declared limit; JSON depth limit applies; browser and server rules agree on the shared samples |
| Existing email | A broken rule answers the same for a new and an existing email (tested); see the roadmap for the valid-password case |
| Error disclosure (FR-014) | Fixed messages; keys are declared names and list positions, never submitted names; no submitted value is repeated |
| Injection and output | Messages are rendered as text; no new query |
| Logging, secrets, sensitive data | Nothing added. A wrong-typed available balance no longer reaches the service, so it is not logged or counted as `invalid` |
| Resource use | One error per wrong-typed list item, bounded by the 32 KB and 64 KB body limits on authenticated endpoints |
| Dependencies and third-party UI code | None added; scans above |

| Finding | Severity | Remediation | Status |
|---|---|---|---|
| `JsonBody.ReadAsync`: a body cut off in transit raised an unhandled `IOException`, giving a 500 and an error log where binding gave a client error; reachable without signing in | Low | The reader answers it with the server's client status, or 400 | Closed; `A_body_that_cannot_be_received_keeps_a_client_error_status` failed before and passes after |

Vulnerabilities outside the diff were added to `specs/vulnerability-roadmap.md` (all Low): the
confirm endpoint's wrong-typed body, wrong-typed query values, the browser-only sign-in email
format, category names equal only under the database collation, and registration revealing a
registered address when the password is valid.

## UI compliance checklist (T049)

| Item | Result | Evidence |
|---|---|---|
| Tokens only | Pass | Lint; only `basis-full` added |
| No borders or divider lines on layout containers | Pass | Lint; diff review |
| Transitions and reduced motion | Pass | Lint, style-guide states; none added |
| Surface hierarchy | Pass | Style-guide surface checks, both themes |
| Existing primitives, none restyled | Pass | `FloatingField` error, `ErrorMessage` |
| Floating labels | Pass, one existing exception | Fields shown by `FloatingField`. The category rename input predates this feature, has a screen-reader label and was not rebuilt; it gained `aria-invalid`, a description and `ErrorMessage` |
| Title Case and sentence case | Pass | Labels unchanged; new messages in sentence case |
| Shared formatted field | N/A | No %, $ or whole-number field changed |
| Right alignment | N/A | No numeric field, cell or standalone amount added |
| Navigation behaviour unchanged | Pass | `navigation.spec.ts` |
| No pure black or white in dark theme | Pass | Style-guide states |
| Both themes verified (screenshots) | Pass | New `accounts-field-errors`, `sign-up-field-errors`, `categories-field-errors` and `import-file-too-large` baselines at 1024 and 1440 px; samples inspected |
| WCAG 2.2 AA and contrast | Pass | Style-guide axe checks; `accounts-validation.spec.ts` axe in both themes |
| Visible focus ring | Pass | Style-guide focus sweep |
| Status not by colour alone | Pass | Field errors show an icon and text |
| Lists: structure | N/A | No list changed |
| Lists: scrolling | N/A | No list changed |
| Lists: row actions and states | N/A | No list changed |
| Lists: deviations approved | N/A | No list changed |

Other screenshot baselines were not compared with `STYLE_SCREENSHOTS=1`.

## Differences from the plan and contract

- `src/lib/serverText.ts` (not in the plan) holds the server's idea of white space, so blank and
  trimming rules agree. The browser identifier and category comparisons also follow .NET where it
  differs from JavaScript.
- The request records' number properties are now `decimal?` instead of raw JSON, as they only
  describe the API.
- A body sent without a JSON content type still gets 415.
- Numbers sent as text (for example a `version` of `"1"`) were accepted by binding and are now
  refused, as the contract requires.
- On the import page a limit under 1 KB shows two significant figures rather than 0.
