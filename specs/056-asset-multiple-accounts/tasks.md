---

description: "Task list for 056-asset-multiple-accounts"
---

# Tasks: Asset Multiple Accounts

**Input**: `specs/056-asset-multiple-accounts/` (plan.md, spec.md, research.md, data-model.md, contracts/, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [X] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.

## Phase 2: Foundational (blocks all stories)

The schema and API shape change for both lists at once, so both stories start from here.

- [X] T001 [P] Migration test: quickstart.md "Server" carry-over cases, Down, Up again, per research R2, in `tests/Clutch.API.Tests/Integration/Persistence/AssetMultipleAccountsMigrationTests.cs` (FR-013)
- [X] T002 Create `AssetIncomeAccount`, `AssetIncomeAccountDescription`, `AssetExpenseAccount` per data-model.md; delete `AssetIncomeDescription.cs`, in `src/Clutch.API/Domain/Assets/`
- [X] T003 Replace the rule properties with `IncomeAccounts`, `ExpenseAccounts`, ordered accessors and `SetCashFlowRules` per data-model.md "Domain" and research R3 in `src/Clutch.API/Domain/Assets/Asset.cs` (FR-007)
- [X] T004 Replace `CashFlowRulesCandidate` and `ValidCashFlowRules` per data-model.md "Domain" (rules come in US1/US2) in `src/Clutch.API/Domain/Assets/AssetValidator.cs`
- [X] T005 Map the three tables, keys, cascades, indexes and collation per data-model.md and research R1; drop the 055 mappings, in `src/Clutch.API/Infrastructure/Persistence/AppDbContext.cs`
- [X] T006 Add migration `AssetMultipleAccounts` with carry-over Up and lossy Down per research R2 in `src/Clutch.API/Infrastructure/Persistence/Migrations/` (FR-013)
- [X] T007 [P] Wrong-type tests for every key in contracts/assets-api.md "Schemas"; drop the 055 field cases, in `tests/Clutch.API.Tests/Integration/Assets/AssetWrongTypeTests.cs` (FR-009)
- [X] T008 Read `incomeAccounts` / `expenseAccounts` from the PUT body via `JsonBody.List` per contracts/assets-api.md in `src/Clutch.API/Api/Endpoints/AssetEndpoints.cs`
- [X] T009 [P] Replace the `AssetDetail` rule fields with the two lists, ordered by `Position`, in `src/Clutch.API/Application/Assets/AssetContracts.cs` (FR-007)
- [X] T010 [P] Replace the `AssetDetail` rule fields with the lists in `src/clutch-web/src/lib/api/schemas.ts`; update `src/clutch-web/src/features/assets/api.test.ts` and `testSupport.tsx` fixtures
- [X] T011 Draft holds and PUT sends both lists, with change detection, per contracts/cash-flow-rules-ui.md "Data flow" in `src/clutch-web/src/features/assets/assetDraft.ts` and `assetDraft.test.ts` (FR-007, FR-008)
- [X] T012 Replace `assetIncomeDescriptionSamples.json` with `src/clutch-web/src/test/assetCashFlowRuleSamples.json` for data-model.md "Validation"; read it in `tests/Clutch.API.Tests/ParitySamples.cs` (FR-009)

**Checkpoint**: build + fast tests pass.

---

## Phase 3: User Story 1 - Several Income Accounts, Each With Its Own Descriptions (Priority: P1) 🎯 MVP

**Goal**: Edit Asset stores up to 5 income accounts, each with its own up to 5 descriptions. | **Independent Test**: Link two income accounts with different descriptions, save, reopen and see each with its own descriptions.

- [X] T013 [P] [US1] Unit tests for `incomeAccounts` rules via `ParitySamples.Read`, replacing 055 income cases, in `tests/Clutch.API.Tests/Unit/Assets/AssetValidatorTests.cs` (FR-003, FR-004, FR-009, SC-003)
- [X] T014 [P] [US1] Unit tests for income account list and per-account description lines per data-model.md "Audit" in `tests/Clutch.API.Tests/Unit/Assets/AssetAuditTextTests.cs` (FR-010)
- [X] T015 [P] [US1] Integration tests for quickstart.md "Server" income cases and audit in `tests/Clutch.API.Tests/Integration/Assets/AssetUpdateTests.cs` (FR-002–FR-004, FR-007, FR-009, FR-010, SC-002–SC-004)
- [X] T016 [P] [US1] Integration tests: income account delete removes entry and descriptions, keeps order, audits, in `tests/Clutch.API.Tests/Integration/Accounts/DeleteAccountTests.cs` (FR-011, SC-004)
- [X] T017 [P] [US1] Unit tests reading `assetCashFlowRuleSamples.json` for the income rules in `src/clutch-web/src/features/assets/assetCashFlowRules.test.ts` (FR-003, FR-004, FR-009)
- [X] T018 [P] [US1] Component tests for US1 scenarios and the Income states, focus and ids in contracts/cash-flow-rules-ui.md in `src/clutch-web/src/features/assets/CashFlowRules.test.tsx` (FR-001–FR-006, FR-012)
- [X] T019 [P] [US1] Component tests: Cancel discards entries, server 400 keys map to entries and clear per contracts/cash-flow-rules-ui.md, in `src/clutch-web/src/features/assets/AssetPage.test.tsx` (FR-008, FR-009)
- [X] T020 [US1] Add the `incomeAccounts` rules and messages per contracts/assets-api.md "Validation" in `src/Clutch.API/Domain/Assets/AssetValidator.cs` (FR-003, FR-004, FR-009)
- [X] T021 [US1] Add the income account and per-account description lines per data-model.md "Audit" in `src/Clutch.API/Domain/Assets/AssetAuditText.cs` (FR-010)
- [X] T022 [US1] Check ownership of every income account, apply rules, map FK 547 per entry per research R3, include the new tables, in `src/Clutch.API/Application/Assets/AssetService.cs` (FR-009)
- [X] T023 [US1] Drop the unlink `ExecuteUpdate`; read linked asset ids from `AssetIncomeAccounts` for the audit text per research R1 in `src/Clutch.API/Application/Accounts/AccountService.cs` (FR-011)
- [X] T024 [US1] Replace the income rules with the list rules per contracts/assets-api.md in `src/clutch-web/src/features/assets/assetCashFlowRules.ts` (FR-003, FR-004, FR-009)
- [X] T025 [US1] Repeat the Income controls per entry with Add, Remove and limit note per contracts/cash-flow-rules-ui.md in `src/clutch-web/src/features/assets/CashFlowRules.tsx` (FR-001, FR-002, FR-005, FR-006, FR-012)
- [X] T026 [US1] Map and clear the `incomeAccounts…` error keys per contracts/cash-flow-rules-ui.md "Ids and field errors" in `src/clutch-web/src/features/assets/AssetPage.tsx` (FR-008, FR-009)

**Checkpoint**: story's tests pass; phase gates per test cadence.

---

## Phase 4: User Story 2 - Several Expense Accounts (Priority: P2)

**Goal**: Edit Asset stores up to 5 expense accounts. | **Independent Test**: Link three expense accounts, save, reopen and see all three.

- [X] T027 [P] [US2] Unit tests for every `expenseAccounts` rule and the expense audit line in `tests/Clutch.API.Tests/Unit/Assets/AssetValidatorTests.cs` and `AssetAuditTextTests.cs` (FR-004, FR-009, FR-010)
- [X] T028 [P] [US2] Integration tests for quickstart.md "Server" expense cases in `tests/Clutch.API.Tests/Integration/Assets/AssetUpdateTests.cs` (FR-001, FR-004, FR-007, FR-009, SC-002–SC-004)
- [X] T029 [P] [US2] Integration tests: deleting an account linked in both lists removes both entries, audits the asset once, in `tests/Clutch.API.Tests/Integration/Accounts/DeleteAccountTests.cs` (FR-011, SC-004)
- [X] T030 [P] [US2] Unit tests for the expense rules from the samples in `src/clutch-web/src/features/assets/assetCashFlowRules.test.ts` (FR-004, FR-009)
- [X] T031 [P] [US2] Component tests for US2 scenarios, option exclusion, info and limit notes, in `src/clutch-web/src/features/assets/CashFlowRules.test.tsx` (FR-001, FR-005, FR-006, FR-012)
- [X] T032 [US2] Add the `expenseAccounts` rules and the expense audit line in `src/Clutch.API/Domain/Assets/AssetValidator.cs` and `AssetAuditText.cs` (FR-004, FR-009, FR-010)
- [X] T033 [US2] Check ownership of every expense account and map its FK 547 per entry in `src/Clutch.API/Application/Assets/AssetService.cs` (FR-009)
- [X] T034 [US2] Include `AssetExpenseAccounts` in the linked asset ids, distinct and ordered, in `src/Clutch.API/Application/Accounts/AccountService.cs` (FR-011)
- [X] T035 [US2] Add the expense rules in `src/clutch-web/src/features/assets/assetCashFlowRules.ts` (FR-004, FR-009)
- [X] T036 [US2] Repeat Expenses controls per entry in `src/clutch-web/src/features/assets/CashFlowRules.tsx`; map `expenseAccounts…` keys in `AssetPage.tsx` (FR-001, FR-005, FR-006, FR-012)

**Checkpoint**: story's tests pass.

---

## Phase 5: Completion Gates

- [X] T037 Browser tests for quickstart.md "Browser" scenarios 1–7 in `src/clutch-web/e2e/assets.spec.ts` (WEB-001, FR-012, SC-001, SC-002, SC-003)
- [X] T038 Add Cash Flow Rules states with several entries and at limit (both themes, focus, axe) in `src/clutch-web/e2e/style-guide.spec.ts`; `pinnedLists` unchanged per the approved §12 difference (WEB-001)
- [X] T039 Logging test: list saves and refusals log ids and status only, never descriptions, in `tests/Clutch.API.Tests/Integration/Assets/AssetLoggingTests.cs` (OPS-001, SEC-003)
- [X] T040 Confirm `AssetMetrics` records refused lists as `invalid` in `tests/Clutch.API.Tests/Unit/Assets/AssetMetricsTests.cs` (Perf & Observability)
- [X] T041 Confirm only new Audit rows are added for asset save and account delete (AUD-001, `clutch-data-access`)
- [X] T042 Independent query review of includes, ownership reads, list replace and linked-asset reads (DOT-002, `clutch-data-access`)
- [X] T043 Migration review of `AssetMultipleAccounts`, its lossy carry-over and Down per research R2 (OPS-001, `clutch-data-access`)
- [X] T044 Independent security review of the full diff (SEC-001, SEC-003, SEC-004, `clutch-security-review`)
- [X] T045 Review the diff stays within FR-001–FR-013 with no transaction matching (ARC-001)
- [X] T046 Validate every UI compliance checklist item in both themes and narrow screens; record each result in `specs/056-asset-multiple-accounts/validation.md` (WEB-001, FR-012, `clutch-ui-style`)
- [X] T047 Run quickstart.md commands as completion quality gates and record results in `specs/056-asset-multiple-accounts/validation.md` (ENG-001, DOT-001)

---

## Dependencies & Execution Order

- Foundational → US1 → US2 → Completion Gates.
- T003 needs T002; T004 needs T003; T005 needs T002; T006 needs T005; T008 needs T004; T009 needs T003; T011 needs T010.
- T013 and T017 need T012; T020 needs T004; T022 needs T020 and T006; T023 needs T005; T025 needs T024 and T011; T026 needs T025.
- US2 extends US1 code in the same files: T032 after T020–T021, T033 after T022, T034 after T023, T035 after T024, T036 after T025–T026.
- T022 and T033 both edit `AssetService.cs`; T023 and T034 both edit `AccountService.cs`; T025 and T036 both edit `CashFlowRules.tsx`: do not run together.

## Parallel Opportunities

- Foundational: T001, T007, T009, T010
- US1: T013–T019
- US2: T027–T031

## Implementation Strategy

MVP = User Story 1 (with Foundational). Then US2. Each story must pass its own tests before the next starts.

---

## Phase 6: Convergence

- [X] T048 CRITICAL: Make the server refuse every cash flow account id the browser rule refuses. `Guid.TryParseExact(value, "D", …)` in `src/Clutch.API/Domain/Assets/AssetValidator.cs` still accepts surrounding white space and `+` / `0x` inside a group, which `assetCashFlowRules.ts` refuses. Add those forms to `src/clutch-web/src/test/assetCashFlowRuleSamples.json` first and see the server test fail, then fix; keep the gap and its fix recorded in `specs/vulnerability-roadmap.md`, rerun the covered gates and security review, and correct the parity result in `validation.md` per FR-009, Constitution SEC-004 (contradicts)
