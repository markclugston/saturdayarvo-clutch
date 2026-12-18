# Validation: Import Date and Number Format Detection

Run 2026-12-05.

## Quality gates

| Gate | Result |
|---|---|
| `dotnet build` | Pass, 0 warnings, 0 errors |
| Affected server tests, SQL Server ones included | 743 run: 742 passed, 1 failed (a migration test expecting the removed `numberFormat`). Expectation corrected; the 7 tests of the three migration classes then passed |
| `dotnet list package --vulnerable --include-transitive` | No vulnerable packages |
| `npm run lint`, `npm run typecheck` | Pass |
| Affected unit and component tests | 711 passed; `ImportPage.test.tsx` rerun after its last change, 120 passed |
| `npm run build` | Pass (existing chunk-size warning) |
| `npm audit --omit=dev` | 0 vulnerabilities |
| Mocked-API browser specs (`navigation`, `accounts-validation`) | 40 passed |
| Real-API browser specs (`csv-file-configurations`, `accounts-import`, `accounts-transaction-delete`, `active-import`, `dashboard`, `mortgages`) | 35 passed, 1 failed: a changed date column that returned to the saved one kept the saved format. Fixed; `csv-file-configurations` then passed (6) |
| Style-guide browser tests, import and configuration states | Passed (102) |
| Detection time, 10,000 rows | Date 13 ms, number 10 ms (limit 500 ms); reading the file is not included |

## Query review (DOT-002)

No application query changed. The only new SQL is the migration's two `UPDATE` statements.

- Shape and generated SQL: one set-based update of `CsvFileConfigurations`, no per-row round trips.
- Indexing: a one-off scan of a small table; no index needed.
- No audit row is updated or deleted.
- Finding (fixed): `ISJSON(...) = 1 AND JSON_VALUE(...)` does not guarantee evaluation order, so invalid stored JSON could fail the migration. Now guarded with `CASE`.

## Migration review (OPS-001)

`RemoveImportNumberFormat`

- Data loss: removes `$.numberFormat` from saved configurations. Intended; the number format is now read from each file.
- Rollback: `Down` adds `dot-decimal-comma-grouping` where the key is missing. It is lossy: a configuration that stored the other format gets this one, and its user must change it.
- Pending reviews keep their stored JSON. The key is ignored when read. A review staged by the new code has no number format, so after a rollback it cannot be confirmed and must be created again.
- The audit table is not touched.

## Security review (SEC-001, SEC-003, SEC-004)

Separate pass over the diff by the implementing agent, not by a second reviewer.

- Endpoints, authentication and authorization: unchanged.
- Input: the date format is checked against a fixed list on both sides; values are read by a bounded tokenizer on the server and by patterns built only from supported formats in the browser. Shared samples hold the two to the same results. A submitted `numberFormat` is ignored.
- Secrets, logging, error responses: nothing added; errors name the row and field only.
- Dependencies and third-party UI code: none added.
- Findings: none open. No additions to `specs/vulnerability-roadmap.md`.

## UI compliance checklist (WEB-001)

Both themes were checked by the browser tests (axe); screenshots were not inspected by eye.

| Item | Result |
|---|---|
| Only tokens used | Pass (lint) |
| No borders or divider lines on layout containers | Pass (lint; no layout change) |
| Transitions and reduced motion | Pass (lint; none added) |
| Surface hierarchy | Pass (no surface change) |
| Existing primitives, none restyled | Pass (`FloatingField` only) |
| Floating labels | Pass |
| Title Case labels, sentence case helper and error text | Pass (review) |
| %, $ and whole-number fields | N/A |
| Numeric alignment | N/A (no numeric entry or list change) |
| Navigation behaviour unchanged | Pass (`navigation` spec) |
| No pure black or white in dark theme | Pass (style-guide tests) |
| Both themes verified | Pass for the style-guide states; the ambiguous-date choice by axe in both themes. No screenshot or axe state is specific to the unreadable-column error |
| WCAG 2.2 AA and contrast, both themes | Pass (axe) |
| Visible focus ring | Pass (existing primitive) |
| Status not by colour alone | Pass (errors and states are text) |
| List items (four) | N/A (no list changed) |

## After completion

The read-only Number Format field was removed. `npm run lint`, `npm run typecheck` and the 567 import tests passed. `csv-file-configurations` and the style-guide import states were not rerun: port 7180 was in use.

Date formats were then widened to every order with every separator, spaces included (90 formats). Build, lint, typecheck, 574 browser import tests and 494 server import tests (SQL Server ones excluded) passed.

"Macquarie Bank" was then added to the migration (FR-013). Imports, migration and import-limit server tests passed (759, with one new assertion fixed and its test rerun), built to a scratch folder because the API was running. The seed-data check was not rerun, for the same reason.

## Convergence (2026-12-05)

This section supersedes the earlier gate results.

### Quality gates on the final code (T058)

| Gate | Result |
|---|---|
| `dotnet build` | Pass, 0 warnings, 0 errors |
| Imports, migration and import-limit server tests | 759 passed |
| `dotnet list package --vulnerable --include-transitive` | No vulnerable packages |
| `npm run lint`, `npm run typecheck`, `npm run build` | Pass |
| Affected unit and component tests | 716 passed |
| `npm audit --omit=dev` | 0 vulnerabilities |
| Mocked-API browser specs (`navigation`, `accounts-validation`) | 40 passed |
| Real-API browser specs (the six listed above) | 36 passed |
| Style-guide import and configuration states | 106 passed, including the new unreadable-date state |
| Detection time, 10,000 date rows, 90 formats | 14 to 18 ms (limit 500 ms); reading the file is not included |
| `.specify/tools/test-seed-data.ps1` | Pass, after correcting the regenerated, untracked `testdata/seed-data.sql`: it now sets `QUOTED_IDENTIFIER ON` and checks the category parent key after loading |

### Reviews of the later changes (T056)

Done by the implementing agent as a separate pass, not by a second reviewer.

- Query (DOT-002): the rename is one set-based `UPDATE`, touching only user rows keyed `MACQUARIE BANK`. Each candidate name is looked up through the unique owner and name-key index. The insert is one fixed row. No audit row is updated or deleted.
- Migration (OPS-001): the rename keeps each row's ID, mapping and account selections and raises its version, so a change made from older values is refused. It writes no audit record. `Down` deletes the system row, which clears accounts that selected it, and does not restore renamed names. A user with both names is covered by a test.
- Security (SEC-001, SEC-003, SEC-004): the new SQL has no input. The system mapping passes the server validator (tested). The 90 formats stay a fixed list on both sides, with shared samples for the space separator. No endpoint, dependency, secret or log change. No findings.
- UI (WEB-001): the unreadable-date error now has axe coverage in both themes. No other checklist result changed, except that no Number Format field is shown.

## Date format with a new file (T060)

Choosing another file now clears an unsaved date format, so the new file decides it. A saved format whose column is unchanged is kept.

| Gate | Result |
|---|---|
| New `ImportPage.test.tsx` cases before the fix | The two ambiguous-file cases failed; the saved-format case passed |
| Related unit and component tests | 187 passed |
| `npm run lint`, `npm run build` | Pass |
| `npm audit --omit=dev` | 0 vulnerabilities |
| Real-API browser specs (`csv-file-configurations`, `accounts-import`, `active-import`) | 14 passed |
| Style-guide import and configuration states | 106 passed |

Server code and SQL are unchanged. Security (SEC-001, SEC-003, SEC-004) and UI (WEB-001), checked by the implementing agent as a separate pass: no new input, request, log, dependency, control or style; the server rules are unchanged. No findings.
