---

description: "Close Remaining Validation Gaps task list"
---

# Tasks: Close Remaining Validation Gaps

**Input**: `specs/039-close-remaining-gaps/` (plan.md, spec.md, data-model.md, contracts/)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

## Phase 1: User Story 1 - Import File Problems Found Before Upload (Priority: P1)

**Independent Test**: spec US1 Independent Test

- [X] T001 [P] [US1] Create shared content samples (every rule, row limit, accepted files, expected failure and row) in `src/clutch-web/src/test/importContentSamples.json` (FR-006, SC-002)
- [X] T002 [P] [US1] Server test running the samples through `CsvImportParser` in `tests/Clutch.API.Tests/Unit/Imports/ImportContentParityTests.cs` (FR-003, FR-005, FR-006, FR-014)
- [X] T003 [P] [US1] Browser tests running the samples in `src/clutch-web/src/features/imports/importContentValidation.test.ts` and header tests in `readCsvHeaders.test.ts` (FR-002, FR-003, FR-004, FR-014)
- [X] T004 [P] [US1] Component tests: failure on File field with row, no upload, cleared on change, limit unavailable, accepted file sent, in `src/clutch-web/src/features/imports/ImportPage.test.tsx` (FR-002, FR-004, SC-003, SC-005)
- [X] T005 [P] [US1] Upload-limits endpoint tests in `tests/Clutch.API.Tests/Integration/Imports/ImportFileSizeLimitTests.cs`, `src/clutch-web/src/lib/api/schemas.test.ts`, `features/imports/api.test.ts` (FR-001)
- [X] T006 [US1] Add header rules to `src/Clutch.API/Infrastructure/Imports/CsvImportParser.cs` and the file key in `Application/Imports/ImportReviewService.cs` per contracts (FR-014, FR-005)
- [X] T007 [US1] Replace the file-size read with upload limits in `src/Clutch.API/Api/Endpoints/ImportEndpoints.cs` (FR-001)
- [X] T008 [US1] Update `src/clutch-web/src/lib/api/schemas.ts` and `features/imports/api.ts` for upload limits (FR-001)
- [X] T009 [US1] Create `src/clutch-web/src/features/imports/parseCsv.ts` matching the server reader and decoding (FR-003, FR-004)
- [X] T010 [US1] Create `src/clutch-web/src/features/imports/importContentValidation.ts` per plan (FR-002, FR-003, FR-013)
- [X] T011 [US1] Rewrite `src/clutch-web/src/features/imports/readCsvHeaders.ts` on `parseCsv.ts` and remove `papaparse` from `src/clutch-web/package.json` (FR-014, FR-004)
- [X] T012 [US1] Run the check before upload and show content failures on the File field in `src/clutch-web/src/features/imports/ImportPage.tsx` (FR-002, FR-003, SC-005)
- [X] T013 [US1] Differential run of generated files, server reader against browser check; fix differences and record in `specs/039-close-remaining-gaps/validation.md` (FR-003, FR-004, SC-002)

## Phase 2: User Story 2 - Sign-In Input Errors Shown On The Field (Priority: P2)

**Independent Test**: spec US2 Independent Test

- [X] T014 [P] [US2] Shared samples `src/clutch-web/src/test/signInSamples.json` with tests in `tests/Clutch.API.Tests/Unit/Security/SignInValidatorTests.cs` and `src/clutch-web/src/features/auth/signInValidation.test.ts` (FR-007, FR-008, SC-001)
- [X] T015 [P] [US2] Integration tests: field errors, wrong types, malformed body, unchanged 401, in `tests/Clutch.API.Tests/Integration/Security/` (FR-008, FR-009)
- [X] T016 [P] [US2] Component tests for sign-in field errors and server errors in `src/clutch-web/src/features/auth/AuthPage.test.tsx` (FR-007, FR-009, SC-003)
- [X] T017 [US2] Create `src/Clutch.API/Application/Security/SignInValidator.cs` and use it in `Api/Security/SecurityEndpoints.cs` per contracts (FR-008, FR-009)
- [X] T018 [US2] Create `src/clutch-web/src/features/auth/signInValidation.ts` and use it in `AuthPage.tsx` (FR-007)

## Phase 3: User Story 3 - Sibling Names Differ Unless Only Letter Case Differs (Priority: P3)

**Independent Test**: spec US3 Independent Test

- [X] T019 [P] [US3] Unit tests for `NameKey` against ordinal ignore-case over every character, in `tests/Clutch.API.Tests/Unit/Categories/CategoryNodeTests.cs`; add samples to `src/clutch-web/src/test/categoryNameSamples.json` (FR-010)
- [X] T020 [P] [US3] SQL Server tests: allowed and refused pairs, migration backfill, rollback, in `tests/Clutch.API.Tests/Integration/Categories/CategoryNameKeyTests.cs` (FR-010, SC-001)
- [X] T021 [US3] Add `NameKey` to `src/Clutch.API/Domain/Categories/CategoryNode.cs` and configure it in `Infrastructure/Persistence/AppDbContext.cs` per data-model.md (FR-010)
- [X] T022 [US3] Add migration `CategoryNameKey` under `src/Clutch.API/Infrastructure/Persistence/Migrations/` per data-model.md (FR-010)
- [X] T023 [US3] Align `src/clutch-web/src/features/categories/categoryNameValidation.ts` with any character where it differs from the server rule (FR-010)

## Phase 4: User Story 4 - Remaining Wrong-Typed Values Name Their Field (Priority: P3)

**Independent Test**: spec US4 Independent Test

- [X] T024 [P] [US4] Integration tests for the confirm body and three query values in `tests/Clutch.API.Tests/Integration/QueryValueTests.cs` and `Integration/Imports/ConfirmWrongTypeTests.cs` (FR-011, FR-012, SC-004)
- [X] T025 [US4] Create `src/Clutch.API/Api/Endpoints/QueryValue.cs`; use it in `MortgageEndpoints.cs`, `TransactionEndpoints.cs`, `ImportEndpoints.cs` (FR-012)
- [X] T026 [US4] Read the confirm body with `JsonBody` in `src/Clutch.API/Api/Endpoints/ImportEndpoints.cs` (FR-011)

## Phase 5: Completion Gates

- [X] T027 Update affected browser specs and add sign-in and import content error states in `src/clutch-web/e2e/` (WEB-001, SC-003)
- [X] T028 Independent query and migration review, incl. audit append-only; record in `validation.md` (DOT-002, AUD-001, OPS-001, `clutch-data-access`)
- [X] T029 Independent security and dependency review of the full diff; record in `validation.md` (SEC-001, SEC-003, SEC-004, FR-013, `clutch-security-review`)
- [X] T030 Validate every UI compliance checklist item and 500 ms feedback; record in `validation.md` (WEB-001, Performance & Observability)
- [X] T031 Run the commands in `quickstart.md` and record results in `validation.md` (ENG-001, DOT-001)
- [X] T032 Tick or narrow the `specs/vulnerability-roadmap.md` items this feature fixed (SEC-004)

## Dependencies

- Stories are independent; run in priority order, then Completion Gates.
- T006, T007, T025, T026 edit shared import files: in task order.
