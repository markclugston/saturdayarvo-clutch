# Tasks: Account Available Balances

**Input**: `specs/033-account-available-balance/` (plan.md, spec.md, research.md, data-model.md, contracts/available-balances.md, quickstart.md)

**Tests**: REQUIRED (ENG-001). Write tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

API paths are under `src/Clutch.API/`, API test paths under `tests/Clutch.API.Tests/`, web paths under `src/clutch-web/`.

## Phase 2: Foundational (blocks all stories)

- [X] T001 [P] Validator tests for every row of the contracts/available-balances.md validation table, incl. zero, negative, JPY and UTC+14 boundary, in `Unit/Accounts/AvailableBalanceValidatorTests.cs` (FR-002, FR-008)
- [X] T002 Create entity `Domain/Accounts/AvailableBalance.cs` and pure `Domain/Accounts/AvailableBalanceValidator.cs` per data-model.md AvailableBalance (FR-001, FR-002, FR-008)
- [X] T003 Map `AvailableBalance` in `Infrastructure/Persistence/AppDbContext.cs`; add migration `<ts>_AddAccountAvailableBalances` and snapshot per data-model.md Table and Migration (FR-009, FR-011)
- [X] T004 [P] Schema tests for `AvailableBalanceItem` in `src/lib/api/schemas.test.ts` per contracts/available-balances.md
- [X] T005 Add `AvailableBalanceItemSchema` to `src/lib/api/schemas.ts` per contracts/available-balances.md

**Checkpoint**: build, unit tests, lint, typecheck and web unit tests pass.

---

## Phase 3: User Story 1 - Record An Available Balance (Priority: P1) 🎯 MVP

**Goal**: save a date and amount from the Available Balance card and see it listed | **Independent Test**: save an entry; it is listed with its date and amount and remains after reload.

- [X] T006 [P] [US1] List and create integration tests per quickstart.md (order, duplicate, foreign, audit, index) in `Integration/Accounts/AvailableBalanceTests.cs` (FR-008..FR-011, SC-002, SC-003)
- [X] T007 [P] [US1] Tests in `src/features/mortgages/FormattedNumberField.test.tsx`: `-` kept only with `allowNegative` and only first; existing callers unchanged (research.md R1)
- [X] T008 [P] [US1] Tests for `listAvailableBalances` and `createAvailableBalance` in `src/features/accounts/api.test.ts` per contracts/available-balances.md
- [X] T009 [P] [US1] Tests in new `src/features/accounts/useAvailableBalances.test.tsx`: list query and create mutation invalidating the list (FR-007)
- [X] T010 [P] [US1] Tests in new `src/features/accounts/AvailableBalanceForm.test.tsx`: US1 scenarios 1–2, field and server errors, pending, cleared inputs (FR-003, FR-007, FR-008, FR-011, SC-003)
- [X] T011 [P] [US1] Tests in new `src/features/accounts/AvailableBalancesList.test.tsx`: title, caption, headers, date and amount cells, loading, failure with Retry and empty states (FR-005, FR-009, US1 scenario 3)
- [X] T012 [P] [US1] Layout tests in `src/features/accounts/AccountDetails.test.tsx`: form card beside description, list beside transactions, reading order (FR-003..FR-006, SC-004)
- [X] T013 [US1] Create `Application/AvailableBalances/AvailableBalanceContracts.cs`, `AvailableBalanceProblems.cs` and `AvailableBalanceMetrics.cs` per contracts/available-balances.md and plan.md Perf & Observability
- [X] T014 [US1] Create `Application/AvailableBalances/AvailableBalanceService.cs` list and create per data-model.md (FR-008..FR-011, AUD-001, OPS-001)
- [X] T015 [US1] Create `Api/Endpoints/AvailableBalanceEndpoints.cs` GET and POST; map them and register service and meter in `Program.cs` per contracts/available-balances.md (FR-010)
- [X] T016 [US1] Add opt-in `allowNegative` to `src/features/mortgages/FormattedNumberField.tsx` and its `clean` per research.md R1
- [X] T017 [US1] Add `listAvailableBalances` and `createAvailableBalance` to `src/features/accounts/api.ts`
- [X] T018 [US1] Create `src/features/accounts/useAvailableBalances.ts` list query and create mutation (FR-007)
- [X] T019 [US1] Create `src/features/accounts/AvailableBalanceForm.tsx` per contracts/available-balances.md UI (FR-002, FR-003, FR-004, FR-008, FR-011)
- [X] T020 [US1] Create `src/features/accounts/AvailableBalancesList.tsx` from list standard §12 parts, without delete yet, per contracts/available-balances.md UI (FR-005, FR-006, FR-009)
- [X] T021 [US1] Lay out the two content-sized cards in `src/features/accounts/AccountDetails.tsx` per contracts/available-balances.md Layout (FR-003..FR-006, SC-004)

**Checkpoint**: US1 .NET unit and integration tests, lint, typecheck and web unit tests pass.

---

## Phase 4: User Story 2 - Delete An Available Balance (Priority: P2)

**Goal**: remove an entry through its trash can after confirmation | **Independent Test**: delete a saved entry and confirm; it is gone after reload.

- [X] T022 [P] [US2] Integration tests for DELETE in `Integration/Accounts/AvailableBalanceTests.cs`: 204 then 404, foreign entry → 404, `AvailableBalanceDelete` audit row (FR-007, FR-010)
- [X] T023 [P] [US2] Tests for `deleteAvailableBalance` in `src/features/accounts/api.test.ts` and the delete mutation in `src/features/accounts/useAvailableBalances.test.tsx` (FR-007)
- [X] T024 [P] [US2] Tests in `src/features/accounts/AvailableBalancesList.test.tsx`: delete button name, confirm, cancel, already gone with "Close", success toast (FR-005, FR-007, US2 scenarios 1–2)
- [X] T025 [US2] Add delete with audit and id-only error log to `Application/AvailableBalances/AvailableBalanceService.cs` and DELETE to `Api/Endpoints/AvailableBalanceEndpoints.cs` (FR-007, FR-010, AUD-001)
- [X] T026 [US2] Add `deleteAvailableBalance` to `src/features/accounts/api.ts` and the delete mutation to `src/features/accounts/useAvailableBalances.ts` (FR-007)
- [X] T027 [US2] Add `DeleteButton` and `DeleteDialog` to `src/features/accounts/AvailableBalancesList.tsx` per contracts/available-balances.md UI (FR-005, FR-007)

**Checkpoint**: US2 integration tests, lint, typecheck and web unit tests pass.

---

## Phase 5: Completion Gates

- [X] T028 Browser journey: record, list, reload and delete an available balance in new `e2e/accounts-available-balance.spec.ts` (`playwright.integration.config.ts`) (WEB-001, SC-001, SC-002)
- [X] T029 Add the list to `pinnedLists` and account details states (entries, empty, errors, narrow) to `e2e/style-guide.spec.ts`, both themes (WEB-001, `clutch-ui-style` §12, SC-004)
- [X] T030 Independent query review of list, create, delete and ownership queries (DOT-002, `clutch-data-access`)
- [X] T031 Migration review with drop-table rollback and no backfill; confirm audit rows are append-only (OPS-001, AUD-001, `clutch-data-access`)
- [X] T032 Independent security review of the full diff (SEC-001, SEC-003, SEC-004, `clutch-security-review`)
- [X] T033 Validate every UI compliance checklist item in both themes; record each result in `specs/033-account-available-balance/validation.md` (WEB-001, `clutch-ui-style`)
- [X] T034 Run the commands in `specs/033-account-available-balance/quickstart.md`, check pending feedback within 500 ms and metrics; record results in `validation.md` (ENG-001, DOT-001, ARC-001, Perf & Observability)

---

## Dependencies & Execution Order

- Foundational → US1 → US2 → Completion Gates.
- T014 needs T002, T003, T013. T015 needs T014. T019 needs T016, T018. T018 needs T005, T017. T021 needs T019, T020.
- US2 extends files created in US1: T025 needs T014, T015; T027 needs T020.
- T028 and T029 need every story.

## Parallel Opportunities

- Foundational: T001, T004
- US1: T006, T007, T008, T009, T010, T011, T012
- US2: T022, T023, T024

## Implementation Strategy

MVP = Foundational plus User Story 1. Each story passes its own tests before the next starts.

---

## Phase 6: Convergence

- [X] T035 Make a negative amount enterable on touch keyboards that have no minus key (iOS `inputMode="decimal"`) in `src/clutch-web/src/features/accounts/AvailableBalanceForm.tsx`, e.g. an `inputMode` that offers `-` when `allowNegative` is set, keeping restricted entry and right alignment; cover it in `AvailableBalanceForm.test.tsx` and remove the known limitation from `validation.md` per Edge Cases (negative amount accepted), research.md R1 (partial)

---

## Phase 7: Change Request — One Account Box, One-Third List

- [X] T036 [US1] Tests in new `src/features/accounts/AccountDetailsForm.test.tsx` (replacing `AvailableBalanceForm.test.tsx`): description on line 1; date, amount and "Save" on line 2; Save sends description only, balance only, or both; partial balance and blank description rejected on their fields; server field errors on each field; pending (FR-003, FR-004, FR-008, FR-011, US1 scenarios 1–5)
- [X] T037 [US1] Create `src/features/accounts/AccountDetailsForm.tsx` from `AvailableBalanceForm.tsx` and the description form in `AccountDetails.tsx`; delete `AvailableBalanceForm.tsx` per contracts/available-balances.md UI (FR-003, FR-004)
- [X] T038 [US1] Lay out `src/features/accounts/AccountDetails.tsx`: full-width form card; lists row with the Available Balances list at one third from `xl`; update `AccountDetails.test.tsx` (FR-006, SC-004)
- [X] T039 Update `e2e/accounts-available-balance.spec.ts`, `e2e/style-guide.spec.ts` (states, layout at 320, 1024 and 1280–1920 px, both themes) and `e2e/navigation.spec.ts` for the single "Save" and one-third list (WEB-001, SC-004)
- [X] T040 Run lint, typecheck, web unit tests and the affected browser specs; record results in `validation.md` (ENG-001, WEB-001)
