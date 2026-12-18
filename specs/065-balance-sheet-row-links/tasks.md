---

description: "Task list for 065 Balance Sheet Row Links"
---

# Tasks: Balance Sheet Row Links

**Input**: `specs/065-balance-sheet-row-links/` (plan.md, spec.md, research.md, data-model.md, contracts/, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.

## Phase 1: Setup

None: no new package, config or project.

## Phase 2: Foundational (blocks all stories)

Both stories need each line to carry its id (FR-006) and a clickable row (FR-004, FR-005).

- [X] T001 [P] Unit tests in `tests/Clutch.API.Tests/Unit/Dashboard/BalanceSheetTests.cs`: asset lines carry the asset id, liability lines the account id, Savings null, order unchanged (FR-006, FR-007, data-model.md `BalanceSheetLine`)
- [X] T002 [P] Endpoint tests in `tests/Clutch.API.Tests/Integration/Dashboard/BalanceSheetEndpointTests.cs`: `id` in the JSON per contracts/balance-sheet-api.md, null for savings, another user's ids never appear (FR-006, SEC-001)
- [X] T003 [P] Schema tests for `BalanceSheetLineSchema` `id` and the savings ⇔ null refine per contracts/balance-sheet-api.md in `src/clutch-web/src/lib/api/schemas.test.ts` (FR-006)
- [X] T004 [P] Tests in `src/clutch-web/src/features/balance-sheet/topLines.test.ts`: shown lines keep `id`, "Other" has `id: null` (FR-004, data-model.md Shown line)
- [X] T005 [P] Component tests in `src/clutch-web/src/features/balance-sheet/BalanceLinesCard.test.tsx` per contracts/balance-sheet-ui.md: row with id has a button named for the line, click anywhere on the row and Enter/Space call `onOpen(id)` once, pointer and hover classes; Savings and Other have none (FR-004, FR-005, SC-003)
- [X] T006 Add `Id` to `BalanceSheetLine` and sort `Ordered` by it in `src/Clutch.API/Domain/Dashboard/BalanceSheet.cs` per data-model.md (FR-006, FR-007)
- [X] T007 Add `Id` to `BalanceSheetLineItem` and map it in `src/Clutch.API/Application/Dashboard/BalanceSheetService.cs`; logs stay counts-only (FR-006, SEC-003)
- [X] T008 [P] Add `id` with the refine to `BalanceSheetLineSchema` in `src/clutch-web/src/lib/api/schemas.ts`; update fixtures in `src/clutch-web/src/features/balance-sheet/testSupport.ts` (FR-006)
- [X] T009 Keep `id` on shown lines and set it null on "Other" in `src/clutch-web/src/features/balance-sheet/topLines.ts` (FR-004)
- [X] T010 Make lines with an id clickable rows with `onOpen` prop in `src/clutch-web/src/features/balance-sheet/BalanceLinesCard.tsx` per contracts/balance-sheet-ui.md, on `ListRow`/`ListCell` with token classes; other cells unchanged (FR-004, FR-005, FR-007)

**Checkpoint**: `dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~BalanceSheet"` and `npx vitest run src/features/balance-sheet` pass.

---

## Phase 3: User Story 1 - Open An Asset From The Assets List (Priority: P1) 🎯 MVP

**Goal**: Clicking an asset line opens that asset's edit screen in the Assets tab, and Back returns to the Balance Sheet. | **Independent Test**: Clicking the "Property" line opens `/assets/{id}` with Assets current; Back shows the Balance Sheet.

- [X] T011 [P] [US1] Tests in `src/clutch-web/src/features/balance-sheet/BalanceSheetPage.test.tsx`: Assets card rows call `onOpenAsset(id)`, in every currency's cards (FR-001)
- [X] T012 [P] [US1] Tests in `src/clutch-web/src/App.test.tsx`: opening an asset from the Balance Sheet shows `AssetPage` at `/assets/{id}` with Assets current, and Back returns to the Balance Sheet (FR-001, FR-003, SC-002, research R1)
- [X] T013 [US1] Add `onOpenAsset` and wire the Assets card's `onOpen` to it in `src/clutch-web/src/features/balance-sheet/BalanceSheetPage.tsx` per contracts/balance-sheet-ui.md (FR-001)
- [X] T014 [US1] Pass `onOpenAsset` via `openAssets({ page: 'asset', assetId })` and keep `showBalanceSheet` set on Assets opens and Assets popstate per research R1 in `src/clutch-web/src/App.tsx` (FR-001, FR-003, SC-001)

**Checkpoint**: `npx vitest run src/features/balance-sheet src/App` passes.

---

## Phase 4: User Story 2 - Open An Account From The Liabilities List (Priority: P1)

**Goal**: Clicking a liability line opens that account's edit screen in the Accounts tab. | **Independent Test**: Clicking the −$872,416.32 account line shows its `AccountDetails` with Accounts current.

- [X] T015 [P] [US2] Tests in `src/clutch-web/src/features/balance-sheet/BalanceSheetPage.test.tsx`: Liabilities card rows call `onOpenAccount(id)`, in every currency's cards (FR-002)
- [X] T016 [P] [US2] Tests in `src/clutch-web/src/App.test.tsx`: opening an account from the Balance Sheet shows that account's `AccountDetails` with Accounts current, as selecting it in Accounts does (FR-002, FR-003, SC-002)
- [X] T017 [US2] Add `onOpenAccount` and wire the Liabilities card's `onOpen` to it in `src/clutch-web/src/features/balance-sheet/BalanceSheetPage.tsx` per contracts/balance-sheet-ui.md (FR-002)
- [X] T018 [US2] Pass `onOpenAccount` (as `onAccounts`, then `setSelectedAccountId`) in `src/clutch-web/src/App.tsx` per contracts/balance-sheet-ui.md (FR-002, FR-003, SC-001)

**Checkpoint**: `npx vitest run src/features/balance-sheet src/App` passes.

---

## Phase 5: Polish

- [X] T019 [P] Add the clickable-row row for `balance-sheet/BalanceLinesCard.tsx` from plan.md Complexity Tracking to Approved differences in `.claude/skills/clutch-ui-style/references/lists.md`, then run `.\.specify\tools\sync-agent-config.ps1 -From claude` (WEB-001)

---

## Phase 6: Completion Gates

- [X] T020 Browser test (mocked API) in `src/clutch-web/e2e/balance-sheet.spec.ts`: asset row to `/assets/{id}` with Assets current and Back to the Balance Sheet; liability row to the account with Accounts current; Enter opens once; Savings and Other not clickable; second currency; axe in both themes (WEB-001, FR-001, FR-002, FR-004, FR-005, SC-001, SC-002, SC-003)
- [X] T021 Add a hovered and a focused clickable-row state to the `balance-sheet` states in `src/clutch-web/e2e/style-guide.spec.ts` (WEB-001, `clutch-ui-style` §9, §12)
- [X] T022 Independent security review of the full diff (SEC-001, SEC-003, `clutch-security-review`); record in `specs/065-balance-sheet-row-links/validation.md`
- [X] T023 Validate every UI compliance checklist item in both themes; record each result in `specs/065-balance-sheet-row-links/validation.md` (WEB-001, FR-007, SC-003, `clutch-ui-style`)
- [X] T024 Run completion quality gates (quickstart.md commands only) and record results in `specs/065-balance-sheet-row-links/validation.md` (ENG-001, DOT-001, test cadence in `clutch-dotnet-service` / `clutch-frontend`)

---

## Dependencies & Execution Order

- Foundational → US1 → US2 → Polish → Completion Gates.
- T006 before T007; T008 before T009 before T010.
- T013 and T017 both edit `BalanceSheetPage.tsx`; T014 and T018 both edit `App.tsx`: run each pair in order.
- T020 and T021 need T014 and T018.

## Parallel Opportunities

- Foundational: T001, T002, T003, T004, T005 (tests); T008 alongside T006/T007.
- US1: T011, T012.
- US2: T015, T016.
- Polish: T019 alongside any story.

## Implementation Strategy

MVP = Foundational + User Story 1. Deliver stories incrementally; each must pass its own tests before the next starts.

## Phase 7: Convergence

- [X] T025 CRITICAL: Run an independent OWASP Top 10 review of the full diff with a separate reviewer (`clutch-security-review`), replacing the self-review recorded in `specs/065-balance-sheet-row-links/validation.md` T022, and remediate any finding per Constitution SEC-001 (contradicts)
- [X] T026 Add the second-currency case to `src/clutch-web/e2e/balance-sheet.spec.ts`: a second currency's asset and liability rows open their own asset and account, then record the result in `specs/065-balance-sheet-row-links/validation.md` per T020 (partial)
- [X] T027 Correct the hover class recorded in `specs/065-balance-sheet-row-links/validation.md` T023 to the `group-hover:bg-hover` cell tint that `BalanceLinesCard.tsx` uses per T023 (partial)
