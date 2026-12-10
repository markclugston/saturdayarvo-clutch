---

description: "Task list for 066 Net Position Trend Hover Panel"
---

# Tasks: Net Position Trend Hover Panel

**Input**: `specs/066-net-position-trend-hover/` (plan.md, spec.md, data-model.md, contracts/, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.

## Phase 1: Setup

None: no new package, config or project.

## Phase 2: Foundational (blocks all stories)

Each trend month must carry its three totals (FR-002) before the panel can show them.

- [X] T001 [P] Unit tests in `tests/Clutch.API.Tests/Unit/Dashboard/BalanceSheetTests.cs`: each trend month's totals equal that month end's boxes, null before first data, last equals `Latest` (FR-002, FR-004, SC-001, SC-002)
- [X] T002 [P] Endpoint tests in `tests/Clutch.API.Tests/Integration/Dashboard/BalanceSheetEndpointTests.cs`: trend item fields and order per contracts/balance-sheet-api.md, `0.00` liabilities, another user's data never appears (FR-002, FR-006, SEC-001)
- [X] T003 [P] Schema tests for trend item `totalAssets`/`totalLiabilities` and the null-together refine per data-model.md in `src/clutch-web/src/lib/api/schemas.test.ts` (FR-002, FR-004)
- [X] T004 Add `TotalAssets`, `TotalLiabilities` to `BalanceSheetTrendItem` and map them in `src/Clutch.API/Application/Dashboard/BalanceSheetService.cs` per data-model.md; logs stay counts-only (FR-002, FR-006, SEC-003)
- [X] T005 [P] Add the two fields with the refine to the trend item in `src/clutch-web/src/lib/api/schemas.ts`; make `trendOf` fill them in `src/clutch-web/src/features/balance-sheet/testSupport.ts` (FR-002)

**Checkpoint**: `dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~BalanceSheet"` and `npx vitest run src/lib/api` pass.

---

## Phase 3: User Story 1 - See A Month's Totals On Hover (Priority: P1) 🎯 MVP

**Goal**: Hovering or focusing a trend point shows the month's Total Assets, Total Liabilities and Net Position. | **Independent Test**: Hovering the Nov 2026 point shows "Nov 2026" and figures equal to the three total boxes.

- [X] T006 [P] [US1] Component tests in `src/clutch-web/src/features/balance-sheet/NetPositionTrendChart.test.tsx` per contracts/balance-sheet-ui.md: panel on hover and focus with month and three figures in order, negative sign, no column stop or panel for a null month, Escape and pointer-leave close, sr-only table four columns, point/line/label counts unchanged (FR-001, FR-003, FR-004, FR-005, SC-001)
- [X] T007 [P] [US1] Tests in `src/clutch-web/src/features/dashboard/AssetNetPositionChart.test.tsx` still pass with the imported `PanelRow`: panel rows unchanged (FR-003)
- [X] T008 [US1] Move `PanelRow` unchanged from `src/clutch-web/src/features/dashboard/AssetNetPositionChart.tsx` into an export of `src/clutch-web/src/features/dashboard/ChartHoverPanel.tsx` and import it back (FR-003, FR-007)
- [X] T009 [US1] Add frame, focusable month columns, scroll handling and the `ChartHoverPanel` with three `PanelRow`s in `src/clutch-web/src/features/balance-sheet/NetPositionTrendChart.tsx` per contracts/balance-sheet-ui.md, token classes only (FR-001, FR-003, FR-004, FR-006, FR-007, SC-004)
- [X] T010 [US1] Add Total Assets and Total Liabilities columns, "No data" for null months, to the sr-only table in `src/clutch-web/src/features/balance-sheet/NetPositionTrendChart.tsx` per contracts/balance-sheet-ui.md (FR-005)

**Checkpoint**: `npx vitest run src/features/balance-sheet src/features/dashboard src/lib/api` passes.

---

## Phase 4: Completion Gates

- [X] T011 Browser test (mocked API) in `src/clutch-web/e2e/balance-sheet.spec.ts`: Nov 2026 panel equals the boxes, earlier month, Tab and Escape, pointer-leave, no panel before first data, panel covers point and stays in chart at newest/oldest/highest/lowest and scrolled narrow, axe in both themes (WEB-001, FR-001, FR-003, FR-004, SC-001, SC-002, SC-003)
- [X] T012 Check the Dashboard asset chart's panel is unchanged in `src/clutch-web/e2e/dashboard.spec.ts` (run it; add an assertion only if no existing test covers the panel rows) (FR-003)
- [X] T013 Give the trend fixture totals and add a panel-open state for the Net Position Trend in both themes in `src/clutch-web/e2e/style-guide.spec.ts` (WEB-001, FR-007, `clutch-ui-style` §5, §9)
- [X] T014 Independent OWASP review of the full diff by a separate reviewer (SEC-001, SEC-003, `clutch-security-review`); record in `specs/066-net-position-trend-hover/validation.md`
- [X] T015 Validate every UI compliance checklist item in both themes; record each result in `specs/066-net-position-trend-hover/validation.md` (WEB-001, FR-007, `clutch-ui-style`)
- [X] T016 Run completion quality gates (quickstart.md commands only) and record results in `specs/066-net-position-trend-hover/validation.md` (ENG-001, DOT-001, test cadence in `clutch-dotnet-service` / `clutch-frontend`)

---

## Dependencies & Execution Order

- Setup → Foundational → User Story 1 → Completion Gates.
- T004 needs T001, T002; T005 needs T003.
- T009 needs T005 and T008; T010 follows T009 (same file).
- T011, T012, T013 need T009 and T010.

## Parallel Opportunities

- Foundational: T001, T002, T003 (tests); T005 alongside T004.
- US1: T006, T007.
- Gates: T011, T012, T013 (different files).

## Implementation Strategy

MVP = Foundational + User Story 1 (the whole feature). Each phase must pass its own tests before the next starts.
