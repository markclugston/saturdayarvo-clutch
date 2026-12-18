---

description: "Task list for Format Whole-Number Fields"
---

# Tasks: Format Whole-Number Fields

**Input**: `specs/036-format-import-limits/` (plan.md, spec.md, contracts/ui.md, quickstart.md)

**Tests**: REQUIRED (ENG-001). Write tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

Web paths are under `src/clutch-web/`, API paths under `src/Clutch.API/`, API test paths under `tests/Clutch.API.Tests/`.

## Phase 2: Foundational - whole-number formatting (blocks US1 and US3)

- [X] T001 Tests for every `formatWholeNumber` row in contracts/ui.md, and `decimals={0}` stripping typed and pasted non-digits, in `src/features/mortgages/FormattedNumberField.test.tsx` (FR-001, FR-003, SC-002)
- [X] T002 Export `formatWholeNumber` beside `formatCurrency` in `src/features/mortgages/FormattedNumberField.tsx` to pass T001 (FR-001, FR-003, WEB-001)

**Checkpoint**: `npm test -- FormattedNumberField` passes.

---

## Phase 3: User Story 1 - Read And Edit Formatted Limits (Priority: P1) 🎯 MVP

**Goal**: FR-001 to FR-007, FR-011 | **Independent Test**: open Import Limits, change each field, leave it, save, and compare displayed and saved values.

- [X] T003 [P] [US1] Tests in `src/features/admin/ImportLimitsPage.test.tsx` for US1 scenarios 1-6, edge cases and the contracts/ui.md field-error table, incl. server `errors` keys (FR-001..007, SC-001, SC-002, SC-003)
- [X] T004 [P] [US1] Integration tests in `Integration/Admin/ImportLimitSettingsTests.cs` for every row of contracts/ui.md Server errors; nothing saved; valid update still `200` (FR-011, SC-005, SEC-004)
- [X] T005 [P] [US1] In `e2e/admin-import-limits.spec.ts`, a changed limit saves and shows grouped after save (FR-005, SC-001)
- [X] T006 [US1] `LimitInput` on `FormattedNumberField` with string drafts, UI validation and server field errors per plan and contracts/ui.md in `src/features/admin/ImportLimitsPage.tsx` (FR-001..007)
- [X] T007 [US1] PUT reads the body itself per plan (sibling `NavigationPreferenceEndpoints.cs`) and returns field-named errors in `Api/Endpoints/AdminImportLimitEndpoints.cs` (FR-011, SEC-001, SEC-004)

**Checkpoint**: T003, T004 and T005 pass.

---

## Phase 4: User Story 2 - Left-Aligned Screen (Priority: P2)

**Goal**: FR-008 | **Independent Test**: on a wide window, the Import Limits heading's left edge matches the Your Accounts heading's.

- [X] T008 [US2] In `e2e/admin-import-limits.spec.ts`, compare the Import Limits and Your Accounts heading left edges at desktop and narrow widths; form width unchanged (FR-008, SC-004)
- [X] T009 [US2] Render the admin settings `ContentPanel` as for other screens, keeping the section's `max-w-xl`, in `src/App.tsx` per plan (FR-008, WEB-001)

**Checkpoint**: T008 passes.

---

## Phase 5: User Story 3 - Formatted Mortgage Duration (Priority: P3)

**Goal**: FR-009, FR-010 | **Independent Test**: type and paste into Duration on a mortgage, leave the field, and save.

- [X] T010 [P] [US3] Tests in `src/features/mortgages/LoanDetailsForm.test.tsx` for US3 scenarios 1-4 and the unchanged Duration errors (FR-009, FR-010, SC-001, SC-002)
- [X] T011 [US3] Duration as `FormattedNumberField` with `formatWholeNumber` per contracts/ui.md Field usage in `src/features/mortgages/LoanDetailsForm.tsx`; `loanDraft.ts` unchanged (FR-009, FR-010)

**Checkpoint**: T010 passes.

---

## Phase 6: Completion Gates

- [X] T012 Add an `import-limits-field-errors` state (empty and over-maximum fields) after `import-limits-errors` in `src/clutch-web/e2e/style-guide.spec.ts` (WEB-001, ENG-001, SC-003)
- [X] T013 Update whole-number guidance in `.claude/skills/clutch-ui-style/references/forms-components.md` §4 and `.claude/skills/clutch-frontend/SKILL.md` per plan (WEB-001)
- [X] T014 Update `.specify/docs/code-index.md` row and `assumptions.md` per plan, then run `.\.specify\tools\sync-agent-config.ps1 -From claude` (ARC-001)
- [X] T015 Independent security review of the full diff, focused on T007 body reading (SEC-001, SEC-004, `clutch-security-review`)
- [X] T016 Validate every UI compliance checklist item in both themes; record each result in `specs/036-format-import-limits/validation.md` (WEB-001, `clutch-ui-style`)
- [X] T017 Run the commands in `specs/036-format-import-limits/quickstart.md`; record results in `validation.md` (ENG-001, DOT-001)

---

## Phase 7: Preference Save Errors (added after implementation)

**Goal**: FR-012, SC-006 | **Independent Test**: send an undecodable name and text value to each preference save.

- [X] T018 [P] Tests in `Integration/Preferences/NavigationPreferenceTests.cs` and `Integration/Preferences/LoanPayoffTimelinePreferenceTests.cs` for undecodable names and text values per contracts/ui.md Preference save errors: `400`, `invalid` outcome, nothing saved (FR-012, SC-006, SEC-004)
- [X] T019 Treat undecodable text as an invalid body in `Api/Endpoints/NavigationPreferenceEndpoints.cs` and `Api/Endpoints/LoanPayoffTimelinePreferenceEndpoints.cs` per plan (FR-012, SEC-001)
- [X] T020 Independent security review of the Phase 7 diff; record it in `validation.md` (SEC-001, SEC-004, `clutch-security-review`)
- [X] T021 Run the .NET quality gates (build, all tests, vulnerable packages); record results in `validation.md` (ENG-001, DOT-001)

**Checkpoint**: T018 fails before T019 and passes after.

---

## Phase 8: Tab Selection (added after implementation)

**Goal**: FR-013, SC-007 | **Independent Test**: Tab into a formatted field holding 1,000 or more and type.

- [X] T022 [P] Tests for contracts/ui.md Focus selection in `src/features/mortgages/FormattedNumberField.test.tsx` and in `e2e/admin-import-limits.spec.ts` (real browser) (FR-013, SC-007)
- [X] T023 Keep a full selection across the value swap in `src/features/mortgages/FormattedNumberField.tsx` per plan (FR-013, WEB-001)
- [X] T024 Run the frontend quality gates and browser suites; record results and the UI checklist outcome in `validation.md` (ENG-001, WEB-001)

**Checkpoint**: T022 fails before T023 and passes after.

---

## Phase 9: Balance Date And View Save Field Errors (added after implementation)

**Goal**: FR-014, FR-015, SC-008, SC-009 | **Independent Test**: send an undecodable balance date, and a view save with one bad field.

- [X] T025 [P] Tests in `Integration/Accounts/AvailableBalanceTests.cs` for contracts/ui.md Balance date: `400`, field named, nothing saved or audited (FR-014, SC-008, SEC-003, SEC-004)
- [X] T026 [P] Tests in `Integration/Preferences/LoanPayoffTimelinePreferenceTests.cs` for contracts/ui.md View save field errors (FR-015, SC-009, SEC-004)
- [X] T027 Treat undecodable `balanceDate` as no date in `Api/Endpoints/AvailableBalanceEndpoints.cs` (FR-014, SEC-001)
- [X] T028 Return field errors from the view save in `Api/Endpoints/LoanPayoffTimelinePreferenceEndpoints.cs` per plan (FR-015, SEC-004)
- [X] T029 Independent security review of the Phase 9 diff; record it in `validation.md` (SEC-001, SEC-003, SEC-004, `clutch-security-review`)
- [X] T030 Run the .NET quality gates (build, all tests, vulnerable packages) and the real-API browser suite; record results in `validation.md` (ENG-001, DOT-001)

**Checkpoint**: T025 and T026 fail before T027 and T028 and pass after.

---

## Dependencies & Execution Order

- Foundational → US1 → US2 → US3 → Completion Gates → Preference Save Errors (T018, T019, T020, T021 in order).
- T006 and T011 need T002. T008 and T005 share a file: write them in order. T012 needs T006. T015 needs T007.

## Parallel Opportunities

- US1: T003, T004, T005; T006 and T007 in parallel after tests.
- US2: T009 with US1 or US3 work. US3: T010, then T011, in parallel with US1 after T002.

## Implementation Strategy

MVP = User Story 1. Deliver stories incrementally; each must pass its own tests before the next starts.
