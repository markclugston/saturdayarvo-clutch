---

description: "Tasks for Close Validation Gaps"
---

# Tasks: Close Validation Gaps

**Input**: `specs/038-close-validation-gaps/` (plan.md, spec.md, contracts/validation-errors.md, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.
- Messages, keys and status codes come from `contracts/validation-errors.md` (the contract); do not invent wording.

## Phase 1: Setup

None: no new packages, configuration or migration (plan Technical Context).

## Phase 2: Foundational (blocks all stories)

- [X] T001 [P] Unit tests for the JSON body reader per contract "Wrong-typed and malformed bodies" (each typed read, paths, `1e400`, null/missing absent, malformed) in `tests/Clutch.API.Tests/Unit/Api/JsonBodyTests.cs` (FR-012, FR-013, FR-014)
- [X] T002 Implement the shared reader per plan "Shared JSON body reader" in `src/Clutch.API/Api/Endpoints/JsonBody.cs` (FR-012, FR-013)
- [X] T003 Switch `AdminImportLimitEndpoints.cs` to `JsonBody` with behaviour unchanged; `tests/Clutch.API.Tests/Integration/Admin/ImportLimitSettingsTests.cs` stays green
- [X] T004 [P] Move `containsFinancialIdentifier` and its tests to `src/clutch-web/src/lib/financialIdentifier.ts(.test.ts)`; import it in `features/imports/csvFileConfigurationValidation.ts`
- [X] T005 [P] Parity sample set: one shared list of identifier inputs and expected results used by both `src/clutch-web/src/lib/financialIdentifier.test.ts` and `tests/Clutch.API.Tests/Unit/Accounts/AccountDescriptionValidatorTests.cs` (spec Edge Cases, SC-001)

**Checkpoint**: build + fast tests pass.

---

## Phase 3: User Story 1 - Account Description Errors Shown On The Field (Priority: P1) 🎯 MVP

**Goal**: Description and currency rules enforced on the field in both account forms and with distinct server messages | **Independent Test**: spec US1 Independent Test

- [X] T006 [P] [US1] Unit tests for `Validate(string?)` reasons (blank, 201 chars, identifier, exactly 200 accepted) in `tests/Clutch.API.Tests/Unit/Accounts/AccountDescriptionValidatorTests.cs` (FR-004)
- [X] T007 [P] [US1] Integration tests: create and update return each distinct `description` message per contract in `tests/Clutch.API.Tests/Integration/Accounts/AccountDescriptionValidationTests.cs` (FR-004, SC-003)
- [X] T008 [P] [US1] Unit tests for blank, length, identifier and currency rules in `src/clutch-web/src/features/accounts/accountDescriptionValidation.test.ts` (FR-001, FR-002)
- [X] T009 [P] [US1] Component tests: field errors, no request sent, server `description`/`currencyCode` errors on field, typed text kept in `src/clutch-web/src/features/accounts/AccountsPage.test.tsx` (FR-001..003, SC-002, SC-004)
- [X] T010 [P] [US1] Component tests: description field errors, no request, server error on field, text kept in `src/clutch-web/src/features/accounts/AccountDetailsForm.test.tsx` (FR-001, FR-003, SC-004)
- [X] T011 [US1] Add `Validate(string?)` reason result; `IsValid` delegates to it in `src/Clutch.API/Domain/Accounts/AccountDescriptionValidator.cs` (FR-004)
- [X] T012 [US1] Map each reason to its contract message keyed `description` on create and update in `src/Clutch.API/Application/Accounts/AccountService.cs` (FR-004, FR-014)
- [X] T013 [P] [US1] Create `src/clutch-web/src/features/accounts/accountDescriptionValidation.ts` using `lib/financialIdentifier.ts` (FR-001, FR-002)
- [X] T014 [US1] Use it in `src/clutch-web/src/features/accounts/AccountsPage.tsx`: Description and Currency field errors, server field errors, stop clearing input on error (FR-001..003)
- [X] T015 [US1] Use it in `src/clutch-web/src/features/accounts/AccountDetailsForm.tsx` with server `description` error on the field (FR-001, FR-003)

**Checkpoint**: story's tests pass; phase gates per test cadence.

---

## Phase 4: User Story 2 - Category Name Errors Shown On The Field (Priority: P1)

**Goal**: Category name rules checked on the field on add and rename, server name errors on the field | **Independent Test**: spec US2 Independent Test

- [X] T016 [P] [US2] Unit tests: blank, 100/101 chars after trim, sibling duplicate ignoring case, renamed item excluded in `src/clutch-web/src/features/categories/categoryNameValidation.test.ts` (FR-005)
- [X] T017 [P] [US2] Component tests for add and rename: field errors, no request, server 400/409 `name` errors on field in `src/clutch-web/src/features/categories/CategoriesPage.test.tsx` (FR-005, FR-006, SC-002)
- [X] T018 [P] [US2] Integration test confirming 400 and 409 `name` messages match the contract in `tests/Clutch.API.Tests/Integration/Categories/CategoryNodeTests.cs` (FR-006, SC-003)
- [X] T019 [US2] Create `src/clutch-web/src/features/categories/categoryNameValidation.ts` with contract messages (FR-005)
- [X] T020 [US2] Use it in `src/clutch-web/src/features/categories/AddCategoryForm.tsx` with field error and server `name` errors on the field (FR-005, FR-006)
- [X] T021 [US2] Use it in the rename editor in `src/clutch-web/src/features/categories/CategoriesPage.tsx` with server `name` errors on the field (FR-005, FR-006)

**Checkpoint**: story's tests pass; phase gates per test cadence.

---

## Phase 5: User Story 3 - Registration Rules Checked Before Sending (Priority: P2)

**Goal**: Email and password rules checked on the field and named per rule by the server, without revealing existing emails | **Independent Test**: spec US3 Independent Test

- [X] T022 [P] [US3] Unit tests for each email and password rule incl. disallowed email characters (`o'brien@example.com`), rules read from `IdentityOptions`, in `tests/Clutch.API.Tests/Unit/Security/RegistrationValidatorTests.cs` (FR-008, FR-014)
- [X] T023 [P] [US3] Integration tests: per-rule `email`/`password` errors; existing vs new email with same failure give identical bodies; sign-in unchanged, in `tests/Clutch.API.Tests/Integration/Security/RegistrationValidationTests.cs` (FR-008, FR-009, SC-005)
- [X] T024 [P] [US3] Unit tests for email and each password rule, using the same character-class and email-character samples as T022, in `src/clutch-web/src/features/auth/registrationValidation.test.ts` (FR-007, SC-001)
- [X] T025 [P] [US3] Component tests: registration field errors with every failing rule, no request, server errors on fields; sign-in message unchanged in `src/clutch-web/src/features/auth/AuthPage.test.tsx` (FR-007..009)
- [X] T026 [US3] Create `src/Clutch.API/Application/Security/RegistrationValidator.cs` per plan "Registration" (FR-008)
- [X] T027 [US3] Run the validator before `CreateAsync` and return contract 400 in `src/Clutch.API/Api/Security/SecurityEndpoints.cs` (FR-008, SC-005)
- [X] T028 [US3] Create `src/clutch-web/src/features/auth/registrationValidation.ts` with contract messages (FR-007)
- [X] T029 [US3] Use it for registration only in `src/clutch-web/src/features/auth/AuthPage.tsx`, showing server `email`/`password` errors on fields (FR-007, FR-008, FR-009)

**Checkpoint**: story's tests pass; phase gates per test cadence.

---

## Phase 6: User Story 4 - Oversized Import File Caught Before Upload (Priority: P2)

**Goal**: Signed-in users can read the maximum file size and the import page rejects larger files before upload | **Independent Test**: spec US4 Independent Test

- [X] T030 [P] [US4] Integration tests: `GET /api/import-limits/file-size` 401 signed out, returns current limit for non-admin, reflects admin change, in `tests/Clutch.API.Tests/Integration/Imports/ImportFileSizeLimitTests.cs` (FR-010)
- [X] T031 [P] [US4] Schema and api tests for `ImportFileSizeLimitSchema` in `src/clutch-web/src/lib/api/schemas.test.ts` and `src/clutch-web/src/features/imports/api.test.ts` (FR-010)
- [X] T032 [P] [US4] Component tests: oversized file shows contract error with limit, review cannot be created, no upload; fetch failure skips check in `src/clutch-web/src/features/imports/ImportPage.test.tsx` (FR-011, SC-002)
- [X] T033 [US4] Add the signed-in file-size endpoint per contract in `src/Clutch.API/Api/Endpoints/ImportEndpoints.cs` (FR-010)
- [X] T034 [US4] Add `ImportFileSizeLimitSchema` to `src/clutch-web/src/lib/api/schemas.ts` and its fetch to `src/clutch-web/src/features/imports/api.ts` (FR-010)
- [X] T035 [US4] Fetch the limit on load and check the chosen file on the file field in `src/clutch-web/src/features/imports/ImportPage.tsx` (FR-011)

**Checkpoint**: story's tests pass; phase gates per test cadence.

---

## Phase 7: User Story 5 - Wrong-Typed Values Name Their Field (Priority: P3)

**Goal**: Listed endpoints name each wrong-typed field and keep malformed JSON generic | **Independent Test**: spec US5 Independent Test

- [X] T036 [P] [US5] Integration tests: wrong-typed, `1e400`, several fields, malformed on POST/PUT in `tests/Clutch.API.Tests/Integration/Mortgages/MortgageWrongTypeTests.cs` (FR-012, FR-013, SC-003)
- [X] T037 [P] [US5] Integration tests incl. `valuations[1].value` on POST/PUT, malformed in `tests/Clutch.API.Tests/Integration/Assets/AssetWrongTypeTests.cs` (FR-012, FR-013)
- [X] T038 [P] [US5] Integration tests for available balance POST and account POST/PATCH in `tests/Clutch.API.Tests/Integration/Accounts/AccountWrongTypeTests.cs` (FR-012, FR-013)
- [X] T039 [P] [US5] Integration tests for category node POST/PATCH in `tests/Clutch.API.Tests/Integration/Categories/CategoryNodeWrongTypeTests.cs` (FR-012, FR-013)
- [X] T040 [P] [US5] Integration tests: register wrong types named; login wrong types give the existing 401 in `tests/Clutch.API.Tests/Integration/Security/SecurityWrongTypeTests.cs` (FR-009, FR-012, FR-013)
- [X] T041 [P] [US5] Switch POST/PUT to `JsonBody`, replacing `ToDecimal`, keep `.Accepts<T>` in `src/Clutch.API/Api/Endpoints/MortgageEndpoints.cs` (FR-012)
- [X] T042 [P] [US5] Switch POST/PUT to `JsonBody`, replacing `ToDecimal`, keep `.Accepts<T>` in `src/Clutch.API/Api/Endpoints/AssetEndpoints.cs` (FR-012)
- [X] T043 [P] [US5] Switch POST to `JsonBody` in `src/Clutch.API/Api/Endpoints/AvailableBalanceEndpoints.cs` (FR-012)
- [X] T044 [P] [US5] Switch POST/PATCH to `JsonBody` in `src/Clutch.API/Api/Endpoints/AccountEndpoints.cs` (FR-012)
- [X] T045 [P] [US5] Switch POST/PATCH to `JsonBody` in `src/Clutch.API/Api/Endpoints/CategoryNodeEndpoints.cs` (FR-012)
- [X] T046 [US5] Switch register and login to `JsonBody`; login maps wrong types to its 401 in `src/Clutch.API/Api/Security/SecurityEndpoints.cs` (FR-009, FR-012)

**Checkpoint**: story's tests pass; phase gates per test cadence.

---

## Phase 8: Completion Gates

- [X] T047 Browser test for account description and registration field errors in `src/clutch-web/e2e/accounts-validation.spec.ts` (WEB-001, SC-001)
- [X] T048 Independent security review of the full diff, incl. no implementation details in messages and no existing-email disclosure (SEC-001, SEC-003, SEC-004, FR-014, `clutch-security-review`)
- [X] T049 Validate every UI compliance checklist item in both themes; record each result in `specs/038-close-validation-gaps/validation.md` (WEB-001, `clutch-ui-style`)
- [X] T050 Confirm browser field feedback is immediate (synchronous checks, ≤500 ms) and record in `validation.md` (Performance & Observability)
- [X] T051 Run completion quality gates from `quickstart.md` and record results in `validation.md` (ENG-001, DOT-001, test cadence in `clutch-dotnet-service` / `clutch-frontend`)
- [X] T052 Tick the `specs/vulnerability-roadmap.md` items found by 038-close-validation-gaps that this feature fixed, per `clutch-security-review` (SEC-004)

---

## Dependencies & Execution Order

- Foundational → user stories in priority order → Completion Gates.
- T002 before T003 and all of US5 (T041–T046). T004 before T005, T013.
- T027 and T046 both edit `SecurityEndpoints.cs`: do T027 first.
- T012 and T044 touch the account create/update path: US1 before US5.

## Parallel Opportunities

- Foundational: T001, T004, T005
- US1: T006–T010; then T013 alongside T011
- US2: T016, T017, T018
- US3: T022–T025
- US4: T030, T031, T032
- US5: T036–T040; then T041–T045

## Implementation Strategy

MVP = User Story 1. Deliver stories incrementally; each must pass its own tests before the next starts.
