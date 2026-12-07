---

description: "Task list for 058-asset-net-position-chart"
---

# Tasks: Asset Net Position Chart

**Input**: `specs/058-asset-net-position-chart/` (plan.md, spec.md, data-model.md, contracts/, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.

## Phase 2: Foundational (blocks all stories)

Response shape and the shared hover panel; calculation, rules and cards come in the stories.

- [X] T001 [P] Add `assetNetPositions` (empty list) and its response records per contracts/dashboard-api.md in `src/Clutch.API/Application/Dashboard/` (FR-011)
- [X] T002 [P] Add `AssetNetPositionSchema`, `type AssetNetPosition` and `assetNetPositions` per contracts/dashboard-api.md "Client schema" in `src/clutch-web/src/lib/api/schemas.ts`; update `features/dashboard/testSupport.ts` fixtures (FR-011)
- [X] T003 [P] Extract the Cash at Bank hover panel to `src/clutch-web/src/features/dashboard/ChartHoverPanel.tsx`, look and behaviour unchanged; `CashAtBankBalanceChart.test.tsx` still passes (FR-007)

**Checkpoint**: build + fast tests pass.

---

## Phase 3: User Story 1 - See An Asset's Running Net Position (Priority: P1) 🎯 MVP

**Goal**: One card per qualifying asset with its accumulated monthly net position line. | **Independent Test**: Months netting -$500 then -$500 plot -$500 and -$1,000.

- [X] T004 [P] [US1] Unit tests for quickstart.md "Server" calculation, matching, direction, month-range and currency cases in `tests/Clutch.API.Tests/Unit/Dashboard/AssetNetPositionTests.cs` (FR-001, FR-004–FR-006, FR-009, SC-001)
- [X] T005 [P] [US1] Integration tests: owner isolation, two assets ordered by name, contract fields only, other currency excluded, in `tests/Clutch.API.Tests/Integration/Dashboard/CashAtBankDeltaEndpointTests.cs` (FR-001, FR-009, FR-011, SC-001)
- [X] T006 [P] [US1] Logging test: read log adds the asset chart count only, no amounts or descriptions, in `tests/Clutch.API.Tests/Integration/Dashboard/CashAtBankDeltaLoggingTests.cs` (OPS-001, SEC-003)
- [X] T007 [P] [US1] Component tests per contracts/dashboard-ui.md "Net position card" (title, newest left, 12 in view, zero axis, one point, empty, point labels) in `src/clutch-web/src/features/dashboard/AssetNetPositionChart.test.tsx` (FR-006, FR-008, FR-010, SC-002)
- [X] T008 [P] [US1] Component tests: asset cards after existing cards in response order, none for an empty list, in `src/clutch-web/src/features/dashboard/DashboardPage.test.tsx` (FR-001, FR-002)
- [X] T009 [US1] Create the calculation per data-model.md "Calculation inputs", "Matching", "Asset Net Position Month" and currency/both-sides test in `src/Clutch.API/Domain/Dashboard/AssetNetPosition.cs` (FR-001, FR-004–FR-006, FR-009)
- [X] T010 [US1] Read owned assets' linked accounts and matching-window transactions, fill `assetNetPositions` via `AmountFormatter`, log the count, in `src/Clutch.API/Application/Dashboard/CashAtBankDeltaService.cs` (FR-004, FR-011)
- [X] T011 [US1] Net position card and line per contracts/dashboard-ui.md, reusing `chartAxis.ts` and `usePlotHeight.ts`, in `src/clutch-web/src/features/dashboard/AssetNetPositionChart.tsx` (FR-006, FR-008, FR-010)
- [X] T012 [US1] Render one asset row per `assetNetPositions` entry after the existing cards in `src/clutch-web/src/features/dashboard/DashboardPage.tsx` (FR-001, FR-002)

**Checkpoint**: story's tests pass; phase gates per test cadence.

---

## Phase 4: User Story 2 - Read A Month's Position, Income And Expense (Priority: P1)

**Goal**: Hover or focus a point to see month, position, income and expense. | **Independent Test**: Point after -$500 with income $2,000 and expense $800 shows $700, $2,000, $800.

- [X] T013 [P] [US2] Component tests per contracts/dashboard-ui.md "Hover panel": opens on hover and focus, row order, zero values, closes on leave and blur, `aria-describedby`, in `src/clutch-web/src/features/dashboard/AssetNetPositionChart.test.tsx` (FR-007, FR-010, SC-003)
- [X] T014 [US2] Use `ChartHoverPanel` with month, Position, Income, Expense rows via `signedAmount` in `src/clutch-web/src/features/dashboard/AssetNetPositionChart.tsx` (FR-007, FR-010)

**Checkpoint**: story's tests pass.

---

## Phase 5: User Story 3 - Only Fully Configured Assets Get A Chart (Priority: P1)

**Goal**: Cards only for fully configured assets; Edit Asset enforces FR-003 and FR-013. | **Independent Test**: Assets with one side or none show no card; one with both shows one.

- [X] T015 [P] [US3] Add FR-003 and FR-013 cases per contracts/assets-api.md to `src/clutch-web/src/test/assetCashFlowRuleSamples.json`; confirm `tests/Clutch.API.Tests/ParitySamples.cs` reads them (SEC-004)
- [X] T016 [P] [US3] Unit tests via `ParitySamples.Read` for both rules, and the same account on two assets passing, in `tests/Clutch.API.Tests/Unit/Assets/AssetValidatorTests.cs` (FR-003, FR-013)
- [X] T017 [P] [US3] Unit tests: no result for only income, only expense, neither, undescribed income, an account on both sides, a side left only in another currency, in `tests/Clutch.API.Tests/Unit/Dashboard/AssetNetPositionTests.cs` (FR-001, FR-002, SC-004)
- [X] T018 [P] [US3] Integration tests for quickstart.md "Server" PUT cases (keys, messages, two assets save) in `tests/Clutch.API.Tests/Integration/Assets/AssetUpdateTests.cs` (FR-003, FR-013)
- [X] T019 [P] [US3] Integration test: deleting an asset's only expense account removes its entry, in `tests/Clutch.API.Tests/Integration/Dashboard/CashAtBankDeltaEndpointTests.cs` (FR-002)
- [X] T020 [P] [US3] Unit tests for both rules from the samples in `src/clutch-web/src/features/assets/assetCashFlowRules.test.ts` (FR-003, FR-013)
- [X] T021 [P] [US3] Component tests: both messages show on their fields before save; expense without descriptions saves, in `src/clutch-web/src/features/assets/CashFlowRules.test.tsx` (FR-003, FR-013)
- [X] T022 [US3] Add both rules per contracts/assets-api.md in `src/Clutch.API/Domain/Assets/AssetValidator.cs` (FR-003, FR-013)
- [X] T023 [US3] Exclude assets with an undescribed income account or an account on both sides per data-model.md "Qualifying test" in `src/Clutch.API/Domain/Dashboard/AssetNetPosition.cs` (FR-001, FR-002)
- [X] T024 [US3] Add both rules with the same keys and messages in `src/clutch-web/src/features/assets/assetCashFlowRules.ts` (FR-003, FR-013)
- [X] T025 [US3] Confirm the existing error display shows both keys; change only if not, in `src/clutch-web/src/features/assets/CashFlowRules.tsx` (FR-003, FR-013)

**Checkpoint**: story's tests pass.

---

## Phase 6: User Story 4 - See The Asset's Latest Valuation (Priority: P2)

**Goal**: A Latest Valuation card beside each net position chart. | **Independent Test**: Valuations $400,000 on 1 Jun and $420,000 on 1 Sep show $420,000 and 1 Sep.

- [X] T026 [P] [US4] Unit tests: latest by date whatever insert order, null when none, in `tests/Clutch.API.Tests/Unit/Dashboard/AssetNetPositionTests.cs` (FR-012, SC-005)
- [X] T027 [P] [US4] Integration test: `latestValuation` value and date, null with no valuation, in `tests/Clutch.API.Tests/Integration/Dashboard/CashAtBankDeltaEndpointTests.cs` (FR-011, FR-012)
- [X] T028 [P] [US4] Component tests per contracts/dashboard-ui.md "Latest Valuation card" in `src/clutch-web/src/features/dashboard/LatestValuationCard.test.tsx` (FR-012, SC-005)
- [X] T029 [P] [US4] Component tests: each asset row holds the valuation card then the chart, in `src/clutch-web/src/features/dashboard/DashboardPage.test.tsx` (FR-012)
- [X] T030 [US4] Pick the latest valuation per data-model.md "Asset Net Position" in `src/Clutch.API/Domain/Dashboard/AssetNetPosition.cs` (FR-012)
- [X] T031 [US4] Read qualifying assets' valuations, owner-filtered, and map `latestValuation` in `src/Clutch.API/Application/Dashboard/CashAtBankDeltaService.cs` (FR-012)
- [X] T032 [US4] Create the card per contracts/dashboard-ui.md in `src/clutch-web/src/features/dashboard/LatestValuationCard.tsx` (FR-012)
- [X] T033 [US4] Side by side on wide, stacked above on narrow, per contracts/dashboard-ui.md "Placement" in `src/clutch-web/src/features/dashboard/DashboardPage.tsx` (FR-012)

**Checkpoint**: story's tests pass.

---

## Phase 7: Completion Gates

- [X] T034 Browser tests for quickstart.md "Browser" scenarios 1, 2, 5, 6 in `src/clutch-web/e2e/dashboard.spec.ts` (WEB-001, FR-006, FR-007, FR-010, FR-012, SC-002, SC-003)
- [X] T035 Browser tests for quickstart.md "Browser" scenarios 3, 4 in `src/clutch-web/e2e/assets.spec.ts` (WEB-001, FR-002, FR-003, FR-013)
- [X] T036 Add asset card and open hover panel states (both themes, focus, axe) in `src/clutch-web/e2e/style-guide.spec.ts`; `pinnedLists` unchanged (WEB-001, FR-010)
- [X] T037 Confirm the existing read metric covers the new data in `tests/Clutch.API.Tests/Unit/Dashboard/DashboardMetricsTests.cs` (Perf & Observability, OPS-001)
- [X] T038 Independent query review of the new owner-filtered reads (DOT-002, `clutch-data-access`)
- [X] T039 Independent security review of the full diff (SEC-001, SEC-003, SEC-004, `clutch-security-review`)
- [X] T040 Review the diff stays within FR-001–FR-013 and the calculation is free of HTTP and EF (ARC-001)
- [X] T041 Validate every UI compliance checklist item in both themes and narrow screens; record each in `specs/058-asset-net-position-chart/validation.md` (WEB-001, `clutch-ui-style`)
- [X] T042 Run quickstart.md commands as completion quality gates; record results in `specs/058-asset-net-position-chart/validation.md` (ENG-001, DOT-001)

---

## Dependencies & Execution Order

- Foundational → US1 → US2 → US3 → US4 → Completion Gates.
- T009 needs T001; T010 needs T009; T011 needs T002; T012 needs T011; T014 needs T003 and T011.
- T016, T020 need T015; T023 needs T009; T030 needs T009; T031 needs T030 and T010; T033 needs T032 and T012.
- Shared files across stories, never run together: `AssetNetPositionTests.cs` (T004, T017, T026), `AssetNetPosition.cs` (T009, T023, T030), `CashAtBankDeltaEndpointTests.cs` (T005, T019, T027), `AssetNetPositionChart.test.tsx` (T007, T013), `DashboardPage.test.tsx` (T008, T029), `DashboardPage.tsx` (T012, T033).

## Parallel Opportunities

- Foundational: T001, T002, T003
- US1: T004–T008
- US2: T013
- US3: T015, T017, T018, T019, T021 (T016, T020 after T015)
- US4: T026–T029

## Implementation Strategy

MVP = User Stories 1–3 (all P1) with Foundational; US4 follows. Each story must pass its own tests before the next starts.

## Phase 8: Convergence

- [X] T043 [US4] Correct the asset card tile assertions in `src/clutch-web/e2e/dashboard.spec.ts` to the current calculation: Outlay is the newest month's position (+$700.00, not -$500.00) and Net Position is valuation + outlay + debt ($1,900.00 with no debt, not $700.00); assert the `asset-debt` tile and the Net Position green tint per FR-012, FR-014, US4/AC5–AC7 (contradicts)
- [X] T044 [US4] Add quickstart.md "Browser" scenario 5's valuation update to `src/clutch-web/e2e/dashboard.spec.ts`: add a newer valuation on Edit Asset, return to Dashboard, the Valuation tile shows its value and date per US4/AC4, SC-005 (missing)
- [X] T045 Run `dashboard.spec.ts` against the real API after T043–T044 and replace the "Not run after these changes" row in `specs/058-asset-net-position-chart/validation.md` with the result per ENG-001, T034 (partial)

## Phase 9: Convergence

- [X] T046 [US4] Show the Valuation tile (`asset-valuation`, label `Valuation`, blue) with `No valuation yet.` as its content when `latestValuation` is null, instead of a bare paragraph outside any tile, in `src/clutch-web/src/features/dashboard/AssetFigures.tsx`; extend "says so when there is no valuation" in `AssetFigures.test.tsx` to assert the message sits inside the `asset-valuation` tile, per FR-012, US4/AC3, contracts/dashboard-ui.md "Figures tiles" (partial)

## Phase 10: Convergence

- [X] T047 [US3] Add an integration test that `PUT /api/assets/{id}` saves one account linked as both an income entry (with a description) and an expense entry with at least one description, and stores both entries, in `tests/Clutch.API.Tests/Integration/Assets/AssetUpdateTests.cs` per FR-013, quickstart.md "Server" PUT ("and with one it saves"), contracts/assets-api.md (partial)
- [X] T048 [US3] Add quickstart.md "Browser" scenario 3's Dashboard half to `src/clutch-web/e2e/dashboard.spec.ts`: an asset with only an income account (or only an expense account) shows no card titled with its name, and it gets one once the other side is linked, per US3/AC1, US3/AC5, FR-002, SC-004 (partial)

## Phase 11: Convergence

- [X] T049 Run `An_account_on_both_sides_saves_when_its_expense_entry_has_a_description` in `tests/Clutch.API.Tests/Integration/Assets/AssetUpdateTests.cs` (Docker SQL Server) and the real-API test "an asset gets a card only once it has both an income and an expense account" in `src/clutch-web/e2e/dashboard.spec.ts`, then record both results in a "Convergence T047–T048" section of `specs/058-asset-net-position-chart/validation.md` per ENG-001, T047, T048 (partial)
- [X] T050 [US3] Add a parity sample where one account is an income entry with a description and an expense entry with a description, expecting no errors, to `src/clutch-web/src/test/assetCashFlowRuleSamples.json`, and run `assetCashFlowRules.test.ts` and `AssetValidatorTests` on it, per FR-013, contracts/assets-api.md ("the same account with at least one expense description saves"), SEC-004 (partial)
