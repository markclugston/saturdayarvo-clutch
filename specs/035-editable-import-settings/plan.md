# Implementation Plan: Editable CSV File Configurations

**Branch**: `035-editable-import-settings` | **Date**: 2026-11-29 | **Spec**: [spec.md](spec.md)

## Summary

The import concept 033 calls an "import setting" is renamed "CSV file configuration" across UI, API, code and database (FR-019), with a migration that renames objects in place so no data moves. The import page's settings view and entry mode merge into one always-visible, controlled configuration panel under two numbered steps, disabled until a file's header is read. When the panel differs from the selected configuration, review creation sends the name and values with it, and the server validates everything, then saves the configuration (new, or a user configuration updated in place under its version check) in the same transaction that creates the review. Confirm then only remembers the saved configuration's ID.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`), as extended by `specs/033-named-import-settings`.

**Feature-specific changes**:

- Schema: rename of the configuration table, its columns, index, constraints and the referencing columns on `Accounts` and `ImportReviews`; new `Version` concurrency column; one migration ([data-model.md](data-model.md)).
- API: paths, fields and error codes renamed; list adds `version`; review creation accepts a changed configuration and saves it; review response adds `configurationId` ([contracts/csv-file-configurations-api.md](contracts/csv-file-configurations-api.md)).
- UI: renamed labels and modules, step headings, configuration panel replacing details view and entry mode, change tracking, button label ([contracts/csv-file-configurations-ui.md](contracts/csv-file-configurations-ui.md)).
- Observability: configuration metric names renamed, update metric added ([data-model.md](data-model.md)).
- No new packages or configuration.

**Unknowns**: None. No `research.md`.

**Performance Goals**: Constitution defaults.

**Constraints**:

- The rename uses EF `RenameTable`, `RenameColumn` and `RenameIndex` (`sp_rename`), never drop and recreate, so stored configurations, account selections and review references survive (SC-006).
- The rename is breaking for the API, so web client and API deploy together; reviews staged before deployment keep working because only names change.
- Audit rows written before deployment keep their old event codes (AUD-001); new rows use the new codes.
- A configuration is saved after the file parses and before the import lease is taken, inside the review transaction, so any later failure rolls the save back (spec Assumptions), and the configuration row is locked before the account row, matching delete's lock order.
- New reviews always carry `CsvFileConfigurationId`, never `NewCsvFileConfigurationName`. Confirm keeps its create-on-confirm path only for reviews staged before deployment; it is otherwise unchanged.
- A review keeps its `MappingJson` snapshot, so updating a configuration never alters a staged review (FR-014b).
- `CsvFileConfiguration` stops being immutable; system configurations still reject change in the domain.
- `ImportMapping`, `ImportMappingForm` and `ImportMappingValidator` name the values, not the configuration, and keep their names.
- `.specify/docs/code-index.md` is updated to the new file names in the same change.

**Scale/Scope**: A cross-cutting rename of one entity and its service, endpoints, UI modules and tests, plus one domain change, two changed services, one migration and one reworked page.

## Constitution Check

*Procedure: `clutch-constitution-check` skill. Re-checked after Phase 1 design: no change.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Update rules (system read only, version bump, name) live in `Domain/Imports/CsvFileConfiguration.cs` without HTTP or EF types; only specified behaviour and the requested rename are built. | Review | PASS |
| DOT-001 | Yes | Changes stay in the existing .NET projects and targets. | Build, tests | PENDING |
| DOT-002 | Yes | EF Core only; the in-place rename, save-with-review rollback, version conflict, rename uniqueness and delete-during-save are tested against SQL Server. | Independent query review, provider-backed integration tests | PENDING |
| AUD-001 | Yes | Creation, deletion and the new update event add Audit rows in the same transaction; old rows keep their codes and nothing updates or deletes audit rows. | Audit tests, append-only check in query and migration reviews | PENDING |
| ENG-001 | Yes | Every behaviour change has unit, integration, component or browser tests, including SC-003 to SC-006; renamed tests keep their coverage. | Test tasks, quality gates | PENDING |
| OPS-001 | Yes | Configuration names stay out of logs; metrics are renamed and update gains one; the rename migration has a tested rollback. | Migration review | PENDING |
| SEC-001 | Yes | Renamed endpoints stay authenticated and anti-forgery protected; updates filter by owner, and system or other users' configurations cannot be changed. | Authorization tests, independent security review, dependency scans | PENDING |
| SEC-003 | Yes | Names and direction values keep the financial identifier rule; other users' configurations are reported as unavailable. | Security review | PENDING |
| SEC-004 | Yes | Every rule in [data-model.md](data-model.md) runs in the panel and again on the server before anything is saved, with per-field errors. | Validation tests in UI and server, security review | PENDING |
| WEB-001 | Yes | Existing primitives, `FloatingField`, `StatusChip` and delete dialog are reused; headings and labels in Title Case. | Frontend gates, UI compliance checklist | PENDING |
| Perf & Observability | Yes | Saving and reviewing show progress on the button; configuration operations record metrics on the existing import meter. | Component and metrics tests | PENDING |

N/A: SEC-002 (no secrets, configuration or integrations change).

**Style guide sections**: §2 (cards), §4 (form controls, disabled state), §5 (buttons, status chip, dialog), §6 (tokens), §7 (Title Case), §9 (accessibility). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

**List standard (§12)**: not applicable. No list or table is added or changed; the panel is the fields of one record.

## Project Structure

### Documentation (this feature)

```text
specs/035-editable-import-settings/
├── plan.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── csv-file-configurations-api.md
│   └── csv-file-configurations-ui.md
└── tasks.md             # /speckit-tasks output
```

### Source Code (files this feature touches)

`old → new` marks a rename; the type inside is renamed with it.

```text
src/Clutch.API/
├── Domain/Imports/ImportSetting.cs → CsvFileConfiguration.cs           # Version, Update()
├── Domain/Imports/ImportSettingName.cs → CsvFileConfigurationName.cs
├── Domain/Imports/ImportReview.cs                                      # renamed properties
├── Domain/Accounts/Account.cs                                          # CsvFileConfigurationId, RememberCsvFileConfiguration
├── Domain/Audit/Audit.cs                                               # renamed and new event codes
├── Application/Imports/ImportSettingService.cs → CsvFileConfigurationService.cs  # version; name check excluding own ID
├── Application/Imports/ImportMappingSettingsSerializer.cs → ImportMappingSerializer.cs
├── Application/Imports/ImportReviewService.cs                          # changed-configuration selection; save in review transaction
├── Application/Imports/ConfirmImportService.cs                         # renames only
├── Application/Imports/ImportMappingValidator.cs                       # renamed error keys
├── Application/Imports/ImportMetrics.cs                                # renamed metrics, update metric
├── Api/Endpoints/ImportEndpoints.cs                                    # paths and form fields
├── Infrastructure/DependencyInjection.cs
├── Infrastructure/Persistence/AppDbContext.cs                          # names, Version token, seed
└── Infrastructure/Persistence/Migrations/<ts>_EditableCsvFileConfigurations.cs
tests/Clutch.API.Tests/
├── Unit/Imports/ImportSettingTests.cs → CsvFileConfigurationTests.cs
├── Unit/Imports/{ImportStateTests,ImportMetricsTests}.cs
├── Integration/Imports/ImportSettingsTests.cs → CsvFileConfigurationsTests.cs  # save, update, conflicts, rollback, audit
├── Integration/Imports/ImportSettingSeed.cs → CsvFileConfigurationSeed.cs
├── Integration/Imports/*.cs, Integration/Admin/ImportLimitSettingsTests.cs     # renamed requests and names
├── Integration/Persistence/EditableCsvFileConfigurationsMigrationTests.cs      # new: rename keeps data, Version 1, rollback
└── Integration/Persistence/{NamedImportSettings,ImportCoordination,SinglePersonAccountOwnership}MigrationTests.cs  # SQL seeds use names valid at their migration
src/clutch-web/
├── src/lib/api/schemas.ts (+ schemas.test.ts)
├── src/features/imports/api.ts (+ api.test.ts)
├── src/features/imports/ImportPage.tsx (+ .test.tsx)                   # steps, panel, button label, enablement
├── src/features/imports/ImportMappingForm.tsx (+ .test.tsx)            # controlled panel fields, no own submit
├── src/features/imports/ImportSettingPicker.tsx → CsvFileConfigurationPicker.tsx (+ test)
├── src/features/imports/DeleteImportSettingDialog.tsx → DeleteCsvFileConfigurationDialog.tsx (+ test)
├── src/features/imports/importSettingValidation.ts → csvFileConfigurationValidation.ts (+ test)  # completeness, change detection
├── src/features/imports/ImportSettingDetails.tsx (+ test)              # deleted
├── src/App.test.tsx
└── e2e/import-settings.spec.ts → csv-file-configurations.spec.ts; fixtures.ts, style-guide.spec.ts and every spec that drives the import card
.specify/docs/code-index.md                                                        # new file names
```

**Structure Decision**: Existing layout, following sibling files.

## Complexity Tracking

None.
