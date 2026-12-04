---

description: "Dashboard Net Position Card task list"
---

# Tasks: Dashboard Net Position Card

**Input**: `specs/049-dashboard-net-position/` (plan.md, spec.md, research.md, data-model.md, contracts/, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.
- No Setup phase: no new package, config, migration or token.

---

## Phase 1: Foundational (blocks all stories)

- [X] T001 Move the forward-reading month-end series out of `CashAtBankDelta.cs` into `src/Clutch.API/Domain/Dashboard/MonthEndSeries.cs` per data-model.md Rules; existing `CashAtBankDeltaTests` stay green (FR-008)
- [X] T002 [P] Add `NetPositionSchema` to `CashAtBankDeltaSchema` and export `type NetPosition` in `src/clutch-web/src/lib/api/schemas.ts` per contracts/dashboard-api.md Client schema (FR-017)
- [X] T003 [P] Add `netPositions` (rise, fall, flat, no prior, zero prior, negative prior Net) to fixtures in `src/clutch-web/src/features/dashboard/testSupport.ts`

**Checkpoint**: `dotnet build`, `dotnet test --filter "FullyQualifiedName~Dashboard"`, lint and typecheck pass.

---

## Phase 2: User Story 1 - See Net Position At Month End (Priority: P1) 🎯 MVP

**Goal**: A Net Position card above each currency's Cash at Bank cards shows the three month-end totals | **Independent Test**: spec US1 Independent Test

- [X] T004 [P] [US1] Unit tests for every data-model.md Rule and Examples row, valuation carry-forward, R1, R2 and currency separation in `tests/Clutch.API.Tests/Unit/Dashboard/NetPositionTests.cs` (FR-004..FR-008, FR-015, SC-001)
- [X] T005 [P] [US1] Endpoint tests: ownership of accounts and assets, mortgage with and without linked account, valuation after month end, two currencies, assets-only currency, response shape per contracts/dashboard-api.md in `tests/Clutch.API.Tests/Integration/Dashboard/CashAtBankDeltaEndpointTests.cs` (FR-002, FR-005, FR-006, FR-015, FR-017, SEC-001, SEC-004)
- [X] T006 [P] [US1] Log carries the net position count and no amounts in `tests/Clutch.API.Tests/Integration/Dashboard/CashAtBankDeltaLoggingTests.cs` (OPS-001, SEC-003)
- [X] T007 [P] [US1] Card tests: title, each box's month, three boxes in order with amounts, negative Net, empty state in `src/clutch-web/src/features/dashboard/NetPositionCard.test.tsx` (FR-001..FR-003, FR-007, FR-011)
- [X] T008 [P] [US1] Page tests: card first per currency, " (CODE)" titles with two currencies, assets-only currency, empty state in `src/clutch-web/src/features/dashboard/DashboardPage.test.tsx` (FR-001, FR-015)
- [X] T009 [US1] Domain types and calculation per data-model.md (`NetPositionAsset`, `NetPositionValuation`, `MonthEndNetPosition`, `NetPositionCard`) in `src/Clutch.API/Domain/Dashboard/NetPosition.cs` (FR-004..FR-008, FR-015)
- [X] T010 [US1] Read owner's assets and valuations on or before `asOf` (no-tracking), return `netPositions`, log count in `src/Clutch.API/Application/Dashboard/CashAtBankDeltaService.cs` (FR-005, FR-017, DOT-002, OPS-001)
- [X] T011 [US1] Card header, three tinted boxes, amounts per contracts/net-position-ui.md in `src/clutch-web/src/features/dashboard/NetPositionCard.tsx` (FR-001..FR-003, FR-011)
- [X] T012 [US1] Per-currency ordering (Net Position card then Cash at Bank cards) and empty state per contracts/net-position-ui.md Placement in `src/clutch-web/src/features/dashboard/DashboardPage.tsx` (FR-001, FR-015, FR-016)

**Checkpoint**: T004–T008 pass; `dotnet test --filter "FullyQualifiedName~Dashboard"` and `npx vitest run src/features/dashboard` pass.

---

## Phase 3: User Story 2 - See Movement From Last Month (Priority: P2)

**Goal**: Each box shows its coloured change badge, percentage and "vs" month | **Independent Test**: spec US2 Independent Test

- [X] T013 [P] [US2] Unit tests for change, percentage (zero prior omitted, negative prior Net), −0 as no change and status per `goodWhen` in `src/clutch-web/src/features/dashboard/netPositionChange.test.ts` (FR-009, FR-010, SC-001, SC-002)
- [X] T014 [P] [US2] Card tests: rise, fall and flat on each box, liabilities inverted colours, no prior hides badge, percentage and "vs" line, screen-reader text in `src/clutch-web/src/features/dashboard/NetPositionCard.test.tsx` (FR-009, FR-010, FR-012, FR-013, SC-002, SC-004)
- [X] T015 [US2] Pure change, percentage and status logic per contracts/net-position-ui.md Badge in `src/clutch-web/src/features/dashboard/netPositionChange.ts` (FR-009, FR-010)
- [X] T016 [US2] Extract the badge to `src/clutch-web/src/features/dashboard/ChangeBadge.tsx` with a `goodWhen` prop; `MonthTotals.tsx` uses it with `'up'` and its tests stay green (FR-010, FR-013)
- [X] T017 [US2] Badge, percentage and "vs" line on each box using `ChangeBadge` and `netPositionChange` in `src/clutch-web/src/features/dashboard/NetPositionCard.tsx` (FR-009, FR-010, FR-012, FR-013, SC-004)

**Checkpoint**: T013, T014 and existing `MonthTotals.test.tsx` pass; lint and typecheck pass.

---

## Phase 4: Completion Gates

- [X] T018 Browser test: card first with each box's month, three totals and badges against the integration API in `src/clutch-web/e2e/dashboard.spec.ts` (WEB-001, FR-001..FR-003)
- [X] T019 Card states (rise, fall, flat, no prior, empty, two currencies), narrow wrap, three boxes on one line at 1920×1080 (page scrolls; a taller screen is filled), both themes with axe, in `src/clutch-web/e2e/style-guide.spec.ts` (WEB-001, FR-016, SC-003)
- [X] T020 Independent query review of the asset and valuation reads; record in `specs/049-dashboard-net-position/validation.md` (DOT-002, `clutch-data-access`)
- [X] T021 Independent security review of the full diff; record in `specs/049-dashboard-net-position/validation.md` (SEC-001, SEC-003, SEC-004, `clutch-security-review`)
- [X] T022 Validate every UI compliance checklist item in both themes; record each result in `specs/049-dashboard-net-position/validation.md` (WEB-001, `clutch-ui-style`)
- [X] T023 Run `quickstart.md`, backend and frontend quality gates incl. existing `DashboardMetrics` and `asOf` validation tests; record results in `specs/049-dashboard-net-position/validation.md` (ENG-001, DOT-001, OPS-001, Perf & Observability)

---

## Dependencies & Execution Order

- Foundational → US1 → US2 → Completion Gates.
- T009 needs T001 and T004; T010 needs T009 and T005, T006; T011 needs T002, T003, T007; T012 needs T011 and T008.
- T015 needs T013; T017 needs T011, T014, T015, T016 (same file as T011).
- T018, T019 need T012 and T017; T020–T023 need every task before them.

## Parallel Opportunities

- Foundational: T002, T003 (T001 alongside, backend only)
- US1: T004, T005, T006, T007, T008; then backend (T009→T010) alongside frontend (T011→T012)
- US2: T013, T014, T016

## Implementation Strategy

MVP = User Story 1. Deliver stories incrementally; each must pass its own tests before the next starts.

---

## Phase 5: Convergence

- [X] T024 Rerun the integration browser test `src/clutch-web/e2e/dashboard.spec.ts` against the integration API now that the boxes show the month under each amount and no "As at", info buttons or subtitle, and record the result in the "Rerun After UI Changes" table of `specs/049-dashboard-net-position/validation.md` per T018, ENG-001 (partial)
