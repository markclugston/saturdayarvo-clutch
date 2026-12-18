---

description: "Tasks for 052 Import Date and Number Format Detection"
---

# Tasks: Import Date and Number Format Detection

**Input**: `specs/052-import-month-name-dates/` (plan.md, spec.md, research.md, data-model.md, contracts/, quickstart.md)

**Tests**: REQUIRED (ENG-001). Write tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

## Phase 2: Foundational (blocks all stories)

Supported date formats and the shared matcher on both sides (FR-001, FR-008, FR-009).

- [X] T001 [P] Create matcher parity samples (all 90 formats, month-name case, FR-008 years at fixed current year 2026, invalid dates, unpadded) in `src/clutch-web/src/test/importDateSamples.json` (FR-001, FR-008)
- [X] T002 [P] Unit tests for server matcher per data-model.md Date matching rules, incl. legacy `d/M/yyyy`, `M/d/yyyy` in `tests/Clutch.API.Tests/Unit/Imports/ImportDateFormatTests.cs` (FR-001, FR-008, SC-003)
- [X] T003 [P] Unit tests for browser matcher per data-model.md Date matching rules and labels in `src/clutch-web/src/features/imports/importDateFormats.test.ts` (FR-001, FR-008)
- [X] T004 Read `importDateSamples.json` and add a server parity test, following sibling sample readers, in `tests/Clutch.API.Tests/ParitySamples.cs` and `tests/Clutch.API.Tests/Unit/Imports/ImportContentParityTests.cs` (FR-008)
- [X] T005 Add the browser parity test over `importDateSamples.json` in `src/clutch-web/src/features/imports/importDateFormats.test.ts` (FR-008)
- [X] T006 Implement `ImportDateFormat` (90 formats in FR-001 order, legacy formats, matcher taking current year) per research.md R1 in `src/Clutch.API/Application/Imports/ImportDateFormat.cs` (FR-001, FR-008)
- [X] T007 Implement formats, display labels and matcher per data-model.md, current year per research.md R2, in `src/clutch-web/src/features/imports/importDateFormats.ts` (FR-001, FR-008)
- [X] T008 [P] Validator tests: every supported date format accepted, unsupported refused with existing error, in `tests/Clutch.API.Tests/Unit/Imports/ImportMappingValidatorTests.cs` and `src/clutch-web/src/features/imports/csvFileConfigurationValidation.test.ts` (FR-009)
- [X] T009 Use `ImportDateFormat`'s supported set in `src/Clutch.API/Application/Imports/ImportMappingValidator.cs` (FR-009)
- [X] T010 Use `importDateFormats.ts`'s supported set in `src/clutch-web/src/features/imports/csvFileConfigurationValidation.ts` (FR-009)

**Checkpoint**: build, lint, typecheck and unit tests pass; both parity tests pass.

---

## Phase 3: User Story 1 - The import works out the date format (Priority: P1) 🎯 MVP

**Goal**: Picking the date column determines the date format without asking. | **Independent Test**: `14-Aug-2026` file → Date Format shows `Day-Month-Year (DD-MMM-YYYY)`, transactions dated 14 Aug 2026.

- [X] T011 [P] [US1] Tests for `detectDateFormat` Determined and None results (spec US1 scenarios 1–4) in `src/clutch-web/src/features/imports/importDateFormats.test.ts` (FR-003, FR-004, SC-001)
- [X] T012 [P] [US1] Parser tests: `dd-MMM-yy`, `dd-MMMM-yyyy` rows read as 2026-08-14; mismatch refused with `InvalidDate`, in `tests/Clutch.API.Tests/Unit/Imports/CsvImportParserTests.cs` (FR-009, SC-003)
- [X] T013 [P] [US1] Integration test: review and confirm with `dd-MMM-yy` store the format in the saved configuration in `tests/Clutch.API.Tests/Integration/Imports/CsvFileConfigurationsTests.cs` (FR-009, SC-003)
- [X] T014 [P] [US1] Component tests: Determined and None Date Format states per contracts/import-mapping-ui.md in `src/clutch-web/src/features/imports/ImportMappingForm.test.tsx` (FR-004, FR-007)
- [X] T015 [P] [US1] Component tests: file rows parsed once, detection reruns on date column change in `src/clutch-web/src/features/imports/ImportPage.test.tsx` (FR-003)
- [X] T016 [US1] Implement `detectDateFormat` (steps 1–3 of data-model.md Date detection) in `src/clutch-web/src/features/imports/importDateFormats.ts` (FR-003, FR-004)
- [X] T017 [US1] Read dates through `ImportDateFormat` with the current UTC year in `src/Clutch.API/Infrastructure/Imports/CsvImportParser.cs`, passing `TimeProvider` year from `ImportReviewService.cs` / `ConfirmImportService.cs` (FR-008, FR-009)
- [X] T018 [US1] Validate dates through the browser matcher in `src/clutch-web/src/features/imports/importContentValidation.ts` (FR-008, FR-009)
- [X] T019 [US1] Replace the date format select with Determined/None states and drop the full format list in `src/clutch-web/src/features/imports/ImportMappingForm.tsx` and `importMappingLabels.ts` (FR-004, FR-007)
- [X] T020 [US1] Parse file rows once and run date detection on date column change in `src/clutch-web/src/features/imports/ImportPage.tsx` (FR-003, FR-004)

**Checkpoint**: US1 server and browser tests pass.

---

## Phase 4: User Story 2 - The import works out the number format (Priority: P1)

**Goal**: Number format is detected from mapped amount and balance values and never stored. | **Independent Test**: `1.234,56`, `-12,00` amounts → no number format shown, amounts import as 1234.56 and -12.00.

- [X] T021 [P] [US2] Unit test: every currency in `Currency.All` has ≤ 2 minor units and its registry formats read any shared value equally (research.md R3) in `tests/Clutch.API.Tests/Unit/Imports/CsvImportParserTests.cs` (FR-002)
- [X] T022 [P] [US2] Parser tests for number detection across amount and balance columns per data-model.md Number format detection, no stored format, in `tests/Clutch.API.Tests/Unit/Imports/CsvImportParserTests.cs` (FR-002, FR-003, FR-004, FR-011, SC-003)
- [X] T023 [P] [US2] Update serializer and validator tests: `numberFormat` neither written nor required, incoming value ignored, in `tests/Clutch.API.Tests/Unit/Imports/ImportMappingSerializerTests.cs` and `ImportMappingValidatorTests.cs` (FR-011)
- [X] T024 [P] [US2] Tests for `detectNumberFormat` (spec US2 scenarios 1–4) in `src/clutch-web/src/features/imports/importNumberFormat.test.ts` (FR-002, FR-003, FR-004)
- [X] T025 [P] [US2] Update schema, api, validation tests and `importContentSamples.json` to drop `numberFormat` and add detection samples in `src/clutch-web/src/lib/api/schemas.test.ts`, `src/clutch-web/src/features/imports/api.test.ts`, `csvFileConfigurationValidation.test.ts`, `importContentValidation.test.ts`, `src/clutch-web/src/test/importContentSamples.json` (FR-011)
- [X] T026 [P] [US2] Component test: no Number Format field, in `src/clutch-web/src/features/imports/ImportMappingForm.test.tsx` (FR-007)
- [X] T027 [US2] Remove `NumberFormat` and the `CurrencyFormatRequired` problem from `src/Clutch.API/Application/Imports/ImportMapping.cs`, `ImportMappingSerializer.cs`, `ImportMappingValidator.cs` per contracts/import-mapping.md (FR-011)
- [X] T028 [US2] Detect the number format in one pass per research.md R3 in `src/Clutch.API/Infrastructure/Imports/CsvImportParser.cs` (FR-003, FR-004, FR-011)
- [X] T029 [US2] Update every server test fixture that builds a mapping with `numberFormat` under `tests/Clutch.API.Tests/Integration/Imports/` and `tests/Clutch.API.Tests/Integration/Admin/ImportLimitSettingsTests.cs` (FR-011)
- [X] T030 [US2] Implement `detectNumberFormat` sharing `parseAmount` rules in `src/clutch-web/src/features/imports/importNumberFormat.ts` and use it in `importContentValidation.ts` (FR-002, FR-003, FR-004)
- [X] T031 [US2] Drop `numberFormat` from `src/clutch-web/src/lib/api/schemas.ts`, `src/clutch-web/src/features/imports/api.ts`, `csvFileConfigurationValidation.ts` (FR-011)
- [X] T032 [US2] Remove the number format select from `ImportMappingForm.tsx` and run number detection on amount mapping/column/balance change in `ImportPage.tsx` under `src/clutch-web/src/features/imports/` (FR-003, FR-007, SC-001)

**Checkpoint**: US1 and US2 tests pass; no `numberFormat` left in non-migration source.

---

## Phase 5: User Story 3 - Asked only when the dates are ambiguous (Priority: P1)

**Goal**: Ambiguous dates offer exactly the fitting formats that read differently. | **Independent Test**: `03/04/2026`, `05/06/2026` → choice of Day/Month/Year and Month/Day/Year only.

- [X] T033 [P] [US3] Tests for Ambiguous results: grouping, option order, first differing value, 3+ options, `26-08-14` case (spec US3 scenarios 1–3) in `src/clutch-web/src/features/imports/importDateFormats.test.ts` (FR-005, SC-002)
- [X] T034 [P] [US3] Component tests: Ambiguous select options and labels, choice sets `dateFormat`, unchosen shows "Select a date format." in `src/clutch-web/src/features/imports/ImportMappingForm.test.tsx` (FR-005, FR-007)
- [X] T035 [US3] Implement step 4 of data-model.md Date detection in `src/clutch-web/src/features/imports/importDateFormats.ts` (FR-005)
- [X] T036 [US3] Render the Ambiguous select per contracts/import-mapping-ui.md in `src/clutch-web/src/features/imports/ImportMappingForm.tsx` (FR-005, FR-007)

**Checkpoint**: US3 tests pass.

---

## Phase 6: User Story 4 - No format fits (Priority: P2)

**Goal**: Unreadable dates or amounts name the first failing row. | **Independent Test**: description column picked as date → unreadable message naming the row.

- [X] T037 [P] [US4] Tests for Unreadable date and number results (spec US4 scenarios 1–3) in `importDateFormats.test.ts` and `importNumberFormat.test.ts` under `src/clutch-web/src/features/imports/` (FR-006)
- [X] T038 [P] [US4] Parser test: `1,23,4` refused with `InvalidAmount` naming row and field; mixed-format rows refused, in `tests/Clutch.API.Tests/Unit/Imports/CsvImportParserTests.cs` (FR-006, FR-011)
- [X] T039 [P] [US4] Component tests: unreadable date and amount field errors, review blocked, in `src/clutch-web/src/features/imports/ImportMappingForm.test.tsx` and `ImportPage.test.tsx` (FR-006)
- [X] T040 [US4] Render unreadable errors per contracts/import-mapping-ui.md in `src/clutch-web/src/features/imports/ImportMappingForm.tsx` and `ImportPage.tsx` (FR-006)

**Checkpoint**: US4 tests pass.

---

## Phase 7: User Story 5 - Saved configurations keep their date format; number formats no longer saved (Priority: P2)

**Goal**: Saved date formats are used unchanged; stored number formats are migrated away. | **Independent Test**: saved `dd/MM/yyyy` configuration with `1.234,56` amounts → no re-detection, amounts 1234.56.

- [X] T041 [P] [US5] Component tests: saved configuration shows stored date format (incl. legacy label) without detection until the date column changes, in `src/clutch-web/src/features/imports/ImportPage.test.tsx` (FR-010)
- [X] T042 [P] [US5] Parser tests: legacy `d/M/yyyy`, `M/d/yyyy` and existing `dd/MM/yyyy` read as before in `tests/Clutch.API.Tests/Unit/Imports/CsvImportParserTests.cs` (SC-004)
- [X] T043 [P] [US5] Migration integration test: Up removes only `numberFormat` (incl. Bankwest seed row), Down restores it, in `tests/Clutch.API.Tests/Integration/Persistence/RemoveImportNumberFormatMigrationTests.cs` following sibling migration tests (FR-012, SC-005)
- [X] T044 [P] [US5] Integration test: configuration that stored dot-decimal imports `1.234,56` as 1234.56 in `tests/Clutch.API.Tests/Integration/Imports/CsvFileConfigurationsTests.cs` (FR-011, SC-004)
- [X] T045 [US5] Keep the stored date format until the date column changes in `src/clutch-web/src/features/imports/ImportPage.tsx` (FR-010)
- [X] T046 [US5] Remove `numberFormat` from the Bankwest seed JSON in `src/Clutch.API/Infrastructure/Persistence/AppDbContext.cs` (FR-012)
- [X] T047 [US5] Add migration `RemoveImportNumberFormat` per data-model.md in `src/Clutch.API/Infrastructure/Persistence/Migrations/` (+ Designer, snapshot) (FR-012, SC-005)

**Checkpoint**: all server and browser tests pass.

---

## Phase N: Completion Gates

- [X] T048 Browser tests for quickstart.md e2e scenarios 1–5 in `src/clutch-web/e2e/csv-file-configurations.spec.ts`, and drop `numberFormat` from `active-import.spec.ts`, `accounts-available-balance.spec.ts` (WEB-001, SC-001, SC-002, SC-003)
- [X] T049 Update mapping panel steps in `src/clutch-web/e2e/style-guide.spec.ts` for the new Date Format and Number Format states (WEB-001, `clutch-ui-style`)
- [X] T050 Add `ImportDateFormat.cs`, `importDateFormats.ts`, `importNumberFormat.ts`, `importDateSamples.json` to `.specify/docs/code-index.md`
- [X] T051 Independent query review of the migration SQL and changed parser reads (DOT-002, `clutch-data-access`)
- [X] T052 Migration review with rollback plan (lossy Down per data-model.md) (OPS-001, `clutch-data-access`)
- [X] T053 Independent security review of the full diff (SEC-001, SEC-003, SEC-004, `clutch-security-review`)
- [X] T054 Validate every UI compliance checklist item in both themes; record each result in `specs/052-import-month-name-dates/validation.md` (WEB-001, `clutch-ui-style`)
- [X] T055 Run completion quality gates per quickstart.md, confirm detection within 500 ms, record results in `specs/052-import-month-name-dates/validation.md` (ENG-001, DOT-001, ARC-001, Perf & Observability)

---

## Dependencies & Execution Order

- Foundational → US1 → US2 → US3 → US4 → US5 → Completion Gates.
- T006/T007 before T004/T005 pass. T016 before T035. T027 before T028, T029, T046. T031 before T032.
- US2 removes `numberFormat` server and browser together (SEC-004): finish T027–T032 in one change.
- T047 needs T046 (snapshot carries the seed change).

## Parallel Opportunities

- Foundational: T001, T002, T003, T008.
- US1: T011, T012, T013, T014, T015.
- US2: T021–T026.
- US3: T033, T034. US4: T037, T038, T039. US5: T041–T044.

## Implementation Strategy

MVP = User Story 1 (date detection, with Foundational). US2 next, as it changes the shared mapping contract; US3–US5 follow. Each story must pass its own tests before the next starts.

## Phase 8: Convergence

- [X] T056 CRITICAL Repeat the query, migration and security reviews for the Macquarie Bank rename and insert and the 90 date formats, and record them in `validation.md`, per Constitution DOT-002, OPS-001, SEC-001 (partial)
- [X] T057 Make the migration safe for a user who has both "Macquarie Bank" and "Macquarie Bank (yours)", with a migration integration test, per FR-013 (partial)
- [X] T058 Rerun on the current code the frontend build and dependency audit, the affected mocked-API and real-API browser specs, the .NET package scan and the 500 ms detection timing, and record them in `validation.md`, per Constitution ENG-001 (partial)
- [X] T059 Add an axe check of the unreadable-column error in both themes to `src/clutch-web/e2e/style-guide.spec.ts` per Constitution WEB-001 (partial)

## Phase 9: Convergence

- [X] T060 When another CSV file is chosen, do not carry an unsaved configuration's date format from the earlier file into the new file's ambiguous choice (ask again), keeping other unsaved values and a saved date format whose column is unchanged; add `ImportPage.test.tsx` tests first for a determined format and for a chosen one followed by an ambiguous file, in `src/clutch-web/src/features/imports/ImportPage.tsx` per FR-005, US3/AC1 (contradicts)
