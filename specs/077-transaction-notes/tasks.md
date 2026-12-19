---

description: "Task list for Transaction Notes"
---

# Tasks: Transaction Notes

**Input**: `specs/077-transaction-notes/` (plan.md, spec.md, data-model.md, contracts/, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.

## Phase 1: Setup

- [X] T001 [P] Radio group primitive tests (roles, keyboard arrows, selected value, disabled) in `src/clutch-web/src/components/ui/radio-group.test.tsx`
- [X] T002 [P] Radio group primitive on `@base-ui/react` following `checkbox.tsx` in `src/clutch-web/src/components/ui/radio-group.tsx`; T001 passes
- [X] T003 Add `src/clutch-web/src/components/ui/radio-group` and `Infrastructure/Persistence/` note paths to the `budget` area of `scripts/affected-tests.json` if not already reached

## Phase 2: Foundational (blocks all stories)

- [X] T004 [P] Parity samples for the FR-007 text rule (trim, 0, 1, 500, 501 chars, spaces only) in `src/clutch-web/src/test/transactionNoteSamples.json`
- [X] T005 [P] Validator tests reading T004 through `ParitySamples.Read` (FR-007) in `tests/Clutch.API.Tests/Unit/Budget/TransactionNoteValidatorTests.cs`
- [X] T006 [P] Entity tests: coverage offered per data-model.md table, null description key offers none (FR-002, FR-002a, FR-003), edit bumps version, coverage fixed (FR-006) in `tests/Clutch.API.Tests/Unit/Budget/TransactionNoteTests.cs`
- [X] T007 [P] Browser validator tests reading T004 (FR-007, SEC-004) in `src/clutch-web/src/features/budget/transactionNoteValidation.test.ts`
- [X] T008 Validator per data-model.md `TransactionNote.Text` in `src/Clutch.API/Domain/Budget/TransactionNoteValidator.cs`; T005 passes
- [X] T009 Entity, coverage enum and coverage-offered rule per data-model.md in `src/Clutch.API/Domain/Budget/TransactionNote.cs`; T006 passes
- [X] T010 Browser twin of the text rule in `src/clutch-web/src/features/budget/transactionNoteValidation.ts`; T007 passes
- [X] T011 SQL Server tests per data-model.md indexes and checks: unique index, check, cascade, notes outliving transactions, in `tests/Clutch.API.Tests/Integration/Budget/TransactionNoteStorageTests.cs`
- [X] T012 DbSet and configuration per data-model.md `TransactionNotes` in `src/Clutch.API/Infrastructure/Persistence/AppDbContext.cs`; T011 passes
- [X] T013 Generate migration `TransactionNotes` in `src/Clutch.API/Infrastructure/Persistence/Migrations/`; T011 passes

**Checkpoint**: build + fast tests pass.

---

## Phase 3: User Story 1 - Explain A Description With A Note (Priority: P1) 🎯 MVP

**Goal**: Add, edit and remove notes on Budget transaction rows, shown on every transaction they cover | **Independent Test**: spec US1 Independent Test (This Description on "SHRI DURGA ENTERPR ALTONA NORTH", This Merchant on "BUNNINGS HOPPERS CROSSING")

### Tests

- [X] T014 [P] [US1] Endpoint tests, every result row of contracts/transaction-notes-api.md (FR-008, FR-009, FR-010, SEC-004), note text not logged (SEC-003), in `tests/Clutch.API.Tests/Integration/Budget/TransactionNoteEndpointTests.cs`
- [X] T015 [P] [US1] Review tests: `notes` and `noteCoverages` per row, spec scenarios 1–3, 7–9 (SC-001, FR-004, FR-005), another user's note on the same key never shows (FR-009), allocation unchanged (FR-011), in `tests/Clutch.API.Tests/Integration/Budget/BudgetReviewTransactionsTests.cs`
- [X] T016 [P] [US1] Note counter has a description in `tests/Clutch.API.Tests/Unit/Telemetry/MetricDescriptionTests.cs`
- [X] T017 [P] [US1] Dialog tests, every rule of contracts/transaction-notes-ui.md dialog (FR-002, FR-002a, FR-003, FR-005b, FR-006, FR-007, FR-008, FR-010, SC-002), in `src/clutch-web/src/features/budget/TransactionNoteDialog.test.tsx`
- [X] T018 [P] [US1] Row tests per contracts/transaction-notes-ui.md list row: note lines, markers, `Add Note` action (FR-001, FR-005, FR-005a, SC-003), in `src/clutch-web/src/features/budget/BudgetTransactionsCard.test.tsx`
- [X] T019 [P] [US1] Browser tests per quickstart.md Expected (mocked API): add, edit, clear, 409 message, note line (FR-001, FR-005a, FR-010), in `src/clutch-web/e2e/budget-review.spec.ts`
- [X] T020 [P] [US1] Add the note line and note dialog states to the Budget transactions list entry of `pinnedLists` in `src/clutch-web/e2e/style-guide.spec.ts` (WEB-001, `clutch-ui-style` §12)

### Implementation

- [X] T021 [US1] Add, edit, remove with owner checks and version check following `MortgageService.cs` (FR-006, FR-009, FR-010) in `src/Clutch.API/Application/Budget/TransactionNoteService.cs`; T014 passes
- [X] T022 [US1] Note save counter split by outcome, with description, no note text in tags (SEC-003) in `src/Clutch.API/Application/Budget/BudgetReviewMetrics.cs`; T016 passes
- [X] T023 [US1] Register `TransactionNoteService` beside `CategoryBudgetService` in `src/Clutch.API/Infrastructure/DependencyInjection.cs`; T014 passes
- [X] T024 [US1] `POST /notes` and `PUT /notes/{noteId}` with small body limit and field-by-field `JsonBody` reading in `src/Clutch.API/Api/Endpoints/BudgetReviewEndpoints.cs`; T014 passes
- [X] T025 [US1] Load notes for listed rows in one query and add `notes` and `noteCoverages` to each item (FR-004, FR-005, FR-011) in `src/Clutch.API/Application/Budget/BudgetReviewService.cs`; T015 passes
- [X] T026 [US1] Note schema and `BudgetTransactionSchema` fields per contracts/transaction-notes-api.md in `src/clutch-web/src/lib/api/schemas.ts`; T017, T018 pass
- [X] T027 [US1] `addNote` and `saveNote` client calls in `src/clutch-web/src/features/budget/api.ts`; T019 passes
- [X] T028 [US1] Note dialog per contracts/transaction-notes-ui.md using `radio-group.tsx` in `src/clutch-web/src/features/budget/TransactionNoteDialog.tsx`; T017, T020 pass
- [X] T029 [US1] Note lines and `Add Note` row action; reload list on save (FR-005b) in `src/clutch-web/src/features/budget/BudgetTransactionsCard.tsx`; T018, T019, T020 pass

**Checkpoint**: story's tests pass; phase gates per test cadence.

---

## Phase 4: Completion Gates

- [X] T030 Independent query review of the notes query in `BudgetReviewService.cs` and `TransactionNoteService.cs`, including the cascade-path decision (DOT-002, `clutch-data-access`)
- [X] T031 Migration review of `*_TransactionNotes.cs` with rollback by generated `Down`, no backfill (OPS-001, `clutch-data-access`)
- [X] T032 Independent security review of the full diff (SEC-001, SEC-003, SEC-004, `clutch-security-review`)
- [X] T033 Validate every UI compliance checklist item in both themes; record each result in `specs/077-transaction-notes/validation.md` (WEB-001, `clutch-ui-style`)
- [X] T034 Confirm the 500 ms save feedback and note counter (Perf & Observability, SC-002); record in `specs/077-transaction-notes/validation.md`
- [X] T035 Run `node scripts/affected-tests.mjs --run` and record results (ENG-001, DOT-001, ARC-001)

---

## Dependencies & Execution Order

- Setup → Foundational → US1 → Completion Gates.
- T028 needs T002 (radio group), T010 (browser validator), T027.
- T021 needs T008, T009, T013. T024 needs T021, T023. T025 needs T013.
- T029 needs T026, T028.

## Parallel Opportunities

- Setup: T001 with Foundational T004–T007.
- Foundational: T004, T005, T006, T007; then T008, T009, T010.
- US1: T014–T020 all in parallel; T026–T027 alongside the server tasks T021–T025.

## Implementation Strategy

MVP = User Story 1, the whole feature. Build domain and storage first, then server endpoints and the review response, then the dialog and row display; each step passes its own tests before the next starts.

## Phase 5: Convergence

- [X] T036 [US1] Show a note's full text (up to 500 characters) in the note dialog in a wrapping, multi-line field in place of the single-line one, tests first in `src/clutch-web/src/features/budget/TransactionNoteDialog.test.tsx` and `src/clutch-web/e2e/budget-review.spec.ts`, then `src/clutch-web/src/features/budget/TransactionNoteDialog.tsx` and `src/clutch-web/src/components/ui/floating-field.tsx` per FR-005a, SC-003 (partial)
