---

description: "Task list for 057-expense-descriptions"
---

# Tasks: Expense Descriptions

**Input**: `specs/057-expense-descriptions/` (plan.md, spec.md, data-model.md, contracts/, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.

## Phase 2: Foundational (blocks all stories)

Schema, domain shape and API shape for expense descriptions; rules and UI come in the stories.

- [X] T001 [P] Migration test: Up creates the empty table beside existing expense entries, Down drops it, Up again, in `tests/Clutch.API.Tests/Integration/Persistence/AssetExpenseAccountDescriptionsMigrationTests.cs`
- [X] T002 Move description limits to `Asset.MaximumAccountDescriptions` / `MaximumAccountDescriptionLength` per data-model.md "Domain"; update their users in `src/Clutch.API/Domain/Assets/`
- [X] T003 Create `AssetExpenseAccountDescription.cs` and add `Descriptions` / `OrderedDescriptions()` to `AssetExpenseAccount.cs` per data-model.md "Domain", in `src/Clutch.API/Domain/Assets/` (FR-001, FR-003)
- [X] T004 `SetCashFlowRules` replaces expense rows when any entry's descriptions differ per data-model.md "Domain" in `src/Clutch.API/Domain/Assets/Asset.cs` (FR-003)
- [X] T005 Change `ExpenseAccountCandidate` / `ValidExpenseAccount` to carry descriptions per data-model.md "Domain" (rules come in US1) in `src/Clutch.API/Domain/Assets/AssetValidator.cs`
- [X] T006 Map `AssetExpenseAccountDescriptions` keys, cascade, indexes and collation per data-model.md in `src/Clutch.API/Infrastructure/Persistence/AppDbContext.cs` (FR-006)
- [X] T007 Add migration `AssetExpenseAccountDescriptions` (Up/Down per data-model.md "Migration") in `src/Clutch.API/Infrastructure/Persistence/Migrations/`
- [X] T008 [P] Wrong-type tests for the expense description keys in contracts/assets-api.md "Schemas" in `tests/Clutch.API.Tests/Integration/Assets/AssetWrongTypeTests.cs` (FR-004)
- [X] T009 Read `expenseAccounts[i].descriptions` from the PUT body per contracts/assets-api.md in `src/Clutch.API/Api/Endpoints/AssetEndpoints.cs` (FR-004)
- [X] T010 [P] Add `ExpenseAccountResponse.Descriptions`, ordered by `Position`, in `src/Clutch.API/Application/Assets/AssetContracts.cs` (FR-003)
- [X] T011 [P] Add `expenseAccounts[].descriptions` in `src/clutch-web/src/lib/api/schemas.ts`; update `src/clutch-web/src/features/assets/api.test.ts` and `testSupport.tsx` fixtures
- [X] T012 One draft entry type with descriptions for both lists per contracts/cash-flow-rules-ui.md "Data flow" in `src/clutch-web/src/features/assets/assetDraft.ts` and `assetDraft.test.ts` (FR-003)
- [X] T013 Add expense description cases for data-model.md "Validation" to `src/clutch-web/src/test/assetCashFlowRuleSamples.json`; confirm `tests/Clutch.API.Tests/ParitySamples.cs` reads them (FR-004, FR-007)

**Checkpoint**: build + fast tests pass.

---

## Phase 3: User Story 1 - Expense Accounts With Their Own Descriptions (Priority: P1) 🎯 MVP

**Goal**: Edit Asset stores up to 5 descriptions per expense account. | **Independent Test**: Link two expense accounts with different descriptions, save, reopen and see each with its own.

- [X] T014 [P] [US1] Unit tests for `expenseAccounts[i].descriptions…` rules via `ParitySamples.Read` in `tests/Clutch.API.Tests/Unit/Assets/AssetValidatorTests.cs` (FR-002, FR-004, SC-004)
- [X] T015 [P] [US1] Unit tests for expense description added/removed clauses per data-model.md "Audit" in `tests/Clutch.API.Tests/Unit/Assets/AssetAuditTextTests.cs` (FR-005)
- [X] T016 [P] [US1] Unit tests: `SetCashFlowRules` replaces on expense description change, keeps rows when equal, in `tests/Clutch.API.Tests/Unit/Assets/AssetEditTests.cs` (FR-003)
- [X] T017 [P] [US1] Integration tests for quickstart.md "Server" expense cases, worst-case body and audit in `tests/Clutch.API.Tests/Integration/Assets/AssetUpdateTests.cs` (FR-001–FR-005, SC-002, SC-004)
- [X] T018 [P] [US1] Integration test: `EditLease.asset.expenseAccounts` returns descriptions in order; refused save keeps edit active, in `tests/Clutch.API.Tests/Integration/Assets/AssetEditLeaseTests.cs` (SC-002)
- [X] T019 [P] [US1] Integration tests: deleting an expense-linked account removes entry and descriptions, keeps others in order, in `tests/Clutch.API.Tests/Integration/Accounts/DeleteAccountTests.cs` (FR-006, SC-004)
- [X] T020 [P] [US1] Unit tests for expense description rules from the samples in `src/clutch-web/src/features/assets/assetCashFlowRules.test.ts` (FR-002, FR-004)
- [X] T021 [P] [US1] Component tests for US1 scenarios 1, 3, 4, 6 and account change keeping descriptions in `src/clutch-web/src/features/assets/CashFlowRules.test.tsx` (FR-001, FR-002)
- [X] T022 [P] [US1] Component tests: Cancel discards expense descriptions; server 400 `expenseAccounts…descriptions` keys map to entries, in `src/clutch-web/src/features/assets/AssetPage.test.tsx` (FR-003, FR-004)
- [X] T023 [US1] Validate expense descriptions with the shared `ValidateDescriptions` per contracts/assets-api.md "Validation" in `src/Clutch.API/Domain/Assets/AssetValidator.cs` (FR-002, FR-004)
- [X] T024 [US1] Add expense description clauses; replace `AssetAuditIncomeAccount` with `AssetAuditAccount` per data-model.md "Audit" in `src/Clutch.API/Domain/Assets/AssetAuditText.cs` (FR-005)
- [X] T025 [US1] `ThenInclude` expense descriptions, pass them to the domain and the audit snapshot in `src/Clutch.API/Application/Assets/AssetService.cs` (FR-003, FR-005)
- [X] T026 [US1] Update the cascade comment in `DeleteAsync` to name expense descriptions in `src/Clutch.API/Application/Accounts/AccountService.cs` (FR-006)
- [X] T027 [US1] Apply `descriptionErrors` to expense entries with the `expenseAccounts` key prefix in `src/clutch-web/src/features/assets/assetCashFlowRules.ts` (FR-002, FR-004)
- [X] T028 [US1] Description tag field under each expense entry per contracts/cash-flow-rules-ui.md in `src/clutch-web/src/features/assets/CashFlowRules.tsx` (FR-001, FR-008)
- [X] T029 [US1] Map and clear `expenseAccounts[i].descriptions…` error keys (only if not already list-generic) in `src/clutch-web/src/features/assets/AssetPage.tsx` (FR-004)

**Checkpoint**: story's tests pass; phase gates per test cadence.

---

## Phase 4: User Story 2 - Income And Expenses Behave The Same (Priority: P2)

**Goal**: The expense side matches the income side in every behaviour. | **Independent Test**: Run the same description actions on an income and an expense entry and compare outcomes.

- [X] T030 [P] [US2] Server parity tests: same invalid description gives same message on both sides; same text under both saves, in `tests/Clutch.API.Tests/Unit/Assets/AssetValidatorTests.cs` (FR-007, SC-003)
- [X] T031 [P] [US2] Component tests: same action on both sides gives same outcome and message; note text, in `src/clutch-web/src/features/assets/CashFlowRules.test.tsx` (FR-007, FR-009, SC-003)
- [X] T032 [US2] Extract `AccountDescriptions` for both panels per contracts/cash-flow-rules-ui.md in `src/clutch-web/src/features/assets/CashFlowRules.tsx` (FR-007, FR-008)
- [X] T033 [US2] Change `EXPENSE_NOTE` to the FR-009 text in `src/clutch-web/src/features/assets/CashFlowRules.tsx` (FR-009)
- [X] T034 [US2] Confirm both sides call one description rule path with only the key prefix differing in `AssetValidator.cs` and `assetCashFlowRules.ts` (FR-007)

**Checkpoint**: story's tests pass.

---

## Phase 5: Completion Gates

- [X] T035 Browser tests for quickstart.md "Browser" scenarios 1–7 in `src/clutch-web/e2e/assets.spec.ts` (WEB-001, FR-008, SC-001, SC-002, SC-003)
- [X] T036 Add Cash Flow Rules states with expense descriptions (both themes, focus, axe) in `src/clutch-web/e2e/style-guide.spec.ts`; `pinnedLists` unchanged (WEB-001, FR-008)
- [X] T037 Logging test: expense description saves and refusals log ids and status only, in `tests/Clutch.API.Tests/Integration/Assets/AssetLoggingTests.cs` (OPS-001, SEC-003)
- [X] T038 Confirm `AssetMetrics` records refused expense descriptions as `invalid` in `tests/Clutch.API.Tests/Unit/Assets/AssetMetricsTests.cs` (Perf & Observability)
- [X] T039 Confirm only new Audit rows are added for asset save and account delete (AUD-001, `clutch-data-access`)
- [X] T040 Independent query review of the new include, list replace and cascade (DOT-002, `clutch-data-access`)
- [X] T041 Migration review of `AssetExpenseAccountDescriptions` and its lossy Down (OPS-001, `clutch-data-access`)
- [X] T042 Independent security review of the full diff (SEC-001, SEC-003, SEC-004, `clutch-security-review`)
- [X] T043 Review the diff stays within FR-001–FR-009 with no transaction matching (ARC-001)
- [X] T044 Validate every UI compliance checklist item in both themes and narrow screens; record each in `specs/057-expense-descriptions/validation.md` (WEB-001, FR-008, `clutch-ui-style`)
- [X] T045 Run quickstart.md commands as completion quality gates; record results in `specs/057-expense-descriptions/validation.md` (ENG-001, DOT-001)

---

## Dependencies & Execution Order

- Foundational → US1 → US2 → Completion Gates.
- T003 needs T002; T004 and T005 need T003; T006 needs T003; T007 needs T006; T009 needs T005; T010 needs T003; T012 needs T011.
- T014 and T020 need T013; T023 needs T005; T025 needs T023, T024 and T007; T028 needs T027 and T012; T029 needs T028.
- US2 reshapes US1 code: T032 after T028; T033 after T032; T034 after T023 and T027.
- T028, T032 and T033 all edit `CashFlowRules.tsx`; T014 and T030 both edit `AssetValidatorTests.cs`; T021 and T031 both edit `CashFlowRules.test.tsx`: do not run together.

## Parallel Opportunities

- Foundational: T001, T008, T010, T011
- US1: T014–T022
- US2: T030, T031

## Implementation Strategy

MVP = User Story 1 (with Foundational). Then US2. Each story must pass its own tests before the next starts.

## Phase 6: Convergence

- [X] T046 Add the T016 unit tests to `tests/Clutch.API.Tests/Unit/Assets/AssetEditTests.cs` (or a sibling `AssetTests.cs` for `Asset`): `Asset.SetCashFlowRules` replaces the expense rows when any entry's descriptions differ in order or text (ordinal), and keeps the existing rows and ids when the account ids and descriptions are equal, per plan: Constitution Check ENG-001 / FR-003 (missing)
