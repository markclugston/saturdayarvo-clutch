---

description: "Task list for 055-asset-account-links"
---

# Tasks: Asset Account Links

**Input**: `specs/055-asset-account-links/` (plan.md, spec.md, research.md, data-model.md, contracts/, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.

## Phase 2: Foundational (blocks all stories)

- [X] T001 [P] Migration test: Up, Down, Up succeeds; columns, FKs, indexes and collation per data-model.md exist, in `tests/Clutch.API.Tests/Integration/Persistence/AssetCashFlowRulesMigrationTests.cs`
- [X] T002 Create `AssetIncomeDescription` in `src/Clutch.API/Domain/Assets/AssetIncomeDescription.cs`; add rule properties and `SetCashFlowRules` per data-model.md "Domain" in `src/Clutch.API/Domain/Assets/Asset.cs`
- [X] T003 Map both account FKs, the child table and indexes per data-model.md and research R1 in `src/Clutch.API/Infrastructure/Persistence/AppDbContext.cs`
- [X] T004 Add migration `AssetCashFlowRules` per data-model.md "Migration", following `20261204214410_AssetNameKeys.cs`, in `src/Clutch.API/Infrastructure/Persistence/Migrations/`
- [X] T005 Add `CashFlowRulesCandidate` to `AssetCandidate` and `ValidCashFlowRules` to `ValidAsset` per data-model.md "Domain" in `src/Clutch.API/Domain/Assets/AssetValidator.cs`
- [X] T006 [P] Wrong-type tests for the three PUT fields and `incomeDescriptions[i]` per contracts/assets-api.md in `tests/Clutch.API.Tests/Integration/Assets/AssetWrongTypeTests.cs`
- [X] T007 Read the PUT rule fields into the candidate (POST ignores them) per contracts/assets-api.md in `src/Clutch.API/Api/Endpoints/AssetEndpoints.cs`
- [X] T008 [P] Add the `AssetDetail` rule fields and map them from `Asset` (descriptions by `Position`) in `src/Clutch.API/Application/Assets/AssetContracts.cs`
- [X] T009 [P] Add the `AssetDetail` rule fields to the schema in `src/clutch-web/src/lib/api/schemas.ts`; update `src/clutch-web/src/features/assets/api.test.ts` and fixtures in `testSupport.tsx`
- [X] T010 Draft and PUT carry the rule fields per contracts/cash-flow-rules-ui.md "Data flow" in `src/clutch-web/src/features/assets/assetDraft.ts`, `api.ts`, `assetDraft.test.ts` (FR-007)

**Checkpoint**: build + fast tests pass.

---

## Phase 3: User Story 1 - Link An Income Account And Descriptions (Priority: P1) 🎯 MVP

**Goal**: Edit Asset stores an income account and income descriptions. | **Independent Test**: Choose an income account, add descriptions, save, reopen and see the same values.

- [X] T011 [P] [US1] Create parity samples for every `incomeDescriptions` rule in data-model.md in `src/clutch-web/src/test/assetIncomeDescriptionSamples.json` (FR-005)
- [X] T012 [P] [US1] Unit tests for `incomeAccountId` format and every description rule, reading the samples via `ParitySamples.Read`, in `tests/Clutch.API.Tests/Unit/Assets/AssetValidatorTests.cs` (FR-005, FR-008)
- [X] T013 [P] [US1] Unit tests for income account and description add/remove lines per data-model.md "Audit" in `tests/Clutch.API.Tests/Unit/Assets/AssetAuditTextTests.cs` (FR-009)
- [X] T014 [P] [US1] Integration tests in `tests/Clutch.API.Tests/Integration/Assets/AssetUpdateTests.cs` for quickstart.md "Server" income cases and audit (FR-002, FR-005, FR-008, FR-009, SC-002)
- [X] T015 [P] [US1] Integration tests: income account delete clears the link, keeps asset and descriptions, audits, in `tests/Clutch.API.Tests/Integration/Accounts/DeleteAccountTests.cs` (FR-010, SC-004)
- [X] T016 [P] [US1] Unit tests reading `assetIncomeDescriptionSamples.json` in `src/clutch-web/src/features/assets/assetCashFlowRules.test.ts` (FR-005)
- [X] T017 [P] [US1] Component tests for US1 scenarios and contracts/cash-flow-rules-ui.md states and accessibility in `src/clutch-web/src/features/assets/CashFlowRules.test.tsx` (FR-002–FR-006, FR-011, SC-003)
- [X] T018 [P] [US1] Component tests: card placement on Edit only, Cancel discards rules, server 400 field errors, in `src/clutch-web/src/features/assets/AssetPage.test.tsx` (FR-001, FR-007)
- [X] T019 [US1] Add `incomeAccountId` format and `incomeDescriptions` rules per contracts/assets-api.md "Validation" in `src/Clutch.API/Domain/Assets/AssetValidator.cs` (FR-005, FR-008)
- [X] T020 [US1] Add income account and description lines per data-model.md "Audit" in `src/Clutch.API/Domain/Assets/AssetAuditText.cs` (FR-009)
- [X] T021 [US1] In `src/Clutch.API/Application/Assets/AssetService.cs` PUT: income account ownership as `MortgageService`, apply rules, map FK 547 and unique index per research R2, R3 (FR-008)
- [X] T022 [US1] Clear income links with `ExecuteUpdate` before delete and append the unlinked assets to the audit text per research R1 in `src/Clutch.API/Application/Accounts/AccountService.cs` (FR-010)
- [X] T023 [US1] Create the browser rules with messages per contracts/assets-api.md in `src/clutch-web/src/features/assets/assetCashFlowRules.ts` (FR-005)
- [X] T024 [US1] Create the card with the Income panel, account select and description chips per contracts/cash-flow-rules-ui.md in `src/clutch-web/src/features/assets/CashFlowRules.tsx` (FR-001–FR-004, FR-006, FR-011)
- [X] T025 [US1] Place the card on Edit Asset, wire the draft, accounts query and server field errors in `src/clutch-web/src/features/assets/AssetPage.tsx` (FR-001, FR-007)

**Checkpoint**: story's tests pass; phase gates per test cadence.

---

## Phase 4: User Story 2 - Link An Expense Account (Priority: P2)

**Goal**: Edit Asset stores, shows and clears an expense account. | **Independent Test**: Choose an expense account, save, reopen and see it selected.

- [X] T026 [P] [US2] Unit tests for `expenseAccountId` format and expense account audit lines in `tests/Clutch.API.Tests/Unit/Assets/AssetValidatorTests.cs` and `AssetAuditTextTests.cs` (FR-008, FR-009)
- [X] T027 [P] [US2] Integration tests: expense round-trip, same as income allowed, null clears, other user's 400, in `tests/Clutch.API.Tests/Integration/Assets/AssetUpdateTests.cs` (FR-002, FR-008, SC-002)
- [X] T028 [P] [US2] Integration tests: deleting the expense account, and one account linked as both, clears the links in `tests/Clutch.API.Tests/Integration/Accounts/DeleteAccountTests.cs` (FR-010, SC-004)
- [X] T029 [P] [US2] Component tests: expense options, note when selected, "None" clears, panels stack, in `src/clutch-web/src/features/assets/CashFlowRules.test.tsx` (FR-002, FR-003, FR-006, FR-011)
- [X] T030 [US2] Add the `expenseAccountId` rule and audit line in `src/Clutch.API/Domain/Assets/AssetValidator.cs` and `AssetAuditText.cs` (FR-008, FR-009)
- [X] T031 [US2] Check expense account ownership and map its FK 547 in `src/Clutch.API/Application/Assets/AssetService.cs` (FR-008)
- [X] T032 [US2] Clear expense links in the same `ExecuteUpdate` step in `src/Clutch.API/Application/Accounts/AccountService.cs` (FR-010)
- [X] T033 [US2] Add the Expenses panel, select and info note per contracts/cash-flow-rules-ui.md in `src/clutch-web/src/features/assets/CashFlowRules.tsx` (FR-001, FR-002, FR-006, FR-011)

**Checkpoint**: story's tests pass.

---

## Phase 5: Completion Gates

- [X] T034 Browser tests for quickstart.md scenarios 1–5 in `src/clutch-web/e2e/assets.spec.ts` (WEB-001, SC-001, SC-002, SC-003)
- [X] T035 Add Cash Flow Rules card states (both themes, focus, axe) in `src/clutch-web/e2e/style-guide.spec.ts`; no list changed, so `pinnedLists` unchanged (WEB-001)
- [X] T036 Logging test: rule saves and refusals log ids and status only, never descriptions, in `tests/Clutch.API.Tests/Integration/Assets/AssetLoggingTests.cs` (OPS-001, SEC-003)
- [X] T037 Confirm `AssetMetrics` records refused rules as `invalid` in `tests/Clutch.API.Tests/Unit/Assets/AssetMetricsTests.cs` (Perf & Observability)
- [X] T038 Confirm only new Audit rows are added for asset save and account delete (AUD-001, `clutch-data-access`)
- [X] T039 Independent query review of ownership reads, description replace and the unlink `ExecuteUpdate` (DOT-002, `clutch-data-access`)
- [X] T040 Migration review of `AssetCashFlowRules` with Down per data-model.md (OPS-001, `clutch-data-access`)
- [X] T041 Independent security review of the full diff (SEC-001, SEC-003, SEC-004, `clutch-security-review`)
- [X] T042 Review the diff stays within FR-001–FR-011 with no matching or profit/loss (ARC-001)
- [X] T043 Validate every UI compliance checklist item in both themes; record each result in `specs/055-asset-account-links/validation.md` (WEB-001, `clutch-ui-style`)
- [X] T044 Run quickstart.md commands as completion quality gates and record results in `specs/055-asset-account-links/validation.md` (ENG-001, DOT-001)

---

## Dependencies & Execution Order

- Foundational → US1 → US2 → Completion Gates.
- T003 needs T002; T004 needs T003; T007 needs T005; T008 needs T002.
- T012 and T016 need T011; T019 needs T005; T021 needs T019 and T004; T024 needs T023; T025 needs T024 and T010.
- US2 server tasks extend US1 code in the same files: T030 after T019–T020, T031 after T021, T032 after T022, T033 after T024.
- T021 and T031 both edit `AssetService.cs`; T022 and T032 both edit `AccountService.cs`: do not run together.

## Parallel Opportunities

- Foundational: T001, T006, T008, T009
- US1: T011–T018
- US2: T026–T029

## Implementation Strategy

MVP = User Story 1 (with Foundational). Then US2. Each story must pass its own tests before the next starts.
