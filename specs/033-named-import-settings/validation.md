# Validation: Named Import Settings

Run on 2026-11-29.

## Quality gates (ENG-001, DOT-001)

Each result is the last run after the code it covers stopped changing.

| Command | Result |
|---|---|
| `dotnet build saturdayarvo-clutch.slnx` | Pass, 0 warnings, 0 errors |
| `dotnet test tests/Clutch.API.Tests` (all, including SQL Server; covers the quickstart `Imports` and `Persistence` filter) | Pass, 759 of 759 |
| `dotnet ef migrations has-pending-model-changes` | No pending changes |
| `dotnet list saturdayarvo-clutch.slnx package --vulnerable --include-transitive` | Pass, no vulnerable packages |
| `npm run lint` | Pass |
| `npm run typecheck` | Pass |
| `npm test` | Pass, 1186 of 1186 |
| `npm run build` | Pass (Vite reports a chunk larger than 500 kB) |
| `npm audit --omit=dev` | Pass, 0 vulnerabilities |
| `npm run test:e2e:style-guide` | Pass, 572 of 572 (screenshot comparisons off by default) |
| Style-guide `import-mapping`, `import-setting-*`, `import-review` and `import-ended` states with `STYLE_SCREENSHOTS=1` | Pass, 72 of 72 after regenerating the changed baselines |
| `npm run test:e2e:integration -- import-settings.spec.ts accounts-import.spec.ts accounts-transaction-delete.spec.ts active-import.spec.ts mortgages.spec.ts` | Pass, 32 of 32 |
| `npx playwright test navigation.spec.ts` (mocked API) | Pass, 36 of 36 |

Notes:

- One earlier web run had a single timing failure in `AmortizationScheduleAccount.test.tsx`
  (503 ms against a 500 ms limit). It passed in the later full runs; no mortgage source changed.
- An earlier integration run (32 of 32) used spare ports through a temporary config, since
  removed, because another session held port 5173. The final run used the standard command.
- Not run: integration journeys `admin-import-limits`, `asset-edit-lease`, `categories-groups` and
  `theme-selector`, and mocked-API journeys other than `navigation`. None reaches import.
- The `import-limits` and `import-limits-errors` screenshots differ from their baselines (last
  updated by feature 014). This feature does not change that page, so they were not updated.

## Test-first record

- Foundational .NET tests failed to compile before their implementation.
- Web unit and component tests failed before the UI was written (75 failures).
- The settings integration and metrics tests were written before their services but were not run
  until both existed.
- Added during review, each failing before its fix: undecodable text in `mapping` JSON, and
  leaving entry mode while settings load.

## Differences from the plan and tasks

- The backend of user stories 1, 2 and 4 was written with the foundational work: removing
  `AccountImportSettings` stopped the build until the services were replaced.
- `CsvImportParser.cs` now keys a number format failure by `numberFormat`, as the API contract
  requires.
- `AuditMigrationTests.cs` and `TransactionSequenceMigrationTests.cs` also seed with SQL, not
  only the two files in T014.
- A taken name returns `409 ImportSettingNameTaken` when it is the only failure. With other
  failing fields the response is `400` and lists `settingName` among them, so every field is
  reported at once (FR-019).
- The `clutch.import.settings_save.*` metrics are replaced by `clutch.import.setting_create.*`
  and `clutch.import.setting_delete.*`.
- The settings query is not cached between visits (`gcTime: 0`), and the first loaded selection
  is kept when a later refresh reports another remembered setting.
- `seed-data.sql` still creates `AccountImportSettings`. It was already behind the schema and was
  not changed.

## Query review (DOT-002)

Separate pass over SQL captured from the list, review, confirm and delete operations.

| Check | Outcome |
|---|---|
| Query shape | List is one query (account filtered by owner, settings by system or owner). Load, name check and delete filter by system or owner. Stored values are deserialized in memory after the read. |
| Generated SQL | Parameterised. New settings insert the setting and its audit row before the account update. A saved user setting is locked with a no-op `UPDATE` before the account update. |
| Indexing | `IX_ImportSettings_OwnerUserId_Name` serves the owner and name filters; `IX_Accounts_ImportSettingId` serves the delete blanking; other lookups use primary keys. No query filters `ImportReviews.ImportSettingId`. |
| Round trips | No per-row query. Confirm adds a name check and insert (new settings) or the lock (saved), plus one read when the saved setting is a system setting. |
| Performance | Settings per user are few; no bottleneck found. |
| Concurrency | Integration tests cover delete racing confirm (no deadlock) and two confirms of one new name. |
| Audit rows | Only inserted; none updated or deleted. |

## Migration review (OPS-001, AUD-001)

`20261128192630_NamedImportSettings`, reviewed as generated SQL for `Up` and `Down`, one
transaction each. Order matches data-model.md.

- Data loss: `AccountImportSettings` is dropped without copying (FR-016, intended).
- Other changes: a new table with the seeded Bankwest row, and nullable columns.
- Backfill: none. Reviews open during deployment have no setting source and cannot be confirmed;
  they expire within 5 minutes.
- Deployment: take a database backup, stop the old API, apply the migration, then deploy the API
  and web app. The old API cannot run after the migration, and the web and API must match.
- Rollback: deploy the previous version after running `Down`, which recreates an empty
  `AccountImportSettings`. User settings are lost; discarded account settings return only from
  the backup.
- Audit table: untouched.

## Security review (SEC-001, SEC-003, SEC-004)

Separate pass over the full diff, by the implementing agent.

| Finding | Severity | Status |
|---|---|---|
| `ImportMappingValidator.cs`: a `mapping` property name with an unpaired surrogate escape threw, returning 500 | Low | Fixed; unit test added |

| Area | Outcome |
|---|---|
| Access control and authentication | New delete endpoint requires sign-in. Every read, use, lock and delete filters by system or owner; another user's setting is reported as missing; system settings cannot be deleted. |
| CSRF | The existing middleware covers `DELETE`; integration test added. |
| Input validation | Saved values come only from storage. New names and values are validated in the UI and on the server, per field. Length limits run before the identifier expressions, which have a timeout. |
| Injection | EF Core parameters only; names render as text. |
| Sensitive data | Names and direction values reject financial identifiers. Setting names are not logged; they appear in audit rows as data-model.md requires. Errors disclose no internals. |
| Secrets, dependencies, third-party UI | None added; both scans clean. |
| Integrity and audit | Creation and deletion write their audit row in the same transaction as the change. |

## UI compliance checklist (WEB-001)

| Item | Result | Evidence |
|---|---|---|
| Only tokens used | Pass | Lint |
| No borders or divider lines on layout containers | Pass | Lint; the details panel uses tone and radius |
| Transitions and reduced motion | Pass | None added; style-guide run |
| Surface hierarchy | Pass | Details panel is `bg-raised` on the card; style-guide run |
| Existing primitives and variants | Pass | `FloatingField`, `Button`, `StatusChip`, `DeleteDialog`, `ErrorMessage`, toast. The planned `optgroup` styling is the only primitive change |
| Floating labels | Pass | Import Setting and Setting Name use `FloatingField` |
| Title Case and sentence case | Pass | New labels, buttons, headings and group names reviewed; messages are sentence case |
| % and $ fields | Not applicable | None |
| Numbers right aligned | Pass | Detail values `text-right tabular-nums`; component test, lint |
| Navigation behaviour | Pass | Unchanged; `navigation.spec.ts` |
| Dark theme has no pure black or white | Pass | Style-guide run |
| Both themes verified | Pass | New and changed screenshots in both themes at both widths; four inspected (details Dark 1440, saved Light 1024, entry errors Dark 1024, delete dialog Light 1440) |
| WCAG 2.2 AA and contrast | Pass | Axe in style-guide and `import-settings.spec.ts` |
| Visible focus ring | Pass | Style-guide focus checks for the four new states |
| Status not by colour alone | Pass | Chip and group names carry text; errors have text and an icon |
| List structure matches Assets | Not applicable | No list or table added or changed (plan) |
| List scrolling | Not applicable | As above |
| List actions, confirmation and states | Not applicable | As above |
| List differences approved | Not applicable | As above |

## Constitution completion review

- Applicable IDs and Constitution Check: plan.md; no deviations.
- ARC-001: setting and name rules are in `Domain/Imports` without HTTP or EF types; UI is in
  clutch-web; only specified behaviour was built.
- Performance and observability: the confirm timing test passed in the full .NET run; loading,
  reviewing and deleting show progress (component tests); create and delete metrics are tested.
- Convergence: `/speckit-converge` added T065 (a test for entering a deleted setting's name
  again). It is complete; the test passed on its first run because the behaviour already existed.
- Outstanding: `/speckit-converge` has not been re-run since T065.
