---

description: "Task list for Single Currency"
---

# Tasks: Single Currency

**Input**: `specs/072-single-currency/` (plan.md, spec.md, data-model.md, contracts/api.md, contracts/ui.md, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.
- Paths and patterns follow the nearest existing sibling file (`.specify/docs/code-index.md`); plan.md
  Source Code lists every file this feature touches.
- Order: the stored `CurrencyCode` columns stay until Phase 6, so each story ships on its own.
  Until then `Account` and `Asset` set the column to `AUD` internally and never expose it.

## Phase 2: Foundational (blocks all stories)

- [X] T001 [P] Unit tests for the two-decimal rule and its message per contracts/api.md Validation messages in `tests/Clutch.API.Tests/Unit/Shared/AmountPrecisionTests.cs` (FR-004)
- [X] T002 [P] Unit tests for `AmountFormats` (both separator formats, not keyed by currency) in `tests/Clutch.API.Tests/Unit/Shared/AmountFormatsTests.cs` (FR-008)
- [X] T003 [P] Update `AvailableBalanceValidatorTests.cs`, `AssetValidatorTests.cs`, `TransactionBalanceTests.cs` in `tests/Clutch.API.Tests/Unit/`: no currency argument, 3 decimals refused, whole numbers accepted (FR-004, FR-005)
- [X] T004 [P] Update `tests/Clutch.API.Tests/Unit/Assets/AssetAuditTextTests.cs` and audit assertions in `Integration/Accounts/DeleteAccountTests.cs`, `AvailableBalanceTests.cs`: no currency, two decimals (FR-009)
- [X] T005 [P] Update `tests/Clutch.API.Tests/Unit/Imports/CsvImportParserTests.cs`: `123.45 USD` and `$123.45` refused as `InvalidAmount` naming row and field; both separator formats accepted (FR-008)
- [X] T006 [P] Remove `currency` from every sample in `src/clutch-web/src/test/importContentSamples.json`; the five `CurrencyMismatch` samples expect `InvalidAmount` (FR-008, SEC-004)
- [X] T007 [P] Update `importNumberFormat.test.ts` and `importContentValidation.test.ts` in `src/clutch-web/src/features/imports/`: formats from the constant, no code stripping (FR-008)
- [X] T008 Implement the two-decimal rule in `src/Clutch.API/Domain/Shared/AmountPrecision.cs` so T001 passes (FR-004)
- [X] T009 Replace `CurrencyAmountFormatRegistry.cs` with `src/Clutch.API/Domain/Shared/AmountFormats.cs` so T002 passes (FR-008)
- [X] T010 Use `AmountPrecision` with no currency in `Domain/Accounts/AvailableBalanceValidator.cs`, `Domain/Assets/AssetValidator.cs`, `Domain/Transactions/Transaction.cs` so T003 passes (FR-004)
- [X] T011 Drop currency from audit text in `Domain/Assets/AssetAuditText.cs`, `Application/Accounts/AccountService.cs`, `Application/AvailableBalances/AvailableBalanceService.cs` so T004 passes (FR-009, AUD-001)
- [X] T012 Remove `RemoveCurrencyCode` and use `AmountFormats` in `Infrastructure/Imports/CsvImportParser.cs`; stop passing account currency in `ImportMapping.cs`, `ImportReviewService.cs`, `ConfirmImportService.cs` (FR-008)
- [X] T013 Replace `/api/currencies` formats with a constant and remove `withoutCurrencyCode` in `src/clutch-web/src/features/imports/importNumberFormat.ts`, `importContentValidation.ts`, `ImportPage.tsx` (FR-008)

**Checkpoint**: build + fast tests pass; `ImportContentParityTests` passes.

---

## Phase 3: User Story 1 - Create And Edit Without A Currency (Priority: P1) 🎯 MVP

**Goal**: No currency field when adding or editing accounts and assets | **Independent Test**: spec US1 Independent Test.

- [X] T014 [P] [US1] Integration tests: create account without `currencyCode`, a body still sending it is accepted, error key `currencyCode` never returned in `tests/Clutch.API.Tests/Integration/Accounts/AccountDescriptionValidationTests.cs` (FR-001)
- [X] T015 [P] [US1] Integration tests: asset create and update without `currencyCode` in `tests/Clutch.API.Tests/Integration/Assets/AssetCreateTests.cs` and `AssetUpdateTests.cs` (FR-001)
- [X] T016 [P] [US1] Unit tests: `Asset` create and update take no currency in `tests/Clutch.API.Tests/Unit/Assets/AssetTests.cs` (FR-001)
- [X] T017 [P] [US1] Component tests: add-account form has no Currency select and saves in `src/clutch-web/src/features/accounts/AccountDetailsForm.test.tsx` and `accountDescriptionValidation.test.ts` (FR-001)
- [X] T018 [P] [US1] Component tests: asset add and edit show no Currency select or text in `src/clutch-web/src/features/assets/AssetPage.test.tsx` and `assetDraft.test.ts` (FR-001)
- [X] T019 [P] [US1] Component test: currency entry always takes 2 decimals in `src/clutch-web/src/features/mortgages/FormattedNumberField.test.tsx` (FR-004, SEC-004)
- [X] T020 [US1] Drop the currency parameter from create and update in `src/Clutch.API/Domain/Accounts/Account.cs` and `Domain/Assets/Asset.cs` so T016 passes (FR-001)
- [X] T021 [US1] Stop reading `currencyCode` and remove `GET /api/currencies` in `src/Clutch.API/Api/Endpoints/AccountEndpoints.cs` and `Application/Accounts/AccountService.cs` so T014 passes (FR-001)
- [X] T022 [US1] Remove `currencyCode` from asset requests in `Application/Assets/AssetContracts.cs`, `AssetService.cs`, `Api/Endpoints/AssetEndpoints.cs` so T015 passes (FR-001)
- [X] T023 [US1] Remove the Currency select and currencies fetch per contracts/ui.md in `features/accounts/AccountDetailsForm.tsx`, `accountDescriptionValidation.ts`, `api.ts` (FR-001)
- [X] T024 [US1] Remove the Currency select and fixed `Currency:` text in `features/assets/AssetForm.tsx`, `assetDraft.ts`, `AssetPage.tsx` (FR-001)
- [X] T025 [US1] Fix `decimals` at 2 in `features/mortgages/FormattedNumberField.tsx` and drop currency from its callers (`LoanDetailsForm.tsx`, `AddValuationDialog.tsx`, `AvailableBalancesList.tsx`) (FR-004)

**Checkpoint**: US1 tests pass.

---

## Phase 4: User Story 2 - See Amounts In $ With No Currency Code (Priority: P1)

**Goal**: Every amount shows $ and no screen or response carries a currency code | **Independent Test**: spec US2 Independent Test.

- [X] T026 [P] [US2] Unit tests: `$1,234.50` from `1234.5`, `$1,500.00` from `1500`, >2 decimals throws, no code in output in `src/clutch-web/src/lib/formatCurrencyAmount.test.ts` (FR-003, FR-004)
- [X] T027 [P] [US2] Unit tests: axis ticks and signed amounts use `$` with no currency argument in `features/dashboard/chartAxis.test.ts` and `netPositionChange.test.ts` (FR-003)
- [X] T028 [P] [US2] Integration tests: no `currencyCode` in account, asset, import review and period balance responses in `Integration/Assets/AssetListTests.cs`, `Imports/ImportWorkflowTests.cs`, `Mortgages/PeriodBalancesTests.cs` (FR-002)
- [X] T029 [P] [US2] Component tests: no code, `$` amounts in `features/accounts/` `AccountsPage`, `AccountDetails`, `AvailableBalancesList`, `TransactionsTable`, `DeleteTransactionDialog` tests (FR-002, FR-003)
- [X] T030 [P] [US2] Component tests: no code, `$` amounts in `features/assets/` `AddValuationDialog`, `CashFlowRules`, `api` tests and `testSupport.tsx` (FR-002, FR-003)
- [X] T031 [P] [US2] Tests: no code, `$` amounts in `features/mortgages/` `AmortizationScheduleAccount`, `BurnDownChart`, `LoanPayoffTimeline`, `PayoffBoxes`, `MortgagesPage`, `actualBalances` tests (FR-002, FR-003)
- [X] T032 [P] [US2] Tests: no code, `$` amounts in `features/imports/ImportPage.test.tsx`, `ImportReviewTable.test.tsx`, `api.test.ts` (FR-002, FR-003)
- [X] T033 [P] [US2] Tests: `$` only in shared text and charts in `features/balance-sheet/shareText.test.ts`, `NetPositionTrendChart.test.tsx`, `AssetAllocationCard.test.tsx`, `allocationSegments.test.ts` (FR-002, FR-003)
- [X] T034 [P] [US2] Tests: `currencyCode` absent from parsed responses in `src/clutch-web/src/lib/api/schemas.test.ts` and `src/clutch-web/src/App.test.tsx` (FR-002)
- [X] T035 [US2] Drop `currencyCode` from responses in `AccountService.cs`, `AssetContracts.cs`, `AssetService.cs`, `ImportReviewService.cs`, `PeriodBalanceService.cs`, `PropertiesService.cs` so T028 passes (FR-002)
- [X] T036 [US2] Remove `currencyCode` from non-reshaped schemas per contracts/api.md Removed in `src/clutch-web/src/lib/api/schemas.ts` (FR-002)
- [X] T037 [US2] Implement `formatCurrencyAmount(amount, locale?)` per contracts/ui.md Amount display in `src/clutch-web/src/lib/formatCurrencyAmount.ts` so T026 passes (FR-003, FR-004)
- [X] T038 [US2] Drop currency from `chartAxis.ts`, `netPositionChange.ts`, `usePlotHeight.ts`, `assetCardFigures.ts` and dashboard components in `src/clutch-web/src/features/dashboard/` (FR-003)
- [X] T039 [US2] Remove code text and "own currency" wording per contracts/ui.md in `features/accounts/AccountsPage.tsx`, `AccountDetails.tsx`, `AvailableBalancesList.tsx`, `TransactionsTable.tsx` (FR-002)
- [X] T040 [US2] Drop currency from `features/assets/AddValuationDialog.tsx` and `CashFlowRules.tsx` (FR-002, FR-003)
- [X] T041 [US2] Drop currency from `features/mortgages/AmortizationSchedule.tsx`, `BurnDownChart.tsx`, `LoanPayoffTimeline.tsx`, `PayoffBoxes.tsx`, `actualBalances.ts` (FR-002, FR-003)
- [X] T042 [US2] Drop currency from `features/imports/ImportReviewTable.tsx` and `ImportPage.tsx` (FR-002)
- [X] T043 [US2] Drop currency from `features/balance-sheet/shareText.ts`, `NetPositionTrendChart.tsx`, `AssetAllocationCard.tsx`, `allocationSegments.ts` and `features/budget/format.ts` (FR-002, FR-003)

**Checkpoint**: US2 tests pass.

---

## Phase 5: User Story 3 - One Set Of Dashboard And Balance Sheet Totals (Priority: P2)

**Goal**: Per-currency figures become one set; asset net position counts every linked account | **Independent Test**: spec US3 Independent Test.

- [X] T044 [P] [US3] Unit tests: no currency grouping in `tests/Clutch.API.Tests/Unit/Dashboard/CashAtBankDeltaTests.cs`, `NetPositionTests.cs`, `BalanceSheetTests.cs` and `Unit/Assets/SavingsTests.cs` (FR-006, SC-004)
- [X] T045 [P] [US3] Unit tests: net position includes a linked account formerly in another currency in `tests/Clutch.API.Tests/Unit/Dashboard/AssetNetPositionTests.cs` (FR-006)
- [X] T046 [P] [US3] Integration tests for reshaped responses per contracts/api.md Reshaped in `Integration/Dashboard/CashAtBankDeltaEndpointTests.cs`, `BalanceSheetEndpointTests.cs`, `PropertiesEndpointTests.cs` (FR-006, SC-004)
- [X] T047 [P] [US3] Integration tests: `totalValue` and at most one Savings row in `tests/Clutch.API.Tests/Integration/Assets/AssetListTests.cs` (FR-006)
- [X] T048 [P] [US3] Component tests: one set of cards and one section in `features/dashboard/CashAtBankTab.test.tsx`, `features/balance-sheet/BalanceSheetPage.test.tsx`, `BalanceLinesCard.test.tsx`, `topLines.test.ts` (FR-006)
- [X] T049 [P] [US3] Component tests: one Total row, one Savings row, no "by currency" caption in `src/clutch-web/src/features/assets/AssetsPage.test.tsx` (FR-006, SC-004)
- [X] T050 [US3] Remove currency grouping from `Domain/Dashboard/CashAtBankDelta.cs`, `NetPosition.cs`, `BalanceSheet.cs`, `AssetNetPosition.cs` and `Domain/Assets/Savings.cs` so T044, T045 pass (FR-006)
- [X] T051 [US3] Return one set from `Application/Dashboard/CashAtBankDeltaService.cs`, `BalanceSheetService.cs`, `MonthEndData.cs`, and every linked account from `PropertiesService.cs` so T046 passes (FR-006)
- [X] T052 [US3] Return `totalValue` and one Savings row from `src/Clutch.API/Application/Assets/AssetService.cs` so T047 passes (FR-006)
- [X] T053 [US3] Reshape asset list, cash-at-bank and balance-sheet schemas per contracts/api.md Reshaped in `src/clutch-web/src/lib/api/schemas.ts` (FR-006)
- [X] T054 [US3] Render one set in `features/dashboard/CashAtBankTab.tsx` and `features/balance-sheet/BalanceSheetPage.tsx`, `BalanceLinesCard.tsx` and update `testSupport.ts` files (FR-006)
- [X] T055 [US3] Render one Total row and one Savings row in `src/clutch-web/src/features/assets/AssetsPage.tsx` (FR-006)
- [X] T056 [US3] Change §12 totals to one total row in `.claude/skills/clutch-ui-style/references/lists.md`, then run `.\.specify\tools\sync-agent-config.ps1 -From claude` (WEB-001)

**Checkpoint**: US3 tests pass.

---

## Phase 6: Remove Stored Currency

- [X] T057 [P] Migration test per data-model.md Migration Test in `tests/Clutch.API.Tests/Integration/Persistence/SingleCurrencyMigrationTests.cs` (FR-005, FR-007, FR-009, SC-003, AUD-001)
- [X] T058 Remove `CurrencyCode` from `Domain/Accounts/Account.cs` and `Domain/Assets/Asset.cs`; delete `Domain/Shared/Currency.cs`; drop the currency comment in `Domain/Budget/CategoryBudget.cs` (FR-007)
- [X] T059 Drop the `CurrencyCode` mappings and `CK_*_SupportedCurrency` checks in `src/Clutch.API/Infrastructure/Persistence/AppDbContext.cs` (FR-007)
- [X] T060 Generate `SingleCurrency` migration in `src/Clutch.API/Infrastructure/Persistence/Migrations/`; check SQL and `Down` per data-model.md; T057 passes (FR-007, OPS-001)
- [X] T061 Remove currency from test seeding in `Integration/Assets/AssetTestSupport.cs`, `Budget/BudgetTestSupport.cs`, `Mortgages/MortgageTestSupport.cs` and every other `tests/Clutch.API.Tests` file still setting it (FR-007)
- [X] T062 Keep earlier migration tests in `tests/Clutch.API.Tests/Integration/Persistence/` passing against the historical schema they target (FR-005)
- [X] T063 Remove currency from `.specify/tools/test-seed-data.ps1` (FR-007)
- [X] T064 Update `scripts/affected-tests.json` for added `AmountFormats.cs`, `AmountPrecision.cs`, `SingleCurrencyMigrationTests.cs` and removed `Currency.cs`, if mapped areas change (ENG-001)

**Checkpoint**: build + all .NET tests pass; quickstart.md §2 and §3 pass.

---

## Phase 7: Completion Gates

- [X] T065 Update currency mocks and assertions in every `src/clutch-web/e2e/` spec found by quickstart.md §1 grep; assert quickstart.md §4 outcomes in `accounts-*`, `assets`, `dashboard`, `balance-sheet` specs (WEB-001, SC-001, SC-002, SC-004)
- [X] T066 Update Accounts and Assets list states in `src/clutch-web/e2e/style-guide.spec.ts` and regenerate baselines that showed currency text or per-currency repeats (WEB-001, `clutch-ui-style` §12)
- [X] T067 Run both quickstart.md §1 greps and confirm no matches (FR-002, SC-001, SC-002)
- [X] T068 Independent query review of dashboard, balance sheet, properties and asset list queries (DOT-002, `clutch-data-access`)
- [X] T069 Migration review with rollback plan from data-model.md; confirm `Audit` untouched (OPS-001, AUD-001, `clutch-data-access`)
- [X] T070 Independent security review of the full diff: ownership unchanged, amount validation parity, no amounts in logs (SEC-001, SEC-003, SEC-004, `clutch-security-review`)
- [X] T071 Validate every UI compliance checklist item in both themes; record each result in `specs/072-single-currency/validation.md` (WEB-001, `clutch-ui-style`)
- [X] T072 Run `node scripts/affected-tests.mjs --run` and record results (ENG-001, DOT-001, ARC-001)

---

## Dependencies & Execution Order

- Foundational → US1 → US2 → US3 → Phase 6 → Completion Gates.
- T013 must land before T021 removes `/api/currencies`.
- T036 and T053 both edit `schemas.ts`: run in order.
- T058–T061 need every story phase, since they remove the property each story stopped using.
- T065, T066 need Phase 6.

## Parallel Opportunities

- Foundational: T001–T007
- US1: T014–T019
- US2: T026–T034
- US3: T044–T049
- Phase 6: T057 alongside T063, T064

## Implementation Strategy

MVP = User Story 1. Deliver stories incrementally; each must pass its own tests before the next starts. Phase 6 drops the columns only after every story stops reading them.

---

## Phase 8: Convergence

- [X] T073 [P] Assert in the browser specs that the add-account form has no Currency select (`src/clutch-web/e2e/accounts-validation.spec.ts`) and that the Accounts and Cash at Bank pages show no currency code, with one set of Cash at Bank cards (`accounts-validation.spec.ts`, `dashboard.spec.ts`) per T065 / quickstart.md §4 (partial)
- [X] T074 [P] Add the whole-number case `1500` → `$1,500.00` to `src/clutch-web/src/lib/formatCurrencyAmount.test.ts` per T026 / spec Edge Cases (partial)
