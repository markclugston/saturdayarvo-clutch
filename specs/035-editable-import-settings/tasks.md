---

description: "Task list for Editable CSV File Configurations"
---

# Tasks: Editable CSV File Configurations

**Input**: `specs/035-editable-import-settings/` (plan.md, spec.md, data-model.md, contracts/csv-file-configurations-api.md, contracts/csv-file-configurations-ui.md, quickstart.md)

**Tests**: REQUIRED (ENG-001). Write tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

API paths are under `src/Clutch.API/`, API test paths under `tests/Clutch.API.Tests/`, web paths under `src/clutch-web/`. `old → new` is a file rename; the type inside is renamed with it.

## Phase 2: Foundational - rename to CSV file configuration (blocks all stories)

- [X] T001 [P] Tests in new `Integration/Persistence/EditableCsvFileConfigurationsMigrationTests.cs` for every step and `Down` per data-model.md Migration (FR-019, SC-006, OPS-001)
- [X] T002 [P] Rename `Unit/Imports/ImportSettingTests.cs` → `CsvFileConfigurationTests.cs`; add `Update()` tests per data-model.md CsvFileConfiguration (FR-014, FR-014a, FR-019)
- [X] T003 [P] Renamed names in `Unit/Imports/ImportStateTests.cs` and renamed metric names in `Unit/Imports/ImportMetricsTests.cs` per data-model.md Renames (FR-019)
- [X] T004 [P] Rename `Unit/Imports/ImportMappingSettingsSerializerTests.cs` → `ImportMappingSerializerTests.cs`; renamed error keys in `Unit/Imports/ImportMappingValidatorTests.cs` (FR-019)
- [X] T005 Rename `Domain/Imports/ImportSetting{,Name}.cs` → `CsvFileConfiguration{,Name}.cs`; add `Version` and `Update()` per data-model.md (FR-014, FR-014a, FR-019, ARC-001)
- [X] T006 Renamed members in `Domain/Imports/ImportReview.cs` and `Domain/Accounts/Account.cs`; renamed and new event codes in `Domain/Audit/Audit.cs` per data-model.md (FR-019, AUD-001)
- [X] T007 In `Application/Imports/`, rename `ImportSettingService.cs` → `CsvFileConfigurationService.cs`, `ImportMappingSettingsSerializer.cs` → `ImportMappingSerializer.cs`; update DI (FR-019)
- [X] T008 Renames in `Application/Imports/{ImportMappingValidator,ImportMetrics,ImportReviewService,ConfirmImportService,ImportStateService}.cs` per data-model.md Renames (FR-019)
- [X] T009 Map renamed names, `Version` concurrency token and Bankwest seed in `Infrastructure/Persistence/AppDbContext.cs` per data-model.md (FR-019)
- [X] T010 Add migration `Infrastructure/Persistence/Migrations/<ts>_EditableCsvFileConfigurations.cs` and snapshot per data-model.md Migration and plan Constraints (FR-019, SC-006, OPS-001)
- [X] T011 Keep SQL seeds valid at their migration in `Integration/Persistence/{NamedImportSettings,ImportCoordination,SinglePersonAccountOwnership}MigrationTests.cs` per plan Constraints
- [X] T012 Rename `Integration/Imports/ImportSettingSeed.cs` → `CsvFileConfigurationSeed.cs` and `ImportSettingsTests.cs` → `CsvFileConfigurationsTests.cs`; renamed paths and fields per API contract Renames (FR-019)
- [X] T013 Renamed requests in other `Integration/Imports/*.cs` and `Integration/Admin/ImportLimitSettingsTests.cs` per contracts/csv-file-configurations-api.md Renames (FR-019)
- [X] T014 Renamed paths, fields, error codes and list `version` in `Api/Endpoints/ImportEndpoints.cs` per contracts/csv-file-configurations-api.md (FR-018, FR-019, SEC-001)
- [X] T015 [P] Tests for the renamed list (with `version`) and review `configurationId` in `src/lib/api/schemas.test.ts` per API contract (FR-019)
- [X] T016 Update `src/lib/api/schemas.ts` to pass T015 (FR-019)
- [X] T017 [P] Renamed paths and form fields in `src/features/imports/api.test.ts`, then `src/features/imports/api.ts` (FR-019)
- [X] T018 Rename `src/features/imports/ImportSettingPicker.tsx` → `CsvFileConfigurationPicker.tsx` (+ test): label, empty option, groups per UI contract Card layout (FR-019)
- [X] T019 Rename `src/features/imports/DeleteImportSettingDialog.tsx` → `DeleteCsvFileConfigurationDialog.tsx` (+ test) with UI contract Delete dialog text (FR-017, FR-019)
- [X] T020 Rename `src/features/imports/importSettingValidation.ts` → `csvFileConfigurationValidation.ts` (+ test); update imports in `ImportPage.tsx` and `App.test.tsx` (FR-019)

**Checkpoint**: build and fast tests pass with the old screen behaviour under the new names.

---

## Phase 3: User Story 1 - Guided two-step import screen (Priority: P1) 🎯 MVP

**Goal**: FR-005 to FR-009 | **Independent Test**: confirm headings and disabled controls, choose a file and a configuration, and confirm the review button becomes enabled.

- [X] T021 [P] [US1] Step 2 completeness tests per data-model.md Validation rules in `src/features/imports/csvFileConfigurationValidation.test.ts` (FR-008)
- [X] T022 [P] [US1] Tests in `src/features/imports/ImportPage.test.tsx` for every US1 scenario and the UI contract Enablement table (FR-005, FR-006, FR-007, FR-009, FR-017, SC-003)
- [X] T023 [US1] Step 2 completeness in `src/features/imports/csvFileConfigurationValidation.ts` (FR-008)
- [X] T024 [US1] Step headings and enablement in `src/features/imports/ImportPage.tsx` per UI contract Card layout and Enablement (FR-005, FR-006, FR-007, FR-009, FR-017)

**Checkpoint**: US1 web tests pass.

---

## Phase 4: User Story 2 - Always-visible, editable configuration (Priority: P1)

**Goal**: FR-001 to FR-004 | **Independent Test**: select "Bankwest" and see its name and values in editable controls with no view button; clear it and see blanks.

- [X] T025 [P] [US2] Tests in `src/features/imports/ImportMappingForm.test.tsx` for the UI contract Configuration panel: controlled, name first, chip, column text, layout controls (FR-002, FR-003, FR-004, SC-001)
- [X] T026 [P] [US2] Tests in `src/features/imports/ImportPage.test.tsx` for US2 scenarios 1–3, panel filled on selection, new file keeps values (FR-001, FR-002, FR-003)
- [X] T027 [US2] Make `src/features/imports/ImportMappingForm.tsx` a controlled panel with no own submit per UI contract Configuration panel (FR-002, FR-003, FR-004)
- [X] T028 [US2] Replace details view and entry mode with the panel in `src/features/imports/ImportPage.tsx`; delete `ImportSettingDetails.tsx` and its test (FR-001, FR-002)
- [X] T029 [US2] Delete `src/features/imports/importMappingLabels.ts` if T028 leaves it unused; otherwise keep it

**Checkpoint**: US1 and US2 web tests pass.

---

## Phase 5: User Story 3 - Save a changed configuration while starting a review (Priority: P1)

**Goal**: FR-010 to FR-014b | **Independent Test**: rename "Bankwest" to "Bankwest Credit", change the date format, save and review, then find "Bankwest Credit" on another account.

- [X] T030 [P] [US3] Tests in `Integration/Imports/CsvFileConfigurationsTests.cs` for each data-model.md Transitions row, rollback, delete during save, audit (FR-011, FR-013, FR-014, FR-014a, AUD-001, DOT-002)
- [X] T031 [P] [US3] Tests in `Integration/Imports/CsvFileConfigurationsTests.cs` for US3 scenarios 9–12, staged review keeping its values, pre-deployment confirm (FR-014b, FR-018, SC-002)
- [X] T032 [P] [US3] Update metric tests in `Unit/Imports/ImportMetricsTests.cs` per data-model.md (Perf & Observability)
- [X] T033 [P] [US3] Change-detection tests in `src/features/imports/csvFileConfigurationValidation.test.ts` per UI contract Review button (FR-010, SC-005)
- [X] T034 [P] [US3] Tests for the four review form shapes and `configurationId` response in `src/features/imports/api.test.ts` per API contract (FR-011)
- [X] T035 [P] [US3] Tests in `src/features/imports/ImportPage.test.tsx` for US3 scenarios 1–8 and UI contract Review button and Messages (FR-010, FR-011, FR-012, SC-002, SC-005)
- [X] T036 [US3] Version, name check excluding own ID and update with audit in `Application/Imports/CsvFileConfigurationService.cs` per data-model.md (FR-013, FR-014, FR-014a, AUD-001)
- [X] T037 [US3] Save the configuration in the review transaction and set `CsvFileConfigurationId` in `Application/Imports/ImportReviewService.cs` per data-model.md Transitions (FR-011, FR-014b)
- [X] T038 [US3] Add the update metric in `Application/Imports/ImportMetrics.cs` per data-model.md (Perf & Observability)
- [X] T039 [US3] Accept the changed-configuration forms, return `configurationId`, map `CsvFileConfigurationChanged` in `Api/Endpoints/ImportEndpoints.cs` (FR-011, SEC-001)
- [X] T040 [US3] Change detection in `src/features/imports/csvFileConfigurationValidation.ts` and review form shapes in `src/features/imports/api.ts` (FR-010, FR-011)
- [X] T041 [US3] Button label, pending text, discard on select or clear, save success and conflict messages in `src/features/imports/ImportPage.tsx` (FR-010, FR-011, FR-012)

**Checkpoint**: US3 API and web tests pass.

---

## Phase 6: User Story 4 - Server-validated review (Priority: P2)

**Goal**: FR-015, FR-016 | **Independent Test**: bypass the UI with a duplicate name, invalid values and a mismatched file; each is rejected with its field identified.

- [X] T042 [P] [US4] Tests in `Integration/Imports/CsvFileConfigurationsTests.cs` for US4 scenarios and every API contract `400`/`409` row, nothing saved (FR-015, SEC-001, SEC-003, SEC-004, SC-004)
- [X] T043 [P] [US4] Tests in `src/features/imports/csvFileConfigurationValidation.test.ts` for every data-model.md Validation rule and UI contract message (FR-016, SEC-004)
- [X] T044 [P] [US4] Tests in `src/features/imports/ImportPage.test.tsx`: UI validation on activation, field errors, focus first, server errors on fields (FR-016)
- [X] T045 [US4] Validate selection form, version, name and values before any write in `Application/Imports/ImportReviewService.cs` per data-model.md (FR-015, SEC-004)
- [X] T046 [US4] Map every API contract rejection to its status, code and key in `Api/Endpoints/ImportEndpoints.cs` (FR-015)
- [X] T047 [US4] Run UI validation on activation in `src/features/imports/ImportPage.tsx` and show errors in `ImportMappingForm.tsx` (FR-016)

**Checkpoint**: US4 API and web tests pass.

---

## Phase 7: Completion Gates

- [X] T048 Rename `e2e/import-settings.spec.ts` → `e2e/csv-file-configurations.spec.ts` covering user stories 1–4 against the real API (WEB-001, SC-001, SC-002, SC-003, SC-004, SC-005)
- [X] T049 Drive the new import card in `e2e/fixtures.ts` and the accounts-import, accounts-transaction-delete, active-import, mortgages and navigation specs (ENG-001, FR-019)
- [X] T050 Add the disabled, filled, changed and field-error panel states and delete dialog to `e2e/style-guide.spec.ts`, both themes (WEB-001)
- [X] T051 Update `.specify/docs/code-index.md` to the new file names
- [X] T052 Run the rename `git grep` from quickstart.md and fix every hit (FR-019, SC-006)
- [X] T053 Independent query review of list, review, update, confirm and delete queries, incl. audit append-only (DOT-002, AUD-001, `clutch-data-access`)
- [X] T054 Migration review with rollback and no-backfill plan (OPS-001, AUD-001, `clutch-data-access`)
- [X] T055 Independent security review of the full diff (SEC-001, SEC-003, SEC-004, `clutch-security-review`)
- [X] T056 Validate every UI compliance checklist item in both themes; record each result in `specs/035-editable-import-settings/validation.md` (WEB-001, `clutch-ui-style`)
- [X] T057 Run the commands in `specs/035-editable-import-settings/quickstart.md`; record results in `validation.md` (ENG-001, DOT-001, Perf & Observability)

---

## Dependencies & Execution Order

- Foundational → US1 → US2 → US3 → US4 → Completion Gates.
- T005 before T006–T009; T010 needs T009; T016 needs T015; T018–T020 need T017.
- US2 builds on US1's `ImportPage.tsx` (T024); US3 needs the controlled panel (T027, T028); US4 extends T037, T039 and T041.
- T048–T050 need every story; T052 needs T051.

## Parallel Opportunities

- Foundational: T001–T004, then T015, T017
- US1: T021, T022
- US2: T025, T026
- US3: T030–T035
- US4: T042–T044

## Implementation Strategy

MVP = Foundational rename + User Story 1. Deliver stories incrementally; each must pass its own tests before the next starts. US1–US3 together replace 033's view and entry modes, so ship them together.

---

## Phase 8: Convergence

- [X] T058 CRITICAL Test first in `Integration/Imports/CsvFileConfigurationsTests.cs`, then return `errors.file` with the reason for every file-level review rejection (no file or unreadable multipart in `Api/Endpoints/ImportEndpoints.cs`; empty, malformed or over the size limit in `Application/Imports/ImportReviewService.cs`), keeping existing `code` keys and saving nothing per SEC-004, FR-015, SC-004, US4/AC1 (partial)
- [X] T059 CRITICAL Add tests in `Integration/Imports/CsvFileConfigurationsTests.cs` that review creation records `clutch.import.configuration_create.*` and `configuration_update.*` with the right outcome for a created, updated, unchanged, rejected, rolled back and failed save, and records neither for an unchanged saved configuration per ENG-001, plan: observability (missing)
- [X] T060 Test first, then record the success outcome, not `name_taken` or `changed`, when a retried creation attempt finds the review its first attempt committed, in `Application/Imports/ImportReviewService.cs` per data-model.md Transitions, Perf & Observability (partial)
- [X] T061 Test first, then include `errors.configurationId`, beside the failing field's own error, when a request has no `configurationId` and only one of `configurationName` or `mapping`, in `Application/Imports/ImportReviewService.cs` per contracts/csv-file-configurations-api.md `400` rows (contradicts)

---

## Phase 9: Convergence

- [X] T062 CRITICAL Test first in `Integration/Imports/CsvFileConfigurationsTests.cs` with a multipart body cut off before its closing boundary, then return `400` with `errors.file` instead of `500` when reading the form throws `IOException`, in `Api/Endpoints/ImportEndpoints.cs`, disclosing no exception text and saving nothing per FR-015, SEC-004, SC-004, US4/AC1 (partial)
- [X] T063 CRITICAL Test first on a server that enforces the request body limit, then return `413` with `errors.code` `FileSizeLimitExceeded` and `errors.file` instead of `500` when reading the form throws `BadHttpRequestException` for a body over that limit, in `Api/Endpoints/ImportEndpoints.cs`, disclosing no server limit or exception text and saving nothing per FR-015, SEC-004, SC-004 (partial)
- [X] T064 Ask the user whether to keep the 60 modified and 24 new available balance baselines, written during this feature's screenshot runs for screens it does not change, in `e2e/style-guide.spec.ts-snapshots/`; restore or remove them only on approval, and make the screenshot note in `specs/035-editable-import-settings/validation.md` match the result per plan: touched files, ENG-001 (unrequested)
