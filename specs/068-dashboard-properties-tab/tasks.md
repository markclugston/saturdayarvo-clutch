---

description: "Task list for 068 Dashboard Properties Tab"
---

# Tasks: Dashboard Properties Tab

**Input**: `specs/068-dashboard-properties-tab/` (plan.md, spec.md, research.md, data-model.md, contracts/, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.

## Phase 1: Setup

None: no new package, config or project.

## Phase 2: Foundational (blocks all stories)

The Properties endpoint and client schema feed US1; the narrowed Cash at Bank response feeds US2 and US3. Backend first, so both tabs have their data.

- [X] T001 [P] Unit tests for the properties `asOf` rule in `tests/Clutch.API.Tests/Unit/Dashboard/PropertiesRequestTests.cs`, mirroring `CashAtBankDeltaRequestTests.cs` per data-model.md Request (FR-008)
- [X] T002 [P] Add properties outcome and duration metric tests to `tests/Clutch.API.Tests/Unit/Dashboard/DashboardMetricsTests.cs` and check `MetricDescriptionTests.cs` covers them, per data-model.md Metrics (FR-008)
- [X] T003 [P] Integration tests in `tests/Clutch.API.Tests/Integration/Dashboard/PropertiesEndpointTests.cs`: move asset cases from `CashAtBankDeltaEndpointTests.cs`; 200 owner-only, 400 bad `asOf`, 401 per contracts/properties-api.md (FR-008, US3-4, US3-5)
- [X] T004 [P] Logging tests in `tests/Clutch.API.Tests/Integration/Dashboard/PropertiesLoggingTests.cs` per data-model.md Logs: counts and status codes only, no amounts (FR-008)
- [X] T005 [P] In `tests/Clutch.API.Tests/Integration/Dashboard/CashAtBankDeltaEndpointTests.cs` drop net position and asset cases; assert the body has only `charts` per contracts/cash-at-bank-api.md (FR-007, FR-009, SC-005)
- [X] T006 [P] Update `tests/Clutch.API.Tests/Integration/Dashboard/CashAtBankDeltaLoggingTests.cs` to the narrowed message per data-model.md Logs (FR-007, FR-009)
- [X] T007 Add `RecordPropertiesRead` and the two instruments to `src/Clutch.API/Application/Dashboard/DashboardMetrics.cs` per data-model.md Metrics (FR-008)
- [X] T008 Create `src/Clutch.API/Application/Dashboard/PropertiesService.cs` with `PropertiesResponse`, moving the asset read and asset records from `CashAtBankDeltaService.cs` per data-model.md (FR-002, FR-008)
- [X] T009 Remove net position and asset reads, records, mapping and log counts from `src/Clutch.API/Application/Dashboard/CashAtBankDeltaService.cs` per data-model.md CashDeltaResponse (FR-007, FR-009, FR-010)
- [X] T010 Register `PropertiesService` in `src/Clutch.API/Infrastructure/DependencyInjection.cs` and map `GET /properties` in `src/Clutch.API/Api/Endpoints/DashboardEndpoints.cs` per contracts/properties-api.md (FR-008)
- [X] T011 [P] Update `src/clutch-web/src/lib/api/schemas.test.ts`: narrowed `CashAtBankDeltaSchema` rejects nothing extra and parses `charts` only; `PropertiesSchema` parses contracts/properties-api.md sample (FR-007, FR-008)
- [X] T012 Narrow `CashAtBankDeltaSchema` and add `PropertiesSchema` in `src/clutch-web/src/lib/api/schemas.ts` per contracts/cash-at-bank-api.md and contracts/properties-api.md; keep `NetPositionSchema` (FR-007, FR-008, FR-010)
- [X] T013 Add `useProperties` in `src/clutch-web/src/features/dashboard/api.ts` per contracts/properties-api.md query key; replace `netPositions`/`assetNetPositions` fixtures with a properties fixture in `src/clutch-web/src/features/dashboard/testSupport.ts` (FR-008, FR-009)
- [X] T014 Add optional `minimum` argument to `src/clutch-web/src/features/dashboard/usePlotHeight.ts` per contracts/dashboard-ui.md usePlotHeight, default `PLOT_HEIGHT` (FR-005)

**Checkpoint**: `dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~Dashboard|FullyQualifiedName~MetricDescription"` and `npx vitest run src/lib/api/schemas.test.ts` pass.

---

## Phase 3: User Story 2 - Cash at Bank Shows Only Cash at Bank (Priority: P1) 🎯 MVP

**Goal**: Cash at Bank shows only its two cards per currency, and one currency fits 1920×1080 without scroll. | **Independent Test**: Open Cash at Bank with accounts and assets; only Cash at Bank and Cash at Bank Delta cards show, with no vertical scroll.

- [X] T015 [P] [US2] Update `src/clutch-web/src/features/dashboard/CashAtBankTab.test.tsx`: only the two cards per currency, empty state without Net Position, plots shared between its own charts with `CASH_PLOT_MIN_HEIGHT` floor per contracts/dashboard-ui.md (FR-003, FR-005, SC-002)
- [X] T016 [P] [US2] Browser test in `src/clutch-web/e2e/dashboard-fit.spec.ts` per research.md R1: one-currency mock at the R1 viewport, no content panel scroll, both cards inside (FR-011, SC-007)
- [X] T017 [US2] Add `CASH_PLOT_MIN_HEIGHT` to `src/clutch-web/src/features/dashboard/chartAxis.ts` per data-model.md Frontend constants (FR-011)
- [X] T018 [US2] Remove Net Position and asset cards from `src/clutch-web/src/features/dashboard/CashAtBankTab.tsx`; size plots per contracts/dashboard-ui.md Cash at Bank tab (FR-003, FR-005, FR-011)
- [X] T019 [US2] Delete `src/clutch-web/src/features/dashboard/NetPositionCard.tsx` and `NetPositionCard.test.tsx`; keep Balance Sheet parts listed in plan.md (FR-009, FR-010, SC-005)
- [X] T020 [US2] Confirm `src/clutch-web/src/features/balance-sheet/BalanceSheetPage.test.tsx` and `tests/Clutch.API.Tests/Integration/Dashboard/BalanceSheetEndpointTests.cs` pass unchanged (FR-010, US2-5)

**Checkpoint**: `npx vitest run src/features/dashboard src/features/balance-sheet` and `npx playwright test e2e/dashboard-fit.spec.ts` pass.

---

## Phase 4: User Story 1 - View Properties On Their Own Tab (Priority: P1) 🎯 MVP

**Goal**: A Properties tab, third in the strip, shows the asset cards. | **Independent Test**: Open Dashboard, check the strip order, choose Properties and check every asset card shows as it did on Cash at Bank.

- [X] T021 [P] [US1] Component tests in `src/clutch-web/src/features/dashboard/DashboardTabs.test.tsx`: four tabs in order, Properties third with decorative icon, `aria-current`, keyboard reach per contracts/dashboard-ui.md (FR-001, FR-006, SC-001)
- [X] T022 [P] [US1] Component tests in `src/clutch-web/src/features/dashboard/PropertiesTab.test.tsx`: asset cards in response order, loading, error with Retry, empty message, plot height shared among asset charts only per contracts/dashboard-ui.md (FR-002, FR-004, FR-005, SC-002)
- [X] T023 [P] [US1] Shell tests in `src/clutch-web/src/features/dashboard/DashboardPage.test.tsx`: Properties renders `PropertiesTab`, no extra `h1`, reached in one selection from any tab (FR-001, FR-006, SC-003)
- [X] T024 [P] [US1] Test in `src/clutch-web/src/App.test.tsx`: choosing Properties runs the unsaved-changes check; Dashboard navigation still opens Cash at Bank (FR-006)
- [X] T025 [US1] Add `properties` value, label and `Gem` icon third in `src/clutch-web/src/features/dashboard/DashboardTabs.tsx` per contracts/dashboard-ui.md (FR-001, FR-006)
- [X] T026 [US1] Create `src/clutch-web/src/features/dashboard/PropertiesTab.tsx` using `useProperties` and existing `AssetCard` per contracts/dashboard-ui.md Properties tab (FR-002, FR-004, FR-005)
- [X] T027 [US1] Render `PropertiesTab` for `properties` in `src/clutch-web/src/features/dashboard/DashboardPage.tsx` inside the per-tab error boundary (FR-001, FR-006)

**Checkpoint**: `npx vitest run src/features/dashboard src/App.test.tsx` passes.

---

## Phase 5: User Story 3 - Each Tab Loads Only What It Shows (Priority: P2)

**Goal**: Each tab fetches its own figures, so one failure leaves the other tab working. | **Independent Test**: Fail the properties figures and check Cash at Bank shows; fail the cash figures and check Properties shows.

- [X] T028 [P] [US3] Tests in `src/clutch-web/src/features/dashboard/DashboardPage.test.tsx`: failed properties load leaves Cash at Bank showing, failed cash load leaves Properties showing (US3-1, US3-2, SC-004)
- [X] T029 [US3] Make T028 pass in `src/clutch-web/src/features/dashboard/CashAtBankTab.tsx` and `PropertiesTab.tsx`: each tab calls only its own hook (FR-007, FR-008, SC-004)
- [X] T030 [US3] Run the quickstart.md `git grep` and remove any leftover Cash at Bank net position or asset field, type or fixture in `src/` and `tests/` (FR-009, SC-005)

**Checkpoint**: quickstart.md `git grep` returns only Balance Sheet uses; `npx vitest run src/features/dashboard` passes.

---

## Phase 6: Completion Gates

- [X] T031 [P] Update mocks to the narrowed cash response plus a properties route, and reach Properties through the strip, in `src/clutch-web/e2e/navigation.spec.ts` and `src/clutch-web/e2e/balance-sheet.spec.ts` (WEB-001, FR-001, FR-007, FR-010)
- [X] T032 [P] Move the Net Position and asset assertions in `src/clutch-web/e2e/dashboard.spec.ts`: asset cards checked on Properties, Cash at Bank shows only its two cards (WEB-001, FR-002, FR-003, SC-002)
- [X] T033 Add Properties tab states (loading, error, empty, data, tab current) in both themes at 320 px and desktop and narrow mocks in `src/clutch-web/e2e/style-guide.spec.ts`; update snapshots (WEB-001, SC-006, `clutch-ui-style` §9)
- [X] T034 Update the Net Position card row to the Properties tab and endpoint in `.specify/docs/code-index.md` (FR-009)
- [X] T035 Independent query review of the moved and removed reads in `PropertiesService.cs` and `CashAtBankDeltaService.cs` (DOT-002, `clutch-data-access`); record in `specs/068-dashboard-properties-tab/validation.md`
- [X] T036 Independent OWASP review of the full diff by a separate reviewer (SEC-001, SEC-003, SEC-004, `clutch-security-review`); record in `specs/068-dashboard-properties-tab/validation.md`
- [X] T037 Validate every UI compliance checklist item in both themes; record each result in `specs/068-dashboard-properties-tab/validation.md` (WEB-001, SC-006, `clutch-ui-style`)
- [X] T038 Run completion quality gates (quickstart.md commands only) and record results in `specs/068-dashboard-properties-tab/validation.md` (ENG-001, DOT-001, OPS-001, ARC-001, Perf & Observability, test cadence in `clutch-dotnet-service` / `clutch-frontend`)

---

## Dependencies & Execution Order

- Setup → Foundational → US2 → US1 → US3 → Completion Gates. US1 follows US2 because Foundational narrows the Cash at Bank data and US1's checkpoint renders Cash at Bank, which needs T018.
- T008 before T009 (asset read moves before it is removed). T010 needs T007, T008.
- T013 needs T012. T018 needs T014, T017. T019 after T018. T026 needs T013, T014.
- T029 needs T026, T018. T031–T033 need T012 and T027.

## Parallel Opportunities

- Foundational: T001–T006, T011
- US2: T015, T016
- US1: T021, T022, T023, T024
- Gates: T031, T032

## Implementation Strategy

MVP = Foundational + User Story 2 + User Story 1 (both P1). Deliver stories incrementally; each must pass its own tests before the next starts.

---

## Phase 7: Convergence

- [X] T039 Restore the Balance Sheet's single page-level "As of" subtitle: undo the per-box `asOfText` line in `src/clutch-web/src/features/dashboard/PositionBoxes.tsx`, put the `CardDescription` back in `src/clutch-web/src/features/balance-sheet/BalanceSheetPage.tsx`, and return `BalanceSheetPage.test.tsx` to its single `findByText('As of …')` assertions; or, if the user wants the move kept, record it in spec.md and plan.md through `/speckit-specify` and `/speckit-plan` first per FR-010, US2/AC5 (contradicts) — Resolved 2026-12-11: user kept the change; spec FR-010 and US2-5, plan, research R3 and contracts/dashboard-ui.md amended; code unchanged
- [X] T040 Return the asset card to its Cash at Bank look: undo the spacing, figure, icon and padding reductions in `src/clutch-web/src/features/dashboard/AssetCard.tsx` and the 12 px `LEVEL_ROOM` and month label padding in `AssetNetPositionChart.tsx`, have `PropertiesTab.tsx` use the `PLOT_HEIGHT` floor and remove `PROPERTIES_PLOT_MIN_HEIGHT` from `chartAxis.ts`, drop the "two properties fit" test from `e2e/dashboard-fit.spec.ts`, and refresh affected style-guide snapshots; or, if the user wants two properties to fit one screen, add that requirement to spec.md and plan.md (and align research.md R1 and contracts/dashboard-ui.md) through `/speckit-specify` and `/speckit-plan` first per FR-002, plan: Constraints (AssetCard moves unchanged), research R1 (Properties keeps PLOT_HEIGHT) (contradicts) — Resolved 2026-12-11: user kept the change; spec FR-002, FR-012, US1-6 and SC-008, plan, research R2 and contracts/dashboard-ui.md amended; code unchanged
