---

description: "Task list for 050-savings-asset"
---

# Tasks: Savings System Asset

**Input**: `specs/050-savings-asset/` (plan.md, spec.md, research.md, data-model.md, contracts/, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.

## Phase 2: Foundational (blocks all stories)

- [X] T001 [P] Unit tests for `AccountValue.Of` (every data-model.md row) and `Savings.Calculate`/`Total` over every spec edge case, in `tests/Clutch.API.Tests/Unit/Assets/SavingsTests.cs` (FR-002, FR-003, SC-001)
- [X] T002 Create `AccountValue`, `SavingsAccount`, `SavingsLine` and `Savings.Calculate`/`Total` per data-model.md "Savings" in `src/Clutch.API/Domain/Assets/Savings.cs` (FR-002, FR-003, FR-011)
- [X] T003 [P] Add `isSystem` and nullable `id` and valuation date to list items per contracts/assets-api.md in `src/Clutch.API/Application/Assets/AssetContracts.cs`
- [X] T004 [P] Make `AssetListItemSchema` the `isSystem` discriminated union per contracts/assets-api.md "Client schema" in `src/clutch-web/src/lib/api/schemas.ts`; update its tests in `src/clutch-web/src/features/assets/api.test.ts`

**Checkpoint**: build + fast tests pass.

---

## Phase 3: User Story 1 - See Savings On The Assets Screen (Priority: P1) 🎯 MVP

**Goal**: Assets always lists a Savings row per account currency, counted once in its total. | **Independent Test**: User Story 1 accounts show Savings $3,500.00 first, AUD total includes it once.

- [X] T005 [P] [US1] Integration tests in `tests/Clutch.API.Tests/Integration/Assets/AssetListTests.cs`: US1 accounts, no accounts (one AUD $0.00 row, null date), two currencies, other owner's accounts ignored, balance/available added and account deleted reflected, totals include Savings once (FR-001, FR-003, FR-004, FR-011, SC-002)
- [X] T006 [P] [US1] Component tests in `src/clutch-web/src/features/assets/AssetsPage.test.tsx`: Savings row first, `System` chip accessible text, description, date line only when present, no empty state, totals unchanged (FR-001, FR-004, FR-005, FR-013)
- [X] T007 [US1] In `src/Clutch.API/Application/Assets/AssetService.cs` `ListAsync`: owner-filtered no-tracking latest balance and available reads bounded per research R1, build Savings rows via `Savings.Calculate`, list them first and add to totals (FR-001, FR-004, FR-011)
- [X] T008 [US1] Render the Savings row per contracts/assets-ui.md "Assets list" (key, chip, description, empty actions cell) and remove the empty state in `src/clutch-web/src/features/assets/AssetsPage.tsx` (FR-005, FR-013)
- [X] T009 [US1] Update the Assets test fixtures for the new list shape in `src/clutch-web/src/features/assets/testSupport.tsx` and `tests/Clutch.API.Tests/Integration/Assets/AssetTestSupport.cs`

**Checkpoint**: story's tests pass; phase gates per test cadence.

---

## Phase 4: User Story 2 - Savings Cannot Be Removed Or Changed (Priority: P1)

**Goal**: No control or route can delete, edit or value Savings. | **Independent Test**: The Savings row has no Edit or Delete control; direct requests are refused with nothing changed.

- [X] T010 [P] [US2] Integration tests: PUT, DELETE, `/edits`, `/edit-status`, `/active-edit` with an id that is not a stored asset return 404 `AssetNotFound` and leave data unchanged, in `tests/Clutch.API.Tests/Integration/Assets/AssetDeleteTests.cs` and `AssetUpdateTests.cs` (FR-006, SC-003)
- [X] T011 [P] [US2] Component test: Savings row has no Edit or Delete button, in `src/clutch-web/src/features/assets/AssetsPage.test.tsx` (FR-006)
- [X] T012 [US2] Confirm no write path in `src/Clutch.API/Application/Assets/AssetService.cs` or `AssetEditService.cs` resolves a system row (research R2); fix any that does (FR-006)

**Checkpoint**: story's tests pass.

---

## Phase 5: User Story 4 - Net Position Counts Savings Once (Priority: P1)

**Goal**: Net Position Total Assets reaches accounts only through Savings, with unchanged figures. | **Independent Test**: User Story 4 data gives Total Assets $13,500.00 and Total Liabilities $460,200.00.

- [X] T013 [P] [US4] Unit tests in `tests/Clutch.API.Tests/Unit/Dashboard/NetPositionTests.cs`: User Story 4 data; existing tests and `CashAtBankDeltaTests.cs` pass unchanged (FR-009, FR-010, FR-012, SC-002, SC-005)
- [X] T014 [US4] Replace the private `AccountValue` and above-zero sum with `AccountValue.Of` and `Savings.Total` in `src/Clutch.API/Domain/Dashboard/NetPosition.cs` (FR-009, FR-012)
- [X] T015 [US4] Confirm `src/Clutch.API/Domain/Dashboard/CashAtBankDelta.cs` reads no asset or Savings total; leave unchanged (FR-010, FR-012)

**Checkpoint**: story's tests pass.

---

## Phase 6: User Story 3 - Asset Names Are Unique (Priority: P2)

**Goal**: Duplicate and reserved names are refused in the browser and on the server. | **Independent Test**: With "House", saving "house" or "Savings" is refused with the reason on Name.

- [X] T016 [P] [US3] Create parity samples (reserved, case/space variants, duplicate, own unchanged name) in `src/clutch-web/src/test/assetNameSamples.json` (FR-008, SC-004)
- [X] T017 [P] [US3] Unit tests for the reserved-name rule, reading `assetNameSamples.json` via `ParitySamples.Read`, in `tests/Clutch.API.Tests/Unit/Assets/AssetValidatorTests.cs` (FR-007, FR-008)
- [X] T018 [P] [US3] Integration tests: reserved and duplicate names on create and update give 400 on `name`, own unchanged name accepted, concurrent same-name creates give one 201 and one 400, in `tests/Clutch.API.Tests/Integration/Assets/AssetCreateTests.cs` and `AssetUpdateTests.cs` (FR-007, FR-008, SC-004)
- [X] T019 [P] [US3] Migration test: Up, Down, Up succeeds and index `IX_Assets_OwnerUserId_NameKey` exists, in `tests/Clutch.API.Tests/Integration/Persistence/AssetsMigrationTests.cs` (FR-007)
- [X] T020 [P] [US3] Unit tests reading `assetNameSamples.json` in `src/clutch-web/src/features/assets/assetDraft.test.ts`; Name field error tests in `AssetPage.test.tsx`, including a duplicate refused when opened directly with an empty cache (FR-007, FR-008, SC-004)
- [X] T021 [US3] Add `NameKey`, set whenever `Name` is set, per data-model.md "Asset (changed)" in `src/Clutch.API/Domain/Assets/Asset.cs` (FR-007)
- [X] T022 [US3] Map `NameKey` and unique index per data-model.md in `src/Clutch.API/Infrastructure/Persistence/AppDbContext.cs`
- [X] T023 [US3] Add migration `AssetNameKeys` per data-model.md "Migration", following `20261130095746_NameKeys.cs`, in `src/Clutch.API/Infrastructure/Persistence/Migrations/` (FR-007)
- [X] T024 [US3] Add the reserved-name rule per data-model.md in `src/Clutch.API/Domain/Assets/AssetValidator.cs` (FR-007, FR-008)
- [X] T025 [US3] Add the duplicate-name check and map unique-index violations to the same `name` error, as `MortgageService` does, in `src/Clutch.API/Application/Assets/AssetService.cs` (FR-007, FR-008)
- [X] T026 [US3] Add reserved and duplicate rules taking the other assets' names per contracts/assets-ui.md "Asset form" in `src/clutch-web/src/features/assets/assetDraft.ts` (FR-007, FR-008)
- [X] T027 [US3] Read user-row names per contracts/assets-ui.md "Asset form" (query, not cache only; Save disabled until loaded) in `src/clutch-web/src/features/assets/AssetPage.tsx` (FR-008)

**Checkpoint**: story's tests pass.

---

## Phase 7: Completion Gates

- [X] T028 Browser tests: Savings row on Assets, no Edit/Delete, reserved-name refusal, Dashboard Total Assets, in `src/clutch-web/e2e/assets.spec.ts` and `src/clutch-web/e2e/dashboard.spec.ts` (WEB-001, SC-002)
- [X] T029 Update the Assets list states (Savings row, no-accounts row) in `pinnedLists` and snapshots in `src/clutch-web/e2e/style-guide.spec.ts` (WEB-001, `clutch-ui-style` §12)
- [X] T030 Logging test: list and refused saves log no amounts or names, in `tests/Clutch.API.Tests/Integration/Assets/AssetLoggingTests.cs` (OPS-001, SEC-003)
- [X] T031 Confirm `AssetMetrics` records refused names as `invalid` in `tests/Clutch.API.Tests/Unit/Assets/AssetMetricsTests.cs` (Perf & Observability)
- [X] T032 Independent query review of the `ListAsync` reads and name check (DOT-002, `clutch-data-access`)
- [X] T033 Migration review of `AssetNameKeys` with Down and the quickstart duplicate pre-check (OPS-001, `clutch-data-access`)
- [X] T034 Independent security review of the full diff (SEC-001, SEC-003, SEC-004, `clutch-security-review`)
- [X] T035 Validate every UI compliance checklist item in both themes; record each result in `specs/050-savings-asset/validation.md` (WEB-001, `clutch-ui-style`)
- [X] T036 Run quickstart.md commands as completion quality gates and record results in `specs/050-savings-asset/validation.md` (ENG-001, DOT-001)

---

## Dependencies & Execution Order

- Foundational → US1 → US2 → US4 → US3 → Completion Gates.
- T002 needs T001; T007 needs T002, T003; T008 needs T004.
- T014 needs T002 (US4 depends only on Foundational, not US1).
- T025 needs T021–T023; T007 and T025 both edit `AssetService.cs`: do not run together.
- T027 needs T026; T020 needs T016; T017 needs T016.

## Parallel Opportunities

- Foundational: T001, T003, T004
- US1: T005, T006
- US2: T010, T011
- US4: T013 (can run alongside US1 after T002)
- US3: T016–T020

## Implementation Strategy

MVP = User Story 1 (with Foundational). Then US2 and US4 (both P1), then US3 (P2). Each story must pass its own tests before the next starts.
