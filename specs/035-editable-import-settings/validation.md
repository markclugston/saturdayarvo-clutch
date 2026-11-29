# Validation: Editable CSV File Configurations

Run on 2026-11-29.

## Quality gates (ENG-001, DOT-001)

Each result is the last run after the code it covers stopped changing.

| Command | Result |
|---|---|
| `dotnet build saturdayarvo-clutch.slnx` (Debug and `-c Release`) | Pass, 0 warnings, 0 errors |
| `dotnet test tests/Clutch.API.Tests` (all, including SQL Server; covers the quickstart `Imports` and `Persistence` filter) | Pass after Phase 9: 896 of 896 (Debug) |
| `dotnet ef migrations has-pending-model-changes` | No pending changes |
| `dotnet list saturdayarvo-clutch.slnx package --vulnerable --include-transitive` | Pass, no vulnerable packages |
| Quickstart rename `git grep` (SC-006) | Pass, no output |
| `npm run lint` | Pass |
| `npm run typecheck` | Pass |
| `npm test` | Pass, 1333 of 1333 |
| `npm run build` | Pass (Vite reports a chunk larger than 500 kB) |
| `npm audit --omit=dev` | Pass, 0 vulnerabilities |
| `npm run test:e2e` (mocked API) | Pass, 61 of 61 |
| `npm run test:e2e:integration -- csv-file-configurations.spec.ts accounts-import.spec.ts accounts-transaction-delete.spec.ts active-import.spec.ts mortgages.spec.ts` | Pass after Phase 8: 32 of 33, and the other passed when rerun alone (see notes) |
| `npm run test:e2e:style-guide` | Pass, 676 of 676 (screenshot comparisons off by default) |
| Style-guide `import-configuration-*`, `import-review*` and `import-ended-dialog` states with `STYLE_SCREENSHOTS=1` | Pass, 44 of 44 |

Notes:

- Phase 9 changed only `ImportEndpoints.cs` and its tests. Reran the Debug build (0 warnings), all
  .NET tests, the .NET dependency scan (clean) and the `csv-file-configurations`, `accounts-import`
  and `active-import` integration journeys (13 of 13). The Release build and web gates were not
  rerun.
- Phase 8 changed only API code and .NET tests. A development API running under a debugger locked
  the Debug build output, so the full .NET test run used Release. After it was stopped, the Debug
  build passed and the integration journeys ran.
- That integration run had 1 failure while the style-guide screenshot suite was also running:
  deleting a transaction took 513 ms against a 500 ms limit
  (`accounts-transaction-delete.spec.ts`). The test passed alone once that suite had finished.
- The first integration run had 1 failure in the new configurations spec: the test navigated away
  before the review cancel request finished. The test now waits for the return to the account.
- One web unit run made while the browser suite was running had 3 failures in
  `ImportPage.test.tsx`. The file passed alone (91 of 91) and in the final full run.
- Not run: integration journeys `accounts-available-balance`, `admin-import-limits`,
  `asset-edit-lease`, `categories-groups` and `theme-selector`. None drives the import card.
- With `STYLE_SCREENSHOTS=1` on every state, screens this feature does not change (sign-in,
  sign-up, accounts, categories, import limits, navigation, mortgages) differed from their
  committed baselines, and the available balance states had none. Rerunning the differing screens
  with this feature's one shared style change removed still showed the differences, so they predate
  it.
- T064: 60 of those baselines were then rewritten and 24 available balance baselines added
  (2026-11-29, 13:07 to 13:42). The user approved keeping them. Compared afterwards with
  `STYLE_SCREENSHOTS=1` and `--update-snapshots=none`, the states matching those screens passed,
  354 of 354. The images were not reviewed by eye.

## Test-first record

- Foundational and user story 3 and 4 .NET tests were written before their code. They could not
  compile until it existed, so no separate failing run was made.
- The renamed schema tests failed (18) before the schema change.
- Web component tests for user stories 1 to 4 were written before the code but were not run until
  both existed.
- Added during review, failing before its fix: the server's mismatch message stayed after the
  values were changed.
- Phase 8: the T058, T060 and T061 tests failed (14) before their fixes. The T059 tests cover
  behaviour that already existed and passed at once.
- Phase 9: the T062 and T063 tests failed with a 500 before the fix. The T063 test runs the API on
  Kestrel with a small body limit, because the in-memory test server enforces none.

## Differences from the plan and tasks

- The web Phase 2 checkpoint (old screen under new names) was not built: `ImportPage.tsx` and
  `ImportMappingForm.tsx` went straight to the new screen, which Phases 3 and 4 required.
- `FloatingField` gains an opt-in `dimWhenDisabled` variant, used only by the import fields. It had
  no disabled appearance, so disabled panel fields looked editable. Other screens are unchanged.
- The migration adds the `ImportReviews` source check through `EXEC`. With the generated operation,
  a migration script failed with "Invalid column name"; applying through EF worked.
- Delete retries (3 attempts) when the new version token shows the configuration changed between
  its read and delete, so delete behaves as before.
- A configuration version sent with changes from a system configuration is ignored.
- `NamedImportSettingsMigrationTests.cs` now migrates to its own migration and asserts with SQL.
- `ImportMappingValidatorTests.cs` and `ImportStateService.cs` held no renamed names (T004, T008).
- File-level review rejections carry `errors.file` (FR-015, SEC-004), a key the API contract does
  not list.

## Query review (DOT-002)

Separate pass, by the implementing agent, over SQL captured from list, review creation (new,
updated and saved), confirm and delete.

| Check | Outcome |
|---|---|
| Query shape | List is one query (account filtered by owner, configurations by system or owner), now also projecting `Version`. Load, name check and delete filter by system or owner; the update reads and writes by ID and owner. No client evaluation. |
| Generated SQL | Parameterised. An update writes only changed columns `WHERE Id AND Version`; delete is also guarded by `Version`. The configuration write precedes the account lease. |
| Indexing | `IX_CsvFileConfigurations_OwnerUserId_Name` serves the owner and name filters; other lookups use primary keys; `IX_Accounts_CsvFileConfigurationId` serves delete blanking. No new index needed. |
| Round trips | No per-row query. A change adds the source read and name check before parsing, and repeats them inside the transaction because another request can invalidate them. |
| Performance | Configurations per user are few; no bottleneck found. |
| Concurrency | Integration tests cover update and delete racing each other and a save, delete racing confirm, two saves of one new name, the unique index, and rollback when the lease or review save fails. Delete and review creation lock the configuration before the account. |
| Audit rows | Only inserted; none updated or deleted. |

## Migration review (OPS-001, AUD-001)

`20261129002457_EditableCsvFileConfigurations`, reviewed as generated SQL for `Up` and `Down`, one
transaction each.

- Data loss: none. The table, columns, keys and indexes are renamed in place with `sp_rename`;
  three check constraints are dropped and added with the same conditions, and are trusted.
- Added: `CsvFileConfigurations.Version int NOT NULL DEFAULT 1`.
- Backfill: none needed. Reviews staged before deployment keep their ID or new name and confirm.
- Deployment: take a database backup, stop the old API, apply the migration, then deploy the API
  and web app together. The old API cannot run against the renamed schema.
- Rollback: run `Down` before deploying the previous version. It drops `Version` and reverses every
  rename. Updates made by this version are kept; only version numbers are lost. Reviews created by
  this version carry a configuration ID, which the previous version confirms.
- Scripts: plain and idempotent `Up` and `Down` scripts were run against SQL Server (up, down, up).
- Audit table: untouched; earlier rows keep their old event codes.

## Security review (SEC-001, SEC-003, SEC-004)

Separate pass over the full diff, by the implementing agent. No findings.

| Area | Outcome |
|---|---|
| Access control and authentication | Renamed endpoints require sign-in. Reads filter by system or owner; updates filter by owner, so system and other users' configurations cannot change. Another user's is reported as unavailable. System configurations cannot be deleted. |
| CSRF | Existing middleware covers review creation and delete; integration tests for both. |
| Input validation | ID and version formats, name and every value are checked before any write, per field; unchanged values come only from storage. The UI applies the same rules. |
| Injection | EF Core parameters; migration SQL holds constants only; names render as text. |
| Sensitive data | Names and direction values reject financial identifiers. Names are not logged; they appear in audit rows as data-model.md requires. Rejections disclose no other user's data. |
| Abuse | A configuration is saved only with a review that parses, behind the existing attempt limit. |
| Integrity and audit | Create, update and delete write their audit row in the same transaction. Version token and unique index close races. |
| Secrets, dependencies, third-party UI | None added; both scans clean. |

Phase 8 changes, separate pass by the implementing agent: no findings. `errors.file` and
`errors.configurationId` carry fixed messages with no file content or implementation detail. No
endpoint, authorization, query, schema or dependency changed, so the query and migration reviews
still apply. The .NET dependency scan was rerun and is clean.

Phase 9 changes, separate pass by the implementing agent: no findings. A cut off body and a body
over the server limit now return fixed messages with no exception text or limit. Only the exception
type is logged. Sign-in and anti-forgery checks still run before the body is read, and the server
limit is unchanged. Like the other rejections made before the account is read (no file, unreadable
body), a body over the server limit writes no audit row and uses no import attempt. No query,
schema or dependency changed.

## UI compliance checklist (WEB-001)

| Item | Result | Evidence |
|---|---|---|
| Only tokens used | Pass | Lint |
| No borders or divider lines on layout containers | Pass | Lint; the panel `fieldset` has no border |
| Transitions and reduced motion | Pass | None added; style-guide run |
| Surface hierarchy | Pass | Fields on `bg-raised` in the card; style-guide run |
| Existing primitives and variants | Pass | `FloatingField` (new `dimWhenDisabled` variant), `Button`, `StatusChip`, `DeleteDialog`, `CardTitle`, `ErrorMessage`, toast |
| Floating labels | Pass | Drop-down, name and every value use `FloatingField`; the file chooser keeps its heading label |
| Title Case and sentence case | Pass | Headings as requested; labels, buttons, chips and groups reviewed; messages are sentence case |
| % and $ fields | Not applicable | None |
| Numbers right aligned | Not applicable | No number or amount added |
| Navigation behaviour | Pass | Unchanged; `navigation.spec.ts` |
| Dark theme has no pure black or white | Pass | Style-guide run |
| Both themes verified | Pass | 32 new baselines (8 states, 2 themes, 2 widths); four inspected (disabled Light 1024, field errors Dark 1024, changed Light 1440, delete dialog Dark 1440) |
| WCAG 2.2 AA and contrast | Pass | Axe in style-guide and `csv-file-configurations.spec.ts` |
| Visible focus ring | Pass | Style-guide focus checks for the new states |
| Status not by colour alone | Pass | Chip and group names carry text; errors have text and an icon |
| List structure matches Assets | Not applicable | No list or table added or changed (plan) |
| List scrolling | Not applicable | As above |
| List actions, confirmation and states | Not applicable | As above |
| List differences approved | Not applicable | As above |

## Constitution completion review

- Applicable IDs and Constitution Check: plan.md; no deviations.
- ARC-001: configuration, update and name rules are in `Domain/Imports` without HTTP or EF types;
  UI is in clutch-web.
- Performance and observability: saving and reviewing show progress on the button (component
  tests); create, update and delete metrics are recorded. Create and update outcomes are tested
  through review creation; the instruments are unit tested.
- Reviews: the query, migration and security reviews were separate passes by the implementing
  agent, not by a second reviewer.
- `/speckit-converge` added Phase 8 (T058 to T061) and Phase 9 (T062 to T064), now implemented.
- Outstanding: `/speckit-converge` has not been rerun since Phase 9.
