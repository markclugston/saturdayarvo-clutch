---

description: "Task list for 064 Balance Sheet Tab"
---

# Tasks: Balance Sheet Tab

**Input**: `specs/064-balance-sheet/` (plan.md, spec.md, data-model.md, research.md, contracts/balance-sheet-api.md, contracts/balance-sheet-ui.md, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.
- US1, US2 and US3 are all P1 and share one endpoint; they are built in that order. US4 and US5 are P2.

## Phase 1: Setup

- [X] T001 [P] Add `--chart-category-1`..`6` in both themes and expose them as `chart-category-1..6` in `src/clutch-web/src/index.css` per research.md R2 (FR-011, FR-013)

## Phase 2: Foundational (blocks all stories)

- [X] T002 [P] Unit tests for the shared `asOf` rule (missing, not a date, outside UTCâˆ’12â€¦UTC+14) in `tests/Clutch.API.Tests/Unit/Dashboard/AsOfDateTests.cs` per contracts/balance-sheet-api.md
- [X] T003 Move `ParseAsOf` and its error into `src/Clutch.API/Application/Dashboard/AsOfDate.cs`, taking the ProblemDetails title; call it from `CashAtBankDeltaService.cs` with no change to its responses
- [X] T004 Move the owner-scoped month-end reads out of `CashAtBankDeltaService.cs` into `src/Clutch.API/Application/Dashboard/MonthEndData.cs`, adding account description and asset name per data-model.md inputs (FR-012)
- [X] T005 Confirm `CashAtBankDeltaEndpointTests` and `CashAtBankDeltaRequestTests` still pass unchanged after T003â€“T004 (Dashboard response unchanged)
- [X] T006 [P] Move the three Net Position boxes into `src/clutch-web/src/features/dashboard/PositionBoxes.tsx` and render it from `NetPositionCard.tsx`, same look and test ids, per contracts/balance-sheet-ui.md
- [X] T007 [P] Add `BalanceSheetSchema` (reusing `MonthEndNetPositionSchema`, `kind` enum, `trend` length 13) to `src/clutch-web/src/lib/api/schemas.ts` per contracts/balance-sheet-api.md

**Checkpoint**: build + `CashAtBankDelta*`, `AsOfDateTests`, `NetPositionCard.test.tsx` pass.

---

## Phase 3: User Story 1 - Open The Balance Sheet And See Assets And Liabilities (Priority: P1) ðŸŽ¯ MVP

**Goal**: A "Balance Sheet" nav item opens a page listing month-end assets and liabilities with shares and bars. | **Independent Test**: Property $2,574,842.80 and Superannuation $654,280.55 appear in Assets; a âˆ’$872,416.32 account appears in Liabilities at $872,416.32.

- [X] T008 [P] [US1] Unit tests for asset, Savings and liability lines, zero-value and unvalued assets, ordering and ties, lines summing to totals, currencies apart, no-data AUD sheet in `tests/Clutch.API.Tests/Unit/Dashboard/BalanceSheetTests.cs` (FR-004, FR-006, FR-009, SC-003)
- [X] T009 [P] [US1] Integration tests (Docker SQL Server fixture): 401 unauthenticated, 200 shape, another user's rows never appear, `asOf` 400s name `asOf`, no writes, in `tests/Clutch.API.Tests/Integration/Dashboard/BalanceSheetEndpointTests.cs` (FR-003, FR-012)
- [X] T010 [P] [US1] Logging test: counts and status codes only, no amounts, names or descriptions, in `tests/Clutch.API.Tests/Integration/Dashboard/BalanceSheetLoggingTests.cs` (FR-012)
- [X] T011 [P] [US1] Unit tests for `share` text (whole percent half up, `<1%`, `0%`, zero total) and bar width minimum in `src/clutch-web/src/features/balance-sheet/shareText.test.ts` (FR-004, FR-006)
- [X] T012 [P] [US1] Component tests for `BalanceLinesCard` (title, Total, rows largest first, icons per research.md R1, sr-only caption and headers, bar accessible name, empty message) in `src/clutch-web/src/features/balance-sheet/BalanceLinesCard.test.tsx` (FR-004, FR-006, FR-009, FR-013)
- [X] T013 [P] [US1] Component tests for page title, "As of" text, loading status, error with Retry, one section per currency with `h2` in `src/clutch-web/src/features/balance-sheet/BalanceSheetPage.test.tsx` (FR-002, FR-003)
- [X] T014 [P] [US1] Test the "Balance Sheet" nav item sits between Dashboard and Accounts, opens the page and is `current` in `src/clutch-web/src/App.test.tsx` (FR-001)
- [X] T015 [US1] Implement `BalanceSheet`, `BalanceSheetLine` and inputs per data-model.md in `src/Clutch.API/Domain/Dashboard/BalanceSheet.cs`, reusing `AccountValue`, `Savings` and `NetPosition` (FR-004, FR-005, FR-006, FR-009)
- [X] T016 [US1] Implement `BalanceSheetMetrics` (outcome counter and duration histogram, described) in `src/Clutch.API/Application/Dashboard/BalanceSheetMetrics.cs` and export it in `src/Clutch.API/Application/TelemetryMeters.cs`
- [X] T017 [US1] Implement `BalanceSheetService` (reads via `MonthEndData`, calculates, maps to the contract response, logs counts only) in `src/Clutch.API/Application/Dashboard/BalanceSheetService.cs` (FR-003, FR-012)
- [X] T018 [US1] Add authorized `GET /api/balance-sheet` in `src/Clutch.API/Api/Endpoints/BalanceSheetEndpoints.cs`; map it and register the service and metrics in `src/Clutch.API/Program.cs` (FR-012)
- [X] T019 [P] [US1] Implement `share` and bar width in `src/clutch-web/src/features/balance-sheet/shareText.ts` per contracts/balance-sheet-ui.md Shares
- [X] T020 [P] [US1] Implement `useBalanceSheet` (`refetchOnMount: 'always'`, browser local `asOf`) in `src/clutch-web/src/features/balance-sheet/api.ts`
- [X] T021 [US1] Implement `BalanceLinesCard` in `src/clutch-web/src/features/balance-sheet/BalanceLinesCard.tsx` with `ListRegion` and `usePinnedList` per contracts/balance-sheet-ui.md (FR-004, FR-006, FR-009, FR-013)
- [X] T022 [US1] Implement `BalanceSheetPage` (title, As of, states, per-currency sections, Assets and Liabilities side by side) in `src/clutch-web/src/features/balance-sheet/BalanceSheetPage.tsx` (FR-002, FR-003)
- [X] T023 [US1] Add the "Balance Sheet" `SideNavItem` with Lucide `Scale` and open the page in `src/clutch-web/src/App.tsx` (FR-001, FR-013, SC-001)

**Checkpoint**: US1 tests pass.

---

## Phase 4: User Story 2 - See Totals And Change Since Last Month (Priority: P1)

**Goal**: Three boxes show Total Assets, Total Liabilities and Net Position with change vs the prior month. | **Independent Test**: Nov 2026 totals $3,774,354.94 / $1,257,499.19 show Net $2,516,855.75 and Total Assets "âˆ’$5,262.67, âˆ’0.1% vs Oct 2026".

- [X] T024 [P] [US2] Unit tests: `Latest` and `Prior` equal `NetPosition.Calculate` for the same inputs and currency, `Prior` null with no prior data, in `tests/Clutch.API.Tests/Unit/Dashboard/BalanceSheetTests.cs` (FR-007, SC-002)
- [X] T025 [P] [US2] Integration test: each sheet's `latest` and `prior` equal the Dashboard Net Position card to the cent in `tests/Clutch.API.Tests/Integration/Dashboard/BalanceSheetEndpointTests.cs` (FR-007, SC-002)
- [X] T026 [P] [US2] Component tests: boxes show totals and change colours, no change without prior, boxes equal card Totals, in `src/clutch-web/src/features/balance-sheet/BalanceSheetPage.test.tsx` (FR-007, FR-008, SC-005)
- [X] T027 [US2] Populate `Latest` and `Prior` from `NetPosition` in `src/Clutch.API/Domain/Dashboard/BalanceSheet.cs` and map them in `BalanceSheetService.cs` (FR-007)
- [X] T028 [US2] Render `PositionBoxes` above the cards in `src/clutch-web/src/features/balance-sheet/BalanceSheetPage.tsx` (FR-002, FR-008)

**Checkpoint**: US1 and US2 tests pass.

---

## Phase 5: User Story 3 - A Negative Account Offset By Its Available Balance (Priority: P1)

**Goal**: Only accounts still negative after adding available are liabilities; the rest count in Assets. | **Independent Test**: âˆ’$1,000 with $400 available lists a $600.00 liability; with $1,500 available it adds $500.00 to Assets.

- [X] T029 [P] [US3] Unit tests for spec US3 cases (âˆ’1,000 with 400, with 1,500, with no available; positive balance) in `tests/Clutch.API.Tests/Unit/Dashboard/BalanceSheetTests.cs` (FR-005, SC-004)
- [X] T030 [P] [US3] Integration test of the same cases through stored balances and available balances in `tests/Clutch.API.Tests/Integration/Dashboard/BalanceSheetEndpointTests.cs` (FR-005, SC-004)
- [X] T031 [US3] Fix any failing case in `src/Clutch.API/Domain/Dashboard/BalanceSheet.cs` so lines follow `AccountValue.Of` and Savings per data-model.md line rules (FR-005)

**Checkpoint**: US1â€“US3 tests pass.

---

## Phase 6: User Story 4 - See Net Position Over Time (Priority: P2)

**Goal**: A Net Position Trend card plots 13 month ends. | **Independent Test**: Data Nov 2025â€“Nov 2026 plots 13 points ending at the Net Position box.

- [X] T032 [P] [US4] Unit tests: `Trend` has 13 months oldest first, null before the currency's first data, last equals `Latest`, in `tests/Clutch.API.Tests/Unit/Dashboard/BalanceSheetTests.cs` (FR-010)
- [X] T033 [P] [US4] Component tests: 13 months on the axis, null months draw no point and break the line, $0 on the axis, accessible name and sr-only values in `src/clutch-web/src/features/balance-sheet/NetPositionTrendChart.test.tsx` (FR-010, FR-013)
- [X] T034 [US4] Build `Trend` from `MonthEndSeries` in `src/Clutch.API/Domain/Dashboard/BalanceSheet.cs` and map it in `BalanceSheetService.cs` (FR-010)
- [X] T035 [US4] Implement `NetPositionTrendChart` following `CashAtBankBalanceChart.tsx` and `chartAxis.ts` in `src/clutch-web/src/features/balance-sheet/NetPositionTrendChart.tsx`; render it in `BalanceSheetPage.tsx` (FR-002, FR-010)

**Checkpoint**: US1â€“US4 tests pass.

---

## Phase 7: User Story 5 - See How Assets Are Allocated (Priority: P2)

**Goal**: An Asset Allocation ring and legend show each asset's share. | **Independent Test**: Six assets at 68/17/9/3/1/1% give six segments and legend rows largest first, with Total Assets in the centre.

- [X] T036 [P] [US5] Unit tests: zero amounts dropped, 6 assets give 6 segments, 7+ give top 5 plus "Other" with combined amount and share, in `src/clutch-web/src/features/balance-sheet/allocationSegments.test.ts` (FR-011)
- [X] T037 [P] [US5] Component tests: segment and dot colours match by index, "Other" uses category 6, centre compact Total, accessible name, empty message, in `src/clutch-web/src/features/balance-sheet/AssetAllocationCard.test.tsx` (FR-011, FR-013)
- [X] T038 [US5] Implement `allocationSegments` in `src/clutch-web/src/features/balance-sheet/allocationSegments.ts` per contracts/balance-sheet-ui.md Asset Allocation (FR-011)
- [X] T039 [US5] Implement `AssetAllocationCard` (SVG ring, legend, empty state) in `src/clutch-web/src/features/balance-sheet/AssetAllocationCard.tsx`; render it beside the trend in `BalanceSheetPage.tsx` (FR-002, FR-011)

**Checkpoint**: all story tests pass.

---

## Phase 8: Polish

- [X] T040 [P] Add the three Complexity Tracking rows for `balance-sheet/BalanceLinesCard.tsx` to Approved differences in `.claude/skills/clutch-ui-style/references/lists.md`, then run `.\.specify\tools\sync-agent-config.ps1 -From claude`
- [X] T041 [P] Add Balance Sheet pointers (domain, service, endpoint, feature folder, `MonthEndData`, `AsOfDate`) to `.specify/docs/code-index.md`

---

## Phase 9: Completion Gates

- [X] T042 Browser test (mocked API): nav position and current state, title and As of, boxes equal card Totals, lines with `<1%`, empty cards, trend points, ring with "Other", axe in both themes, in `src/clutch-web/e2e/balance-sheet.spec.ts`; extend `e2e/navigation.spec.ts` (WEB-001, FR-001, FR-002, SC-001, SC-005)
- [X] T043 Add the Assets and Liabilities lists to `pinnedLists` and states in `src/clutch-web/e2e/style-guide.spec.ts` (WEB-001, `clutch-ui-style` Â§12)
- [X] T044 Independent query review of the new and moved month-end reads in `MonthEndData.cs` (DOT-002, `clutch-data-access`); record in `specs/064-balance-sheet/validation.md`
- [X] T045 Independent security review of the full diff (SEC-001, SEC-003, SEC-004, `clutch-security-review`); record in `specs/064-balance-sheet/validation.md`
- [X] T046 Review against ARC-001, OPS-001 and Perf & Observability (logs, `MetricDescriptionTests`, loading state); record in `specs/064-balance-sheet/validation.md`
- [X] T047 Validate every UI compliance checklist item in both themes; record each result in `specs/064-balance-sheet/validation.md` (WEB-001, FR-013, `clutch-ui-style`)
- [X] T048 Run completion quality gates (quickstart.md commands only) and record results in `specs/064-balance-sheet/validation.md` (ENG-001, DOT-001, test cadence in `clutch-dotnet-service` / `clutch-frontend`)

---

## Dependencies & Execution Order

- Setup â†’ Foundational â†’ US1 â†’ US2 â†’ US3 â†’ US4 â†’ US5 â†’ Polish â†’ Completion Gates.
- T003 needs T002; T004 needs T003; T005 needs T004; T017 needs T004 and T016; T018 needs T017.
- T021 needs T019; T022 needs T020, T021 and T007; T023 needs T022; T028 needs T006.
- `BalanceSheet.cs` (T015, T027, T031, T034), `BalanceSheetPage.tsx` (T022, T028, T035, T039) and `BalanceSheetTests.cs` (T008, T024, T029, T032): edit in task order.
- T039 needs T001 and T038; T043 needs T021.

## Parallel Opportunities

- Setup/Foundational: T001, T002, T006, T007
- US1: T008, T009, T010, T011, T012, T013, T014; then T019, T020
- US2: T024, T025, T026
- US3: T029, T030
- US4: T032, T033
- US5: T036, T037
- Polish: T040, T041

## Implementation Strategy

MVP = User Story 1 (page, lists and navigation). US2 and US3 complete the P1 figures before US4 and US5 add the charts. Each story must pass its own tests before the next starts.

---

## Phase 10: Convergence

- [X] T049 Reconcile the 6-line Assets and Liabilities lists (5 largest plus an "Other", `topLines.ts`, no `ListRegion`/`usePinnedList`, removed from `pinnedLists`) with the artifacts: record the user's 2026-12-10 request in `specs/064-balance-sheet/spec.md` (US1 AC3/AC4, FR-011 "The Assets card still lists every asset"), `contracts/balance-sheet-ui.md` (Assets and Liabilities), and a fourth Complexity Tracking row in `plan.md` matching `references/lists.md`, or restore every line per FR-011 and US1/AC3 (contradicts)
- [X] T050 Reconcile the Net Position trend (every month from the first data, at least 13, newest on the left; API `trend` `min(13)`) with the artifacts: record the user's 2026-12-10 request in `specs/064-balance-sheet/spec.md` (FR-010, US4 AC1), `contracts/balance-sheet-api.md` ("exactly 13") and `data-model.md` (`Trend` `[13]`), or restore 13 month ends per FR-010 (contradicts)
- [X] T051 Reconcile asset and liability names never being cut off in `src/clutch-web/src/features/balance-sheet/BalanceLinesCard.tsx` with `contracts/balance-sheet-ui.md` ("truncated with `title`"): update the contract row, or truncate with a `title` per contracts/balance-sheet-ui.md (contradicts)
