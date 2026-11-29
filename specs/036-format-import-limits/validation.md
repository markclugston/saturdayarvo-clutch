# Validation: Format Whole-Number Fields

**Date**: 2026-11-29 | Commands: [quickstart.md](quickstart.md) | Nothing is committed.

## Quality gates (T017)

| Gate | Result |
|---|---|
| `dotnet build saturdayarvo-clutch.slnx` | Pass, 0 warnings, 0 errors |
| `dotnet test` (all, including SQL Server) | Pass, 923 of 923 |
| `dotnet list package --vulnerable --include-transitive` | Pass, none found |
| `npm run lint` | Pass |
| `npm run typecheck` | Pass |
| `npm test` | Pass, 1376 of 1376 in 73 files |
| `npm run build` | Pass after one fix (unused parameter in `admin-import-limits.spec.ts`); chunk-size warning |
| `npm audit --omit=dev` | Pass, 0 vulnerabilities |
| `npm run test:e2e` | Pass, 61 of 61 |
| `npm run test:e2e:style-guide` | Pass, 680 of 680 |
| `npm run test:e2e:integration` | Pass, 44 of 44 on the second run; first run below |

First integration run: 42 passed, 2 failed.

- `csv-file-configurations.spec.ts`: caused by this feature (it expected the unformatted Import Limits value). Assertion updated.
- `accounts-transaction-delete.spec.ts`, system theme journey: not caused by this feature; passed unchanged on the rerun. The failed page showed Configuration Name invalid. The likely cause is the random UUID name in `e2e/fixtures.ts` containing digit groups that the card-number rule rejects (`CsvFileConfigurationName`). Not fixed.

## Quality gates after Phases 7 and 8 (T021, T024)

These supersede the results above for the current code.

| Gate | Result |
|---|---|
| `dotnet build saturdayarvo-clutch.slnx` | Pass, 0 warnings, 0 errors |
| `dotnet test` (all, including SQL Server) | Pass, 933 of 933 |
| `dotnet list package --vulnerable --include-transitive` | Pass, none found |
| `npm run lint` | Pass |
| `npm run typecheck` | Pass |
| `npm test` | Pass, 1388 of 1388 in 73 files |
| `npm run build` | Pass; chunk-size warning |
| `npm audit --omit=dev` | Pass, 0 vulnerabilities |
| `npm run test:e2e` | Pass, 61 of 61 |
| `npm run test:e2e:integration` | Pass, 45 of 45 |
| `npm run test:e2e:style-guide` | 672 passed, 8 failed; the failed tests passed on a rerun alone (36 of 36 matching their titles) |

The 8 style-guide failures were missing Playwright trace files: the integration suite was run at the same time and shares `test-results`.

Tests first: before the fixes, 10 preference tests returned 500 (T018); 3 component tests and the new browser test failed to keep the selection (T022). The `user-event` Tab tests passed before the fix, because it selects after the value has changed.

## Phase 9 (T029, T030)

Tests first: before the fixes, 2 balance date tests returned 500 and 29 view save tests had no field errors.

| Gate | Result |
|---|---|
| `dotnet build saturdayarvo-clutch.slnx` | Pass, 0 warnings, 0 errors |
| `dotnet test` (all, including SQL Server) | Pass, 937 of 937 on the third run; see below |
| `dotnet list package --vulnerable --include-transitive` | Pass, none found |
| `npm run test:e2e:integration` | Pass, 45 of 45 |

Frontend source is unchanged by Phase 9, so the other frontend results above still apply.

The first run had 1 failure and the second 3, in different `AvailableBalanceTests`; the second run's three were rejected account creations. Cause, from the rule and the helper: descriptions such as `Race account {random id}` are refused when the id starts with six digits (`AccountDescriptionValidator`). Four tests predate this feature and one new test copied the pattern. All now put a letter before the id.

Security review, a separate pass by the implementing agent with no second reviewer: authorization, CSRF and ownership checks unchanged; both new `InvalidOperationException` catches cover only `GetString()`; new messages are fixed text describing the public contract; no balance value is logged. No findings.

Convergence: FR-014, FR-015, SC-008, SC-009 and T025 to T030 checked against the code; no tasks appended. This closes the two items raised below.

## Convergence after Phases 7 and 8

FR-012, FR-013, SC-006, SC-007 and T018 to T024 checked against the code: no tasks appended. FR-012 and SC-006 were first narrowed to the values a save reads, which is what the fix covers; ignored properties are not decoded.

Raised, not changed: the Amortization Schedule view save answers a bad `clientId` or `clientSequence` with its view message, so the response does not name the failing field (SEC-004). This predates this work, and FR-012 keeps the existing response.

## Security review, Phases 7 and 8 (T020)

A separate pass over the diff after implementation, by the implementing agent; no second reviewer.

| Check | Result |
|---|---|
| Access control and CSRF | Unchanged; the preference groups still require authorization |
| Input validation | The 1 KiB cap is unchanged; undecodable text now gets the existing 400. `InvalidOperationException` is caught only around parsing and field reading, not the body read or the save |
| Error disclosure, logging, secrets | Fixed existing messages; nothing added |
| Frontend | The field sets its own value property; no HTML is built |
| Dependencies | Scans above; none added |

No findings in the diff.

Outside this diff, from reading the code only: `AvailableBalanceEndpoints.cs` reads `balanceDate` with `GetString()` with no catch, so an undecodable value probably returns 500. Not tested or changed.

## UI compliance after Phase 8 (T024)

Every checklist item has the same result as in the table below: Phase 8 changes focus behaviour only, and the lint, component and browser checks named there passed again. Screenshot baselines were not recaptured.

## Security review (T015)

A separate pass over the full diff after implementation, by the implementing agent; no second reviewer.

| Check | Result |
|---|---|
| Access control | Administrator policy unchanged; non-administrator test passes. Authorization runs before the body is read |
| CSRF | The `/api` anti-forgery middleware in `Program.cs` is unchanged and applies to every content type |
| Input validation | Body capped at 1 KiB; only JSON integers that fit `int` are read; domain rules unchanged. UI enforces the same range |
| Error disclosure | Fixed messages; no parser or type detail (asserted in tests) |
| Logging, secrets, sensitive data | None added |
| Injection and output | Server messages are rendered as text; no new queries |
| Dependencies and third-party UI code | None added |

| Finding | Severity | Remediation | Status |
|---|---|---|---|
| `AdminImportLimitEndpoints.cs` PUT: a property name that is not valid text (lone surrogate or bad UTF-8) threw `InvalidOperationException` and returned 500 | Low (administrator only; no data change or disclosure) | `AdminImportLimitEndpoints.ReadPropertiesAsync` treats it as an unreadable body | Closed; `A_property_name_that_is_not_text_makes_the_body_unreadable` failed before and passes after |

Outside that diff: `NavigationPreferenceEndpoints.cs` and `LoanPayoffTimelinePreferenceEndpoints.cs` had the same fault. Fixed in Phase 7.

## UI compliance checklist (T016)

| Item | Result | Evidence |
|---|---|---|
| Tokens only | Pass | Lint; no classes added |
| No borders or divider lines on layout containers | Pass | Lint; diff review |
| Transitions and reduced motion | Pass | Lint, style-guide suite; none added |
| Surface hierarchy | Pass | Style-guide surface checks, both themes |
| Existing primitives, none restyled | Pass | `FormattedNumberField`, `FloatingField`, `Card`, `Button`, `ErrorMessage` |
| Floating labels | Pass | All four fields |
| Title Case and sentence case | Pass | Labels unchanged; new error messages in sentence case |
| Shared formatted field | Pass | `FormattedNumberField`, `ImportLimitsPage` and `LoanDetailsForm` component tests |
| Right alignment | Pass | Lint; component tests assert `text-right tabular-nums` |
| Navigation behaviour unchanged | Pass | `navigation.spec.ts` in `test:e2e` |
| No pure black or white in dark theme | Pass | Style-guide suite |
| Both themes verified (screenshots) | Pass | `import-limits`, `-errors`, `-field-errors` baselines captured at 1024 and 1440 px; samples inspected |
| WCAG 2.2 AA and contrast | Pass | Style-guide axe checks, both themes |
| Visible focus ring | Pass | Style-guide focus sweep |
| Status not by colour alone | Pass | Field errors show an icon and text |
| Lists: structure | N/A | No list changed |
| Lists: scrolling | N/A | No list changed |
| Lists: row actions and states | N/A | No list changed |
| Lists: deviations approved | N/A | No list changed |

Left alignment (SC-004): `admin-import-limits.spec.ts` compares the left edge with Your Accounts at 1920 and 375 px.

Screenshot baselines for other screens were not compared with `STYLE_SCREENSHOTS=1`.

## Differences from the plan and contract

- The PUT accepts `*/*` as well as `application/json` in `.Accepts`. With only the latter, routing answered 415 and the contract's "not `application/json`" row could not be met. The OpenAPI document lists both.
- A rejected save moves focus to the first failing field, replacing the browser behaviour lost with `required` and `min`.
- `formatWholeNumber` uses `BigInt`, so very long entries are not rounded on screen.
- `ImportLimitSettingsService.Invalid` holds the shared title and detail.
- The `clutch-ui-style` skill table, review failures and checklist row now name whole-number fields too.
- The Duration form tests for typed fractions and negatives, which can no longer be typed, moved to `loanDraft.test.ts`.
- Browser specs focus a formatted field before `fill`; quickstart's admin browser command now uses the integration config.

## Tab selection

Tabbing into a formatted field whose value changed on focus used to leave the cursor at the end, so typing appended (`1000` then `7` gave `10007`). Fixed in Phase 8 for every `FormattedNumberField`.
