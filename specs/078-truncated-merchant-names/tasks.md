# Tasks: Truncated Merchant Names

**Input**: `specs/078-truncated-merchant-names/` (plan.md, spec.md, quickstart.md)

**Tests**: REQUIRED. Write each test task first and see it fail before the code that follows it.

Paths: `Unit/` and `Integration/` are under `tests/Clutch.API.Tests/`; `Domain/` and `Application/` are under `src/Clutch.API/`.

## Phase 3: User Story 1 - One decision covers a cut-off merchant name (Priority: P1) 🎯 MVP

**Goal**: A decision on one spelling allocates the others | **Independent Test**: categorise one spelling; the other is allocated with no model.

- [X] T001 [P] [US1] Unit tests in `Unit/Categorisation/MerchantSpellingsTests.cs`: FR-001, FR-002, FR-005 and every Edge Case name pair (SC-003); `Related` per plan.md
- [X] T002 [P] [US1] Unit tests in `Unit/Categorisation/EvidenceMatchTests.cs`: evidence and history across spellings and their families, and each merchant confidence (FR-003, FR-004, FR-012)
- [X] T003 [P] [US1] Update `Unit/Categorisation/ConfidenceTests.cs`: a merchant allocation shows its stored value, exact shows 100 (FR-012, SC-005)
- [X] T004 [US1] Integration tests in `Integration/Categorisation/MatchingTests.cs`: US1 scenarios 1-4 (SC-001), audit row confidence, another user's signals ignored (FR-007)
- [X] T005 [P] [US1] Integration tests in `Integration/Categorisation/WorkRecordingTests.cs`: a signal change, and a new or removed name that makes a cut ambiguous, re-evaluates every spelling (FR-005, FR-006)
- [X] T006 [P] [US1] Add a 95% merchant row to `Integration/Budget/BudgetReviewTransactionsTests.cs` (FR-012)
- [X] T007 [US1] Add `Domain/Categorisation/MerchantSpellings.cs` and its minimum length in `Domain/Categorisation/CategorisationSettings.cs`; T001 passes
- [X] T008 [US1] Give `MerchantEvidence` and the decision a confidence (`Domain/Categorisation/CategorisationPipeline.cs`, `Confidence.cs`, `CategorisationSettings.cs`); T003 passes
- [X] T009 [US1] Gather evidence over spellings, reading the user's merchant keys once per run (`Application/Categorisation/EvidenceReader.cs`, `CategorisationRunner.cs`); T002 passes
- [X] T010 [US1] Store merchant confidence and apply a confidence-only difference (`Application/Categorisation/CategorisationRunner.cs`); show it in `Application/Budget/BudgetReviewService.cs`; T004, T006 pass
- [X] T011 [US1] Widen re-evaluation to `Related` names (`Application/Categorisation/EvidenceReader.cs`, `CategorisationWork.cs`); T005 passes

**Checkpoint**: US1 tests pass.

---

## Phase 4: User Story 2 - Existing history is caught up (Priority: P2)

**Goal**: Imported rows are re-evaluated on release | **Independent Test**: unallocated cut spellings are allocated with no user action.

- [X] T012 [US2] Tests in `Integration/Categorisation/ReleaseTests.cs`: US2 scenarios, existing merchant rows get new confidence, manual rows unchanged (FR-006, FR-007, FR-014, SC-002)
- [X] T013 [US2] Raise `version` to 3 in `src/Clutch.API/Domain/Categorisation/MerchantRules.json`; T012 passes

**Checkpoint**: US2 tests pass.

---

## Phase 5: User Story 3 - The model learns from exact-match allocations (Priority: P2)

**Goal**: Exact matches train the model, which allocates from 90% | **Independent Test**: 1 manual and 4 exact rows make a category eligible.

- [X] T014 [P] [US3] Unit tests in `Unit/Categorisation/ModelTrainerTests.cs`: precision scores manual examples only, never trained with the held-out description's exact matches (FR-010)
- [X] T015 [P] [US3] Rewrite the calibration tests in `Unit/Categorisation/MlRuleTests.cs` for a threshold that is always 0.90 (FR-015)
- [X] T016 [P] [US3] Update `Unit/Categorisation/ConfidenceTests.cs`: a model probability of 1 shows 100, lower values round down (FR-013)
- [X] T017 [US3] Tests in `Integration/Categorisation/MlStageTests.cs`: US3 scenarios 1, 2 and 4 (SC-004); exact and merchant stages still use manual signals only (FR-008, FR-009, FR-011)
- [X] T018 [P] [US3] Update the model ceiling in `Integration/Categorisation/ConfidenceStorageTests.cs` to 100 (FR-013, SC-005)
- [X] T019 [US3] Return 0.90 with measured precision in `Domain/Categorisation/ThresholdCalibration.cs`; remove unused constants and null-model paths; T015 passes
- [X] T020 [US3] Remove the model ceiling in `Domain/Categorisation/Confidence.cs`; T016, T018 pass
- [X] T021 [US3] Mark exact-match examples and keep them out of held-out folds (`Application/Categorisation/ICategoryClassifier.cs`, `ModelTrainer.cs`); T014 passes
- [X] T022 [US3] Read exact-match rows for training and eligibility (`Application/Categorisation/CategorisationRunner.cs`); T017 passes
- [X] T023 [US3] Run `Unit/Categorisation/ReferenceHistoryTests.cs` at the fixed threshold (FR-015); if a precision target fails, report the figures to the user and do not change the assertion

**Checkpoint**: US3 tests pass.

---

## Phase 6: Completion Gates

- [X] T024 Independent query review of the changed merchant key, training and eligibility queries (DOT-002, AUD-001, Perf & Observability); record in `validation.md`
- [X] T025 Independent security review of the full diff: owner scoping, no names in logs (SEC-001, SEC-003); record in `validation.md`
- [X] T026 Record the release and rollback steps of plan.md in `validation.md` (OPS-001)
- [X] T027 Run `node scripts/affected-tests.mjs --run` and record results in `validation.md` (ENG-001, DOT-001)

---

## Dependencies & Execution Order

- US1 → US2 → US3 → Completion Gates. T013 needs T007 to T011.
- T016 and T003 share a file, as do T008 and T020: run in order.

## Parallel Opportunities

- US1: T001, T002, T003, T005, T006
- US3: T014, T015, T018

## Implementation Strategy

MVP = User Story 1. Release US1 and US2 together: the version rise is what applies US1 to existing rows.
