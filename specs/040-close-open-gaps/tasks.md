---

description: "Close Open Gaps task list"
---

# Tasks: Close Open Gaps

**Input**: `specs/040-close-open-gaps/` (plan.md, spec.md, data-model.md, contracts/)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

## Phase 1: User Story 1 - Sign-Up Says When An Account Exists (Priority: P1)

**Independent Test**: spec US1 Independent Test

User Story 1 was replaced on 2026-11-30; T001-T005 are its new tasks.

- [X] T001 [P] [US1] Integration tests: duplicate in any case, with password errors, concurrent, sign-in unchanged, in `tests/Clutch.API.Tests/Integration/Security/` (FR-002, FR-003, FR-004, FR-005, SC-001)
- [X] T002 [P] [US1] Component and browser tests: the message on the Email field in `src/clutch-web/src/features/auth/AuthPage.test.tsx`, `e2e/accounts-validation.spec.ts` (FR-001, FR-003)
- [X] T003 [US1] Remove the first version's sign-up switch from `src/Clutch.API`, `src/clutch-web`, its tests and `README.md` (FR-001)
- [X] T004 [US1] Name the registered address in `src/Clutch.API/Api/Security/SecurityEndpoints.cs` per contract (FR-002, FR-003, FR-004)
- [X] T005 [US1] Confirm the registration rate limit and sign-in tests in `tests/Clutch.API.Tests/Integration/Security/` still pass (FR-005)

## Phase 2: User Stories 2 and 3 - Name Rules (Priority: P2)

**Independent Test**: spec US2 and US3 Independent Tests

- [X] T006 [P] [US2] [US3] SQL Server tests for allowed and refused names, upgrade, rollback in `tests/Clutch.API.Tests/Integration/Persistence/NameKeysMigrationTests.cs` (FR-006, FR-007, SC-002)
- [X] T007 [US2] [US3] Move the key to `src/Clutch.API/Domain/Shared/NameKey.cs`; add it to `Mortgage.cs` and `CsvFileConfiguration.cs`, with unit tests (FR-006)
- [X] T008 [US2] [US3] Configure `AppDbContext.cs`, add migration `NameKeys`, and look names up by key in `MortgageService.cs` and `CsvFileConfigurationService.cs` (FR-006, FR-007)
- [X] T009 [P] [US2] [US3] Create `src/clutch-web/src/lib/nameKey.ts` with the shared samples test, used by `categoryNameValidation.ts` (FR-006)
- [X] T010 [US2] Mortgage duplicate and trim rules with tests in `src/clutch-web/src/features/mortgages/loanDraft.ts`, `LoanDetailsForm.tsx`, `MortgagesPage.tsx` (FR-008, FR-009, SC-002)
- [X] T011 [US3] Configuration name comparison and trim with tests in `src/clutch-web/src/features/imports/csvFileConfigurationValidation.ts` (FR-006, FR-009, SC-002)

## Phase 3: User Story 4 - Missing Target Ids Are Named (Priority: P3)

**Independent Test**: spec US4 Independent Test

- [X] T012 [P] [US4] Integration tests in `tests/Clutch.API.Tests/Integration/TargetIdTests.cs` (FR-010, SC-003)
- [X] T013 [US4] Name the ids in `Api/Endpoints/ImportEndpoints.cs` and `Application/Assets/AssetProblems.cs` per contract (FR-010)

## Phase 4: Completion Gates

- [X] T014 Independent query and migration review; record in `validation.md` (DOT-002, AUD-001, OPS-001)
- [X] T015 Independent security and dependency review of the diff; record in `validation.md` (SEC-001, SEC-002, SEC-003, SEC-004, FR-011)
- [X] T016 Validate the UI compliance checklist and 500 ms feedback; record in `validation.md` (WEB-001, Performance & Observability)
- [X] T017 Run the commands in `quickstart.md` and record results in `validation.md` (ENG-001, DOT-001)
- [X] T018 Tick or narrow the `specs/vulnerability-roadmap.md` items (SEC-004)

## Dependencies

- T007 before T008; T009 before T010 and T011.
