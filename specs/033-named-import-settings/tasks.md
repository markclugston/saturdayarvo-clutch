---

description: "Task list for Named Import Settings"
---

# Tasks: Named Import Settings

**Input**: `specs/033-named-import-settings/` (plan.md, spec.md, data-model.md, contracts/import-settings-api.md, contracts/import-settings-ui.md, quickstart.md)

**Tests**: REQUIRED (ENG-001). Write tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

API paths are under `src/Clutch.API/`, API test paths under `tests/Clutch.API.Tests/`, web paths under `src/clutch-web/`.

## Phase 2: Foundational (blocks all stories)

- [X] T001 [P] Tests for `ImportSetting` (system vs user, immutable) and `ImportSettingName` rules in new `Unit/Imports/ImportSettingTests.cs` per data-model.md (FR-001, FR-002, FR-021)
- [X] T002 [P] Per-field error and required-value tests, including direction values rejecting identifiers, in new `Unit/Imports/ImportMappingValidatorTests.cs` per data-model.md Validation rules (FR-019, FR-021)
- [X] T003 [P] Rename `Unit/Imports/AccountImportSettingsServiceTests.cs` to `Unit/Imports/ImportMappingSettingsSerializerTests.cs`; add unreadable-values cases that do not throw
- [X] T004 [P] Setting-source invariant tests (exactly one source on a new review, both cleared on end) in `Unit/Imports/ImportStateTests.cs` per data-model.md ImportReview
- [X] T005 [P] Tests in new `Integration/Persistence/NamedImportSettingsMigrationTests.cs` for every step and `Down` per data-model.md Migration (FR-012, FR-016)
- [X] T006 Expose the financial identifier check from `Domain/Accounts/AccountDescriptionValidator.cs` for name and direction rules (FR-021, SEC-003)
- [X] T007 Create `Domain/Imports/ImportSetting.cs` and `Domain/Imports/ImportSettingName.cs` per data-model.md ImportSetting and Validation rules (FR-001, FR-002, FR-013, FR-021)
- [X] T008 Add the setting source to `Domain/Imports/ImportReview.cs` and the remembered setting to `Domain/Accounts/Account.cs` per data-model.md
- [X] T009 [P] Report every failing field by key in `Application/Imports/ImportMappingValidator.cs` and `Application/Imports/ImportValidationException.cs` (FR-019, SEC-004)
- [X] T010 [P] Return an unreadable result instead of throwing in `Application/Imports/ImportMappingSettingsSerializer.cs`
- [X] T011 [P] Add `ImportSettingCreated` and `ImportSettingDeleted` event codes in `Domain/Audit/Audit.cs` per data-model.md Audit events (AUD-001)
- [X] T012 Map data-model.md changes and Bankwest seed in `Infrastructure/Persistence/AppDbContext.cs`; delete `Infrastructure/Persistence/Entities/AccountImportSettings.cs` (FR-001, FR-012, FR-015)
- [X] T013 Add migration `Infrastructure/Persistence/Migrations/<ts>_NamedImportSettings.cs` and snapshot per data-model.md Migration (FR-012, FR-016)
- [X] T014 Seed earlier schemas with SQL in `Integration/Persistence/ImportCoordinationMigrationTests.cs` and `Integration/Persistence/SinglePersonAccountOwnershipMigrationTests.cs` per plan Constraints
- [X] T015 [P] Schema tests for the reshaped settings response and confirm without `settingsSaved` in `src/lib/api/schemas.test.ts` per contracts/import-settings-api.md
- [X] T016 Update the settings and confirm schemas in `src/lib/api/schemas.ts` per contracts/import-settings-api.md

**Checkpoint**: build and fast tests pass.

---

## Phase 3: User Story 1 - Import with a saved setting (Priority: P1) 🎯 MVP

**Goal**: FR-003 to FR-009, FR-018, FR-020 | **Independent Test**: import into a new account with "Bankwest", start another import and confirm "Bankwest" is preselected.

- [X] T017 [P] [US1] Replace `Integration/Imports/AccountImportSettingsTests.cs` with `ImportSettingsTests.cs`: GET and `settingId` review cases per contracts/import-settings-api.md (FR-003, FR-005, FR-018, SC-004)
- [X] T018 [P] [US1] Saved-ID confirm tests per data-model.md Confirm in `Integration/Imports/ImportSettingsTests.cs` (FR-008, FR-009, FR-020, SC-001, SC-002)
- [X] T019 [P] [US1] Send `settingId` in review requests and update service construction in the other `Integration/Imports/*.cs` tests (FR-020)
- [X] T020 [P] [US1] Tests for the settings query and `settingId` review form in `src/features/imports/api.test.ts` per contracts/import-settings-api.md (FR-005)
- [X] T021 [P] [US1] `optgroup` styling tests for both themes in `src/components/ui/floating-field.test.tsx` per plan Primitive change (WEB-001)
- [X] T022 [P] [US1] Component tests in new `src/features/imports/ImportSettingPicker.test.tsx`: empty option, groups, system marker not colour alone, remembered initial value (FR-003, FR-004, FR-007)
- [X] T023 [P] [US1] Saved setting mode and its contract messages in `src/features/imports/ImportPage.test.tsx` and `src/App.test.tsx` (FR-006, FR-007, FR-020)
- [X] T024 [US1] Replace `Application/Imports/AccountImportSettingsService.cs` with `ImportSettingService.cs` (list, load by ID); register in `Infrastructure/DependencyInjection.cs` (FR-003, FR-018)
- [X] T025 [US1] Resolve a saved `settingId` and record it on the review in `Application/Imports/ImportReviewService.cs` per data-model.md (FR-005, FR-006, FR-020)
- [X] T026 [US1] Lock and remember a saved setting, drop `settingsSaved`, in `Application/Imports/ConfirmImportService.cs` per data-model.md Confirm (FR-008, FR-009)
- [X] T027 [US1] Reshape GET settings and accept `settingId` on review creation in `Api/Endpoints/ImportEndpoints.cs` per contracts/import-settings-api.md (FR-003, FR-018, SEC-001)
- [X] T028 [US1] Update the settings query and review request in `src/features/imports/api.ts` (FR-005)
- [X] T029 [US1] Style `optgroup` children in `src/components/ui/floating-field.tsx` (WEB-001)
- [X] T030 [US1] Create `src/features/imports/ImportSettingPicker.tsx` per contracts/import-settings-ui.md (FR-003, FR-004, FR-007)
- [X] T031 [US1] Saved setting mode, messages and post-confirm invalidation in `src/features/imports/ImportPage.tsx` per contracts/import-settings-ui.md (FR-006, FR-007, FR-008)

**Checkpoint**: US1 API and web tests pass.

---

## Phase 4: User Story 2 - Create and name new settings (Priority: P1)

**Goal**: FR-002, FR-010, FR-011, FR-019, FR-021 | **Independent Test**: import into one account with new named settings, then select that name on another account.

- [X] T032 [P] [US2] New-name tests in `Integration/Imports/ImportSettingsTests.cs`: US2 scenarios, name Edge Cases, creation audit row only on success (FR-002, FR-011, FR-019, SC-003, SC-004, AUD-001)
- [X] T033 [P] [US2] Setting-created metric tests in `Unit/Imports/ImportMetricsTests.cs` (Perf & Observability)
- [X] T034 [P] [US2] Tests in new `src/features/imports/importSettingValidation.test.ts` for every data-model.md Validation rule and contract message (FR-002, FR-019, SEC-004)
- [X] T035 [P] [US2] Tests in new `src/features/imports/ImportMappingForm.test.tsx`: name first and blank, prefilled or blank values, field errors incl. server, focus first invalid (FR-010, FR-019)
- [X] T036 [P] [US2] Entry mode tests in `src/features/imports/ImportPage.test.tsx` and `src/features/imports/api.test.ts`: enter and return, selection unchanged, name taken at confirm (FR-010, FR-011)
- [X] T037 [US2] Validate `settingName` and `mapping` and record the new name in `Application/Imports/ImportReviewService.cs` per contracts/import-settings-api.md (FR-002, FR-019, FR-021)
- [X] T038 [US2] Create, audit and remember new settings per data-model.md Confirm in `Application/Imports/ConfirmImportService.cs`; add the metric in `Application/Imports/ImportMetrics.cs` (FR-011, FR-009, AUD-001)
- [X] T039 [US2] Accept `settingName` and `mapping` and map `ImportSettingNameTaken` in `Api/Endpoints/ImportEndpoints.cs` (FR-002, FR-019)
- [X] T040 [US2] Create `src/features/imports/importSettingValidation.ts` and `src/features/imports/importMappingLabels.ts` (FR-019)
- [X] T041 [US2] Add the name field, prefill, `noValidate` and per-field errors in `src/features/imports/ImportMappingForm.tsx` per contracts/import-settings-ui.md Entry mode (FR-010, FR-019)
- [X] T042 [US2] Entry mode in `src/features/imports/ImportPage.tsx` and the new-settings request in `src/features/imports/api.ts` (FR-010, FR-011)

**Checkpoint**: US2 API and web tests pass.

---

## Phase 5: User Story 3 - Check the selected settings (Priority: P2)

**Goal**: FR-004, FR-017 | **Independent Test**: select "Bankwest" and verify every value it holds is shown before review.

- [X] T043 [P] [US3] Tests in new `src/features/imports/ImportSettingDetails.test.tsx`: every value, chip, column text with, beyond and without a file, follows selection (FR-004, FR-017, SC-005)
- [X] T044 [P] [US3] Disclosure tests in `src/features/imports/ImportPage.test.tsx` (FR-017)
- [X] T045 [US3] Create `src/features/imports/ImportSettingDetails.tsx` using `importMappingLabels.ts` per contracts/import-settings-ui.md Setting details (FR-004, FR-017)
- [X] T046 [US3] Add the View Setting disclosure in `src/features/imports/ImportPage.tsx` (FR-017, SC-005)

**Checkpoint**: US3 web tests pass.

---

## Phase 6: User Story 4 - Delete a user setting (Priority: P2)

**Goal**: FR-013, FR-014, FR-015, FR-018 | **Independent Test**: delete a setting remembered by two accounts; it is gone and both drop-downs are empty.

- [X] T047 [P] [US4] Delete tests in `Integration/Imports/ImportSettingsTests.cs` for US4 scenarios, delete Edge Cases, audit and anti-forgery (FR-013, FR-014, FR-015, FR-018, SC-006)
- [X] T048 [P] [US4] Delete metric tests in `Unit/Imports/ImportMetricsTests.cs` (Perf & Observability, OPS-001)
- [X] T049 [P] [US4] Delete request tests in `src/features/imports/api.test.ts` (FR-014)
- [X] T050 [P] [US4] Tests in new `src/features/imports/DeleteImportSettingDialog.test.tsx` for every dialog text, confirm and cancel (FR-014)
- [X] T051 [P] [US4] Tests in `src/features/imports/ImportPage.test.tsx`: action for user settings only, empty focused drop-down after delete, all settings queries invalidated (FR-013, FR-015)
- [X] T052 [US4] Delete with audit in one save in `Application/Imports/ImportSettingService.cs` per data-model.md Delete; add the metric in `Application/Imports/ImportMetrics.cs` (FR-014, FR-015, AUD-001)
- [X] T053 [US4] Add `DELETE /api/import-settings/{settingId}` in `Api/Endpoints/ImportEndpoints.cs` per contracts/import-settings-api.md (FR-013, FR-018, SEC-001)
- [X] T054 [US4] Add the delete request in `src/features/imports/api.ts` and create `src/features/imports/DeleteImportSettingDialog.tsx` (FR-014)
- [X] T055 [US4] Wire Delete Setting into `src/features/imports/ImportPage.tsx` per contracts/import-settings-ui.md Delete dialog (FR-013, FR-015)

**Checkpoint**: US4 API and web tests pass.

---

## Phase 7: Completion Gates

- [X] T056 Rewrite `e2e/import-settings.spec.ts` for user stories 1–4 against the real API (WEB-001, SC-001, SC-002, SC-003, SC-005, SC-006)
- [X] T057 Select or enter named settings in `e2e/accounts-import.spec.ts`, `e2e/accounts-transaction-delete.spec.ts`, `e2e/active-import.spec.ts`, `e2e/mortgages.spec.ts` and `e2e/navigation.spec.ts` (ENG-001)
- [X] T058 Add saved setting, details, entry-error and delete dialog states to `e2e/style-guide.spec.ts`, both themes (WEB-001)
- [X] T059 Update `.specify/docs/code-index.md` for `ImportSettingService` and the removed `AccountImportSettings`
- [X] T060 Independent query review of list, review, confirm and delete queries, incl. audit append-only (DOT-002, AUD-001, `clutch-data-access`)
- [X] T061 Migration review with rollback and no-backfill plan (OPS-001, AUD-001, `clutch-data-access`)
- [X] T062 Independent security review of the full diff (SEC-001, SEC-003, SEC-004, `clutch-security-review`)
- [X] T063 Validate every UI compliance checklist item in both themes; record each result in `specs/033-named-import-settings/validation.md` (WEB-001, `clutch-ui-style`)
- [X] T064 Run the commands in `specs/033-named-import-settings/quickstart.md`; record results in `validation.md` (ENG-001, DOT-001, ARC-001, Perf & Observability)

---

## Dependencies & Execution Order

- Foundational → US1 → US2 → US3 → US4 → Completion Gates.
- T012 needs T007, T008; T013 needs T012; T016 needs T015.
- US2 extends files US1 creates or changes (T025, T026, T027, T031); US3 needs T040 (`importMappingLabels.ts`) and T030; US4 extends T024 and T031.
- T056–T058 need every story.

## Parallel Opportunities

- Foundational: T001–T005, then T009–T011, T015
- US1: T017–T023
- US2: T032–T036
- US3: T043, T044
- US4: T047–T051

## Implementation Strategy

MVP = Foundational plus User Story 1. Each story passes its own tests before the next starts.

## Phase 8: Convergence

- [X] T065 Add an integration test in `tests/Clutch.API.Tests/Integration/Imports/ImportSettingsTests.cs` that deletes a user setting, then reviews and confirms new settings under the same name (differing only by case and surrounding spaces) and asserts they are saved and remembered per spec Edge Cases "A deleted setting's name is entered again → accepted" (partial)
