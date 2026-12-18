---

description: "Delete Account task list"
---

# Tasks: Delete Account

**Input**: `specs/044-delete-account/` (plan.md, spec.md, data-model.md, contracts/, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

Web paths below are under `src/clutch-web/`. No Setup phase: no new packages, tables or migrations (plan.md).

## Phase 1: Foundational (blocks all stories)

- [X] T001 [P] Unit tests for delete count and duration by `outcome` tag per data-model.md Metrics in `tests/Clutch.API.Tests/Unit/Accounts/AccountMetricsTests.cs` (ENG-001)
- [X] T002 Create `AccountMetrics` per data-model.md Metrics, following `AvailableBalanceMetrics`, in `src/Clutch.API/Application/Accounts/AccountMetrics.cs`
- [X] T003 Register the `AccountMetrics` meter and service in `src/Clutch.API/Program.cs` (OPS-001)

**Checkpoint**: `dotnet build` and T001 pass.

---

## Phase 2: User Story 1 - Delete an Account (Priority: P1) 🎯 MVP

**Goal**: Owner deletes an account and its data after confirmation and lands on the accounts list | **Independent Test**: spec US1 Independent Test

- [X] T004 [P] [US1] Integration tests: 204 removes the account and its children; one audit row per data-model.md, in `tests/Clutch.API.Tests/Integration/Accounts/DeleteAccountTests.cs` (FR-004, FR-011, SC-003)
- [X] T005 [P] [US1] Integration tests: foreign, unknown, deleted or malformed id → 404; signed out → 401, in `tests/Clutch.API.Tests/Integration/Accounts/DeleteAccountTests.cs` (FR-007, SEC-001, SEC-004)
- [X] T006 [P] [US1] Tests: Processing → 409; claim racing delete with snapshot reads (step 1b); rollback, in `tests/Clutch.API.Tests/Integration/Accounts/DeleteAccountTests.cs` (FR-006, FR-008, SC-004)
- [X] T007 [P] [US1] API client test for `deleteAccount` (DELETE, empty response) in `src/features/accounts/api.test.ts`
- [X] T008 [P] [US1] Component tests per contracts/delete-account-ui.md: button, dialog, cancel refocus, busy, errors, in `src/features/accounts/DeleteAccountControl.test.tsx` (FR-002, FR-003, FR-010, SC-002)
- [X] T009 [P] [US1] Tests: control is last item, `ml-auto`, in the Save line, enabled with unsaved or saving form, in `src/features/accounts/AccountDetailsForm.test.tsx` (FR-001)
- [X] T010 [P] [US1] Tests: `onDeleted` clears the selected account and shows the accounts list in `src/App.test.tsx` (FR-009, SC-001)
- [X] T011 [US1] Implement `DeleteAsync` per data-model.md steps 1, 1b, 2–6, 8–9, Audit entry and Metrics in `src/Clutch.API/Application/Accounts/AccountService.cs` (FR-004, FR-006, FR-007, FR-008, FR-011)
- [X] T012 [US1] Add `MapDelete` per contracts/delete-account-api.md in the authorised group in `src/Clutch.API/Api/Endpoints/AccountEndpoints.cs` (FR-007, SEC-001)
- [X] T013 [P] [US1] Add `deleteAccount(accountId)` per contracts/delete-account-ui.md On success, following `deleteAvailableBalance`, in `src/features/accounts/api.ts`
- [X] T014 [US1] Build `DeleteAccountControl` per contracts/delete-account-ui.md, following `DeleteMortgageControl.tsx`, in `src/features/accounts/DeleteAccountControl.tsx` (FR-002, FR-003, FR-009, FR-010)
- [X] T015 [US1] Place `DeleteAccountControl` last in the Save line per contracts/delete-account-ui.md Placement in `src/features/accounts/AccountDetailsForm.tsx` (FR-001)
- [X] T016 [US1] Pass `onDeleted` through `src/features/accounts/AccountDetails.tsx` and clear the selected account in `src/App.tsx` (FR-009)

**Checkpoint**: T001, T004–T010 pass.

---

## Phase 3: User Story 2 - Unlink Mortgages (Priority: P2)

**Goal**: Mortgages linked to the deleted account survive with the link cleared | **Independent Test**: spec US2 Independent Test

- [X] T017 [P] [US2] Integration tests: one and several mortgages unlinked per data-model.md step 7, in `tests/Clutch.API.Tests/Integration/Accounts/DeleteAccountTests.cs` (FR-005, FR-006, SC-003, SC-004)
- [X] T018 [US2] Add data-model.md Delete operation step 7 and the mortgage ids in the audit text to `DeleteAsync` in `src/Clutch.API/Application/Accounts/AccountService.cs` (FR-005)
- [X] T019 [US2] Test that the mortgages queries are invalidated on success in `src/features/accounts/DeleteAccountControl.test.tsx` (FR-009)

**Checkpoint**: T017, T019 and all Phase 2 tests pass.

---

## Phase 4: Completion Gates

- [X] T020 Browser test: delete an account linked to a mortgage, cancel then confirm, account gone, mortgage unlinked, in `e2e/accounts-delete.spec.ts` (WEB-001, SC-001)
- [X] T021 Add Account Details with Delete Account, wrapped narrow line and open dialog states, both themes, to `e2e/style-guide.spec.ts` (WEB-001)
- [X] T022 Update the account delete pointers in `.specify/docs/code-index.md`
- [X] T023 Independent query review of `DeleteAsync` queries and lock order; record in `specs/044-delete-account/validation.md` (DOT-002, AUD-001, `clutch-data-access`)
- [X] T024 Independent security review of the full diff (OWASP, dependencies, logs); record in `specs/044-delete-account/validation.md` (SEC-001, SEC-003, SEC-004, OPS-001, `clutch-security-review`)
- [X] T025 Validate every UI compliance checklist item in both themes; record in `specs/044-delete-account/validation.md` (WEB-001, ARC-001, `clutch-ui-style`)
- [X] T026 Run `quickstart.md` commands and record results in `specs/044-delete-account/validation.md` (ENG-001, DOT-001)

---

## Dependencies & Execution Order

- Foundational → US1 → US2 → Completion Gates.
- T011 needs T002. T014 needs T013. T015 needs T014. T016 needs T015.
- T018 extends T011 (same file); T017 and T019 extend files from T004–T006 and T008.
- T020 needs T016 and T018.

## Parallel Opportunities

- Foundational: T001 alongside T002.
- US1: T004–T010 together; then T013 alongside T011–T012.
- US2: T017 alongside T019.

## Implementation Strategy

MVP = User Story 1. Deliver stories incrementally; each must pass its own tests before the next starts.
