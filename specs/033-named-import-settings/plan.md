# Implementation Plan: Named Import Settings

**Branch**: `033-named-import-settings` (git: `claude/csv-import-settings-945f4f`) | **Date**: 2026-11-29 | **Spec**: [spec.md](spec.md)

## Summary

A new `ImportSettings` table of named system and user settings replaces the per-account `AccountImportSettings` table, and each account holds a nullable reference to its remembered setting. An import review names either a saved setting, whose values the server loads, or new values plus a name; confirm creates and remembers the setting in the existing import transaction. The import page gains a settings drop-down with view, delete and new-entry actions.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**:

- Schema: one new table, new columns on `Accounts` and `ImportReviews`, one table dropped, seeded Bankwest row, one migration ([data-model.md](data-model.md)).
- API: settings read reshaped, new delete endpoint, review creation and confirm changed ([contracts/import-settings-api.md](contracts/import-settings-api.md)).
- UI: drop-down, details view, delete dialog, named entry form with per-field validation ([contracts/import-settings-ui.md](contracts/import-settings-ui.md)).
- No new packages or configuration.

**Unknowns**: None.

**Performance Goals**: Constitution defaults.

**Constraints**:

- The server is authoritative for a saved setting's values; the client sends only its ID.
- Settings load shows progress inside the import card, so the entry form is never unmounted by a settings refetch.
- `Accounts` gains a column, so migration tests that seed an earlier schema through the current EF model must seed with SQL.

**Scale/Scope**: One new entity and service, two changed import services, one migration, one page and its form.

## Constitution Check

*Procedure: `clutch-constitution-check` skill. Re-checked after Phase 1 design: no change.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Setting and name rules live in `Domain/Imports` without HTTP or EF types, UI stays in clutch-web, and only specified behaviour is built. | Review | PASS |
| DOT-001 | Yes | Changes stay in the existing .NET projects and targets. | Build, tests | PENDING |
| DOT-002 | Yes | All access is through EF Core, with name uniqueness, delete blanking and confirm concurrency tested against SQL Server. | Independent query review, provider-backed integration tests | PENDING |
| AUD-001 | Yes | Setting creation and deletion add rows to the Audit table only, in the same transaction as the change. | Audit tests, append-only check in query and migration reviews | PENDING |
| ENG-001 | Yes | Every behaviour change has unit, integration, component or browser tests. | Test tasks, quality gates | PENDING |
| OPS-001 | Yes | Existing health check and logging are kept, setting names are not logged, delete gains metrics, and the destructive migration has a rollback plan. | Migration review | PENDING |
| SEC-001 | Yes | Endpoints require authentication, queries filter by owner, and the existing anti-forgery middleware covers the delete. | Authorization tests, independent security review, dependency scans | PENDING |
| SEC-003 | Yes | Names and direction values reject financial identifiers (FR-021), and other users' settings are reported as not found. | Security review | PENDING |
| SEC-004 | Yes | Every rule in data-model.md is enforced in the UI and again on the server with per-field errors. | Validation tests in UI and server, security review | PENDING |
| WEB-001 | Yes | Existing primitives, floating fields and delete dialog are reused. | Frontend gates, UI compliance checklist | PENDING |
| Perf & Observability | Yes | Loading, reviewing and deleting show progress, and settings operations record OpenTelemetry metrics on the existing import meter. | Component and metrics tests | PENDING |

N/A: SEC-002 (no secrets, configuration or integrations change).

**Style guide sections**: §2 (cards), §4 (form controls), §5 (buttons, status chip, dialog, toast), §6 (tokens), §7 (Title Case), §9 (accessibility), §10 (primitive change below). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

**Primitive change**: `FloatingField` styles only direct `option` children, so it also styles `optgroup` for both themes; code and its test change together.

**List standard (§12)**: not applicable. No list or table is added or changed: the drop-down options are excluded by §12, and the details view is the fields of one record.

## Project Structure

### Documentation (this feature)

```text
specs/033-named-import-settings/
├── plan.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── import-settings-api.md
│   └── import-settings-ui.md
└── tasks.md             # /speckit-tasks output
```

### Source Code (files this feature touches)

```text
src/Clutch.API/
├── Domain/Imports/ImportSetting.cs                        # new
├── Domain/Imports/ImportSettingName.cs                    # new: name rules
├── Domain/Imports/ImportReview.cs                         # setting source
├── Domain/Accounts/Account.cs                             # remembered setting
├── Domain/Accounts/AccountDescriptionValidator.cs         # expose identifier check
├── Application/Imports/ImportSettingService.cs            # new; replaces AccountImportSettingsService.cs
├── Application/Imports/ImportMappingValidator.cs          # per-field errors
├── Application/Imports/ImportValidationException.cs       # carries field errors
├── Application/Imports/ImportMappingSettingsSerializer.cs # unreadable setting without throwing
├── Application/Imports/ImportReviewService.cs             # resolve selection
├── Application/Imports/ConfirmImportService.cs            # create and remember
├── Application/Imports/ImportMetrics.cs
├── Api/Endpoints/ImportEndpoints.cs
├── Infrastructure/DependencyInjection.cs
├── Infrastructure/Persistence/AppDbContext.cs
├── Infrastructure/Persistence/Entities/AccountImportSettings.cs   # deleted
└── Infrastructure/Persistence/Migrations/<ts>_NamedImportSettings.cs
tests/Clutch.API.Tests/
├── Unit/Imports/ImportSettingTests.cs                     # new
├── Unit/Imports/ImportMappingValidatorTests.cs            # new
├── Unit/Imports/ImportMappingSettingsSerializerTests.cs   # renamed from AccountImportSettingsServiceTests.cs
├── Unit/Imports/{ImportStateTests,ImportMetricsTests}.cs
├── Integration/Imports/ImportSettingsTests.cs             # replaces AccountImportSettingsTests.cs
├── Integration/Imports/*.cs                               # review requests and service construction
└── Integration/Persistence/                               # new NamedImportSettingsMigrationTests.cs; update
                                                           # ImportCoordination and SinglePersonAccountOwnership
src/clutch-web/
├── src/lib/api/schemas.ts (+ schemas.test.ts)
├── src/components/ui/floating-field.tsx (+ .test.tsx)
├── src/features/imports/api.ts (+ api.test.ts)
├── src/features/imports/ImportPage.tsx (+ .test.tsx)
├── src/features/imports/ImportMappingForm.tsx             # name, field errors; new test file
├── src/features/imports/ImportSettingPicker.tsx           # new (+ test)
├── src/features/imports/ImportSettingDetails.tsx          # new (+ test)
├── src/features/imports/DeleteImportSettingDialog.tsx     # new (+ test)
├── src/features/imports/importSettingValidation.ts        # new (+ test): UI rules
├── src/features/imports/importMappingLabels.ts            # new: labels shared by form and details
├── src/App.test.tsx
└── e2e/                                                   # import-settings and style-guide specs, and every
                                                           # spec that fills the mapping form or mocks settings
```

**Structure Decision**: Existing layout, following sibling files.

## Complexity Tracking

None.
