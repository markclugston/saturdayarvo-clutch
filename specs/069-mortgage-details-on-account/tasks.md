---

description: "Task list for 069 Mortgage Details On The Account Screen"
---

# Tasks: Mortgage Details On The Account Screen

**Input**: `specs/069-mortgage-details-on-account/` (plan.md, spec.md, data-model.md, contracts/, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.
- Paths and patterns follow the nearest existing sibling file (`.specify/docs/code-index.md`).

## Phase 2: Foundational (blocks all stories)

Schema, domain and API shape shared by every story. US3 (data move) lives in the same migration but has its own phase for its tests.

- [X] T001 [P] Update validator tests to drop name and account rules, keep every other rule (SEC-004, FR-005) in `tests/Clutch.API.Tests/Unit/Mortgages/MortgageValidatorTests.cs`
- [X] T002 [P] Replace mortgage entity tests with account mortgage tests per data-model.md Account in `tests/Clutch.API.Tests/Unit/Mortgages/MortgageTests.cs` (rename to `AccountMortgageTests.cs`)
- [X] T003 Add mortgage properties and version to Account per data-model.md Account (FR-006) in `src/Clutch.API/Domain/Accounts/Account.cs`
- [X] T004 Re-key InterestRateChange from mortgage to account per data-model.md Interest Rate Change in `src/Clutch.API/Domain/Mortgages/InterestRateChange.cs`
- [X] T005 Remove name and account rules from the validator (FR-005, SEC-004) in `src/Clutch.API/Domain/Mortgages/MortgageValidator.cs`
- [X] T006 Delete `src/Clutch.API/Domain/Mortgages/Mortgage.cs` and fix references
- [X] T007 Map account mortgage columns, check constraint, rate-change FK and unique index per data-model.md; drop Mortgage mapping in `src/Clutch.API/Infrastructure/Persistence/AppDbContext.cs`
- [X] T008 Generate migration `MortgageDetailsOnAccount` (schema steps 1 and 6 of data-model.md; data steps left for T023) in `src/Clutch.API/Infrastructure/Persistence/Migrations/`
- [X] T009 [P] Update API schemas for account mortgage and mortgage list items per contracts/mortgage-api.md in `src/clutch-web/src/lib/api/schemas.ts`
- [X] T010 [P] Update `makeMortgage` and the fake API for account routes per contracts/mortgage-api.md in `src/clutch-web/src/features/mortgages/testSupport.tsx`
- [X] T011 Drop name and account from the browser draft and its tests (FR-005, SEC-004) in `src/clutch-web/src/features/mortgages/loanDraft.ts` and `loanDraft.test.ts`

**Checkpoint**: build + fast tests pass.

---

## Phase 3: User Story 1 - Edit mortgage details on the account (Priority: P1) 🎯 MVP

**Goal**: The account screen edits and saves its mortgage details. | **Independent Test**: Open an account, enter details, save, reload, see the same values.

- [X] T012 [P] [US1] Integration tests for `GET`/`PUT /api/accounts/{accountId}/mortgage`: save, reload, validation, version 409, rate clash 409, foreign account 404 (FR-004, FR-006, FR-008) in `tests/Clutch.API.Tests/Integration/Mortgages/AccountMortgageSaveTests.cs`
- [X] T013 [P] [US1] Rewrite audit and logging tests for save (MortgageCreate/MortgageUpdate per data-model.md Audit events; no amounts logged) (FR-009, SEC-003) in `tests/Clutch.API.Tests/Integration/Mortgages/MortgageAuditTests.cs` and `MortgageLoggingTests.cs`
- [X] T014 [P] [US1] Update `LoanDetailsForm` tests: no Name or Mortgage Account, Save sends version, Cancel removed (FR-004, FR-005, SC-004) in `src/clutch-web/src/features/mortgages/LoanDetailsForm.test.tsx`
- [X] T015 [P] [US1] Component tests for the group: loading, load failure Retry, save toast, conflict Reload, session expired, unsaved-changes flag (contracts/mortgage-ui.md) in `src/clutch-web/src/features/mortgages/AccountMortgageDetails.test.tsx`
- [X] T016 [P] [US1] Test group order between description group and transactions row (FR-003, SC-002) in `src/clutch-web/src/features/accounts/AccountDetails.test.tsx`
- [X] T017 [US1] Per-account get and save with the conditional version update and rate-change replacement in one transaction; keep metrics and logs (FR-006, FR-008, FR-009, OPS-001) in `src/Clutch.API/Application/Mortgages/MortgageService.cs`
- [X] T018 [US1] Map `GET`/`PUT /api/accounts/{accountId}/mortgage` per contracts/mortgage-api.md in `src/Clutch.API/Api/Endpoints/MortgageEndpoints.cs`
- [X] T019 [US1] Add account mortgage get/save hooks invalidating the mortgage list and period balances in `src/clutch-web/src/features/mortgages/api.ts`
- [X] T020 [US1] Remove Name and Mortgage Account fields and title the card "Mortgage Details" (FR-005) in `src/clutch-web/src/features/mortgages/LoanDetailsForm.tsx`
- [X] T021 [US1] Create the group host that loads, saves and reports unsaved changes per contracts/mortgage-ui.md in `src/clutch-web/src/features/mortgages/AccountMortgageDetails.tsx`
- [X] T022 [US1] Place the group between `AccountDetailsForm` and the transactions row (FR-003) in `src/clutch-web/src/features/accounts/AccountDetails.tsx`

**Checkpoint**: US1 tests pass; phase gates per test cadence.

---

## Phase 4: User Story 3 - Existing mortgages carried over to their accounts (Priority: P1)

**Goal**: Saved mortgages move onto their linked accounts with nothing lost. | **Independent Test**: A mortgage linked before the migration shows the same values and rate changes on its account after it.

- [X] T023 [P] [US3] Migration tests on SQL Server: exact copy, earliest kept per account, unlinked and extra discarded, one MortgageDiscard audit each, empty database, Down (FR-007, SC-001, AUD-001) in `tests/Clutch.API.Tests/Integration/Persistence/MortgageDetailsOnAccountMigrationTests.cs`
- [X] T024 [US3] Add the data-move SQL (steps 2–5) and the Down data restore per data-model.md Migration in `src/Clutch.API/Infrastructure/Persistence/Migrations/<timestamp>_MortgageDetailsOnAccount.cs`
- [X] T025 [US3] Retarget older mortgage migration tests to the migration before this one in `tests/Clutch.API.Tests/Integration/Persistence/MortgagesMigrationTests.cs` and `MortgageAccountLinkMigrationTests.cs`
- [X] T026 [US3] Move mortgage rows onto account columns and account-keyed rate changes in `testdata/seed-data.sql`; confirm with `.\.specify\tools\test-seed-data.ps1`

**Checkpoint**: migration tests pass.

---

## Phase 5: User Story 2 - Mortgages dashboard shows only the schedule (Priority: P1)

**Goal**: The Mortgages tab shows one titled Amortization Schedule card per complete mortgage account. | **Independent Test**: Two complete accounts show two titled cards, no tabs, no Details group.

- [X] T027 [P] [US2] Integration tests for `GET /api/mortgages`: complete accounts only, ordered by description then id, owner only (FR-002, FR-008, SC-003) in `tests/Clutch.API.Tests/Integration/Mortgages/MortgageListTests.cs`
- [X] T028 [P] [US2] Component tests: no tabs or form, one card per item, titles, unique heading ids, empty state, one shared view (FR-001, FR-002, FR-002a, FR-002c) in `src/clutch-web/src/features/mortgages/MortgagesPage.test.tsx`
- [X] T029 [P] [US2] Tests for the title prop (FR-002a) in `src/clutch-web/src/features/mortgages/LoanPayoffTimeline.test.tsx` and `BurnDownChart.test.tsx`
- [X] T030 [US2] List complete mortgage accounts per data-model.md Account in `src/Clutch.API/Application/Mortgages/MortgageService.cs`
- [X] T031 [US2] Return the list from `GET /api/mortgages`; remove `POST /api/mortgages` and `PUT`/`DELETE /api/mortgages/{id}` per contracts/mortgage-api.md Removed in `src/Clutch.API/Api/Endpoints/MortgageEndpoints.cs`
- [X] T032 [US2] Delete obsolete create tests in `tests/Clutch.API.Tests/Integration/Mortgages/MortgageCreateTests.cs`, `MortgageCreateConcurrencyTests.cs`, `MortgageUpdateTests.cs`; move kept cases into T012's file; update `MortgageWrongTypeTests.cs` and `MortgageTestSupport.cs`
- [X] T033 [US2] Accept a title (FR-002a) in `src/clutch-web/src/features/mortgages/LoanPayoffTimeline.tsx` and `BurnDownChart.tsx`
- [X] T034 [US2] Render one card per mortgage account with the empty state per contracts/mortgage-ui.md (FR-001, FR-002, FR-002b, FR-002c) in `src/clutch-web/src/features/mortgages/MortgagesPage.tsx`
- [X] T035 [US2] Delete `src/clutch-web/src/features/mortgages/MortgageTabs.tsx` and `MortgageTabs.test.tsx`; drop old create/update hooks from `api.ts`

**Checkpoint**: US2 tests pass; phase gates per test cadence.

---

## Phase 6: User Story 4 - Remove mortgage details from an account (Priority: P2)

**Goal**: Clear an account's mortgage details after confirming. | **Independent Test**: Remove details of an account with a card and see the card leave the Mortgages tab.

- [X] T036 [P] [US4] Integration tests for `DELETE /api/accounts/{accountId}/mortgage`: clears values and rates, MortgageDelete audit, missing version 400, no details 404, version 409, foreign 404 (FR-003a, FR-008, FR-009) in `tests/Clutch.API.Tests/Integration/Mortgages/MortgageDeleteTests.cs` — withdrawn 2026-12-11 (Remove button and DELETE route removed at the user's request)
- [X] T037 [P] [US4] Account delete test: details and rate changes removed, audit text per data-model.md Audit events in `tests/Clutch.API.Tests/Integration/Accounts/DeleteAccountTests.cs`
- [X] T038 [P] [US4] Component tests: button only with saved details, dialog title, confirm clears the group, toast (FR-003a) in `src/clutch-web/src/features/mortgages/RemoveMortgageDetailsControl.test.tsx` — withdrawn 2026-12-11 (Remove button and DELETE route removed at the user's request)
- [X] T039 [US4] Remove with the conditional version update and audit (FR-003a, FR-009) in `src/Clutch.API/Application/Mortgages/MortgageService.cs` — withdrawn 2026-12-11 (Remove button and DELETE route removed at the user's request)
- [X] T040 [US4] Map `DELETE /api/accounts/{accountId}/mortgage` in `src/Clutch.API/Api/Endpoints/MortgageEndpoints.cs` — withdrawn 2026-12-11 (Remove button and DELETE route removed at the user's request)
- [X] T041 [US4] Replace the unlink step with the new audit text in `src/Clutch.API/Application/Accounts/AccountService.cs` (`DeleteAsync`)
- [X] T042 [US4] Create the remove control from the shared delete dialog; delete `DeleteMortgageControl.tsx`, `DeleteMortgageDialog.tsx` and their test in `src/clutch-web/src/features/mortgages/RemoveMortgageDetailsControl.tsx` — withdrawn 2026-12-11 (Remove button and DELETE route removed at the user's request)
- [X] T043 [US4] Add the remove hook and wire the control into the group in `src/clutch-web/src/features/mortgages/api.ts` and `AccountMortgageDetails.tsx`

**Checkpoint**: US4 tests pass; phase gates per test cadence.

---

## Phase 7: Completion Gates

- [X] T044 Update mortgage pointers (NameKey row, account delete, new routes) in `.specify/docs/code-index.md`
- [X] T045 Browser tests: group on account, save and reload, remove, two titled cards, Schedule pushes cards down (SC-002, SC-004, FR-002b) in `src/clutch-web/e2e/mortgages.spec.ts` (WEB-001)
- [X] T046 Add the per-card Amortization Schedule list to `pinnedLists`, plus the group and empty state, and refresh snapshots in `src/clutch-web/e2e/style-guide.spec.ts` (WEB-001, `clutch-ui-style` §12)
- [X] T047 Independent query review of save, remove, list and the migration SQL (DOT-002, `clutch-data-access`)
- [X] T048 Migration review with rollback note per data-model.md; confirm audit rows are append-only (OPS-001, AUD-001, `clutch-data-access`)
- [X] T049 Independent security review of the full diff (SEC-001, SEC-003, SEC-004, `clutch-security-review`)
- [X] T050 Validate every UI compliance checklist item in both themes; record each result in `specs/069-mortgage-details-on-account/validation.md` (WEB-001, `clutch-ui-style`)
- [X] T051 Confirm architecture placement and 500 ms save/remove feedback; metric description test passes (ARC-001, Perf & Observability)
- [X] T052 Run the quickstart.md checks and record results in `validation.md`; rerun after any later change (ENG-001, DOT-001)

---

## Dependencies & Execution Order

- Foundational → US1 → US3 → US2 → US4 → Completion Gates.
- T024 needs T008 (same migration file). T026 needs T024.
- T017, T030, T039 edit `MortgageService.cs`; T018, T031, T040 edit `MortgageEndpoints.cs`: run in order.
- T032 needs T012 (kept cases move there). T043 needs T021 and T042.
- US2 cards need saved data: from US1 or US3.

## Parallel Opportunities

- Foundational: T001, T002, T009, T010
- US1: T012, T013, T014, T015, T016
- US3: T023 alongside US1 web work
- US2: T027, T028, T029
- US4: T036, T037, T038

## Implementation Strategy

MVP = Foundational + User Story 1 (details editable on the account). US3 must land in the same release as the schema change so no saved mortgage is lost; deliver US2 and US4 next. Each story passes its own tests before the next starts.

## Phase 8: Convergence

- [X] T053 Correct the 404 detail so it no longer says the account "has no mortgage details" (an owned account with no details returns 200 with empty details) in `src/Clutch.API/Application/Mortgages/MortgageService.cs` (`NotFound`), updating any test that asserts the text, per contracts/mortgage-api.md (contradicts)
- [X] T054 Remove references to the withdrawn remove action and Current Interest Rate display: `MortgageVersion` comment "save or remove" in `src/Clutch.API/Domain/Accounts/Account.cs`; the `onSaved` and component doc comments in `src/clutch-web/src/features/mortgages/LoanDetailsForm.tsx`; rename `CurrentInterestRate.tsx` (now only the Interest Rates button and dialog) and its uses, per FR-003a, FR-004 (unrequested)
- [X] T055 Rerun the affected quickstart.md checks on the final code and update `validation.md` per ENG-001 (partial)
