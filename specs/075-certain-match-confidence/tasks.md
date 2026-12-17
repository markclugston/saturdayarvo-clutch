---

description: "Task list for 075 Certain Matches And Allocation Confidence"
---

# Tasks: Certain Matches And Allocation Confidence

**Input**: `specs/075-certain-match-confidence/` (plan.md, spec.md, data-model.md, contracts/, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.
- `Unit/` = `tests/Clutch.API.Tests/Unit/Categorisation/`, `Integration/` = `tests/Clutch.API.Tests/Integration/Categorisation/`
  (SQL Server fixture, `Category=SqlServer`), `Domain/`, `Application/`, `Infrastructure/` = under `src/Clutch.API/`,
  `web/` = `src/clutch-web/src/features/budget/`.

---

## Phase 1: Setup

- [ ] T001 Add `Certainty.cs`, `MatchWeighting.cs`, `Confidence.cs`, `CategorisationRelearn.cs`, `RelearnService.cs`, `AllocationConfidence.tsx`, `RelearnControl.tsx` to the categorisation/budget areas in `scripts/affected-tests.json` if not already covered by globs (ENG-001)

---

## Phase 2: Foundational (blocks all stories)

- [ ] T002 [P] Migration test in `tests/Clutch.API.Tests/Integration/Persistence/CertainMatchConfidenceMigrationTests.cs`: Up/Down, check constraints, `Exact`/`Merchant` backfill to 1.0000, `Ml` null, one `All` item and `ScoringPending` per states row per data-model.md (FR-030, OPS-001)
- [ ] T003 [P] Extend `Unit/TransactionAllocationTests.cs`: `TryAllocateAutomatically` stores confidence; manual and Unallocated clear it; confidence-only update +1 version per data-model.md Transactions (FR-023)
- [ ] T004 Add `ConflictAgeMonths`, `MlMatchCategoryWeight`, relearn batch/heartbeat/cancel-poll timings to `Domain/Categorisation/CategorisationSettings.cs`; remove consensus and no-merchant minimum constants (FR-005, FR-006)
- [ ] T005 Add `AutomaticConfidence` and confidence parameter to `Domain/Transactions/Transaction.cs` per data-model.md Transactions (FR-021, FR-023); T003 passes
- [ ] T006 [P] Add `AgeRuleCheckedOn`, `RunIsRelearn`, `RelearnRevision` to `Domain/Categorisation/CategorisationState.cs` per data-model.md CategorisationStates
- [ ] T007 [P] Create `Domain/Categorisation/CategorisationRelearn.cs` per data-model.md CategorisationRelearns, with the state methods refusing disallowed changes (FR-041, FR-045)
- [ ] T008 Map new columns, table and check constraints per data-model.md in `Infrastructure/Persistence/AppDbContext.cs`
- [ ] T009 Generate `Infrastructure/Persistence/Migrations/<timestamp>_CertainMatchConfidence.cs` with Up backfill/release work and Down per data-model.md (FR-030, OPS-001); T002 passes
- [ ] T010 Add `TransactionId` and `Amount` to `LearningSignal` and its projections in `Application/Categorisation/EvidenceReader.cs` per data-model.md Learning signal

**Checkpoint**: build + fast tests pass; migration applies and rolls back.

---

## Phase 3: User Story 1 - Steps 1 And 2 Allocate Only When There Is One Option (Priority: P1) 🎯 MVP

**Goal**: Steps 1 and 2 allocate only a certain key and pass every other transaction to step 3 | **Independent Test**: NETFLIX.COM with one older Subscriptions signal is not allocated by step 1 or 2 and reaches step 3.

- [ ] T011 [P] [US1] Unit tests in `Unit/CertaintyTests.cs`: US1 scenarios 1–3, 5, 8–12, one signal, direction, equal-date tie, conflict within 13 months, old-only conflict (FR-001, FR-002, FR-005, FR-006, FR-008, SC-001)
- [ ] T012 [P] [US1] Replace consensus cases in `Unit/MatchingTests.cs` with pipeline tests: step 2 tried after uncertain step 1, uncertain key passes to step 3, nearest family set only (FR-002, FR-003, FR-004)
- [ ] T013 [P] [US1] Integration tests in `Integration/MatchingTests.cs`: US1 scenarios 4–7 and 13, certain-to-not-certain returns step 1/2 rows to Unallocated with `ScoringPending`, manual kept (FR-001–FR-004, FR-008)
- [ ] T014 [P] [US1] Integration tests in `Integration/AgeRuleTests.cs`: daily check records `Keys` items only for keys whose signals crossed 13 months, sets `AgeRuleCheckedOn`, key becomes certain without user action (FR-007)
- [ ] T015 [P] [US1] Update `Unit/ReferenceHistoryTests.cs`: zero step 1/2 allocations on uncertain keys, ≥99.5% step 1/2 precision (SC-001, SC-002)
- [ ] T016 [US1] Create `Domain/Categorisation/Certainty.cs` per plan.md Design Certainty and delete `Domain/Categorisation/Consensus.cs` (FR-001, FR-002, FR-005, FR-006, FR-008); T011 passes
- [ ] T017 [US1] Drop `AmbiguousKey` and pass uncertain transactions on in `Domain/Categorisation/CategorisationPipeline.cs` (FR-003, FR-004); T012 passes
- [ ] T018 [US1] Use `Certainty` and the evaluation date in `Application/Categorisation/CategorisationRunner.cs`; return uncertain step 1/2 rows to Unallocated with reason `not certain` and set `ScoringPending` (FR-003); T013 passes
- [ ] T019 [US1] Add the age rule check to the poll in `Infrastructure/Categorisation/CategorisationWorker.cs` per plan.md Design Age rule (FR-007); T014 passes
- [ ] T020 [P] [US1] Integration test in `Integration/CorrectionTests.cs` (or sibling audit test): evidence text, set-aside suffix, `not certain`, and ` Confidence {percent}%.` on step 1–3 entries but not on return to Unallocated, per contracts/audit.md (FR-023, AUD-001)
- [ ] T021 [US1] Update step 1/2 and re-evaluation evidence text in `Application/Categorisation/CategorisationAuditWriter.cs` per contracts/audit.md; T020 passes
- [ ] T022 [P] [US1] Add `not_certain_*` reasons and `age_rule` trigger to `tests/Clutch.API.Tests/Unit/Telemetry/MetricDescriptionTests.cs` per contracts/metrics.md
- [ ] T023 [US1] Update tags and descriptions in `Application/Categorisation/CategorisationMetrics.cs` per contracts/metrics.md, meter version 1.1.0; T022 passes

**Checkpoint**: US1 tests pass; `Unit.Categorisation` and `Integration.Categorisation` filters green.

---

## Phase 4: User Story 2 - ML Learns From Description, Date, Amount And The Match's History (Priority: P1)

**Goal**: Step 3 scores with date patterns and the match's history, weights the user's categories and calibrates without leakage | **Independent Test**: TRANSFER TO JOHN SMITH $2,000 on the 1st goes to Rent by step 3 with confidence; $500 on the 20th stays Unallocated if not confident.

- [ ] T024 [P] [US2] Unit tests in `Unit/MatchWeightingTests.cs`: match categories weighted by `MlMatchCategoryWeight`, renormalised over eligible categories, outside category wins only when still highest (FR-010, US2 scenario 5)
- [ ] T025 [P] [US2] Extend `Unit/MlNetCategoryClassifierTests.cs`: date tokens, `h:`/`ha:`/`hd:` history tokens, no-match scoring, `FeatureVersion` 2 per plan.md Design Step 3 features (FR-010, FR-011)
- [ ] T026 [P] [US2] Extend `Unit/MlRuleTests.cs`: leave-one-out history in training and cross-check folds, weighting applied in calibration, 074 activation minimums unchanged (FR-012, FR-013)
- [ ] T027 [P] [US2] Add a date/amount-split reference history to `Unit/ReferenceHistoryTests.cs`: ≥80% allocated at ≥95% precision; 074 step 3 target still met (SC-002, SC-003)
- [ ] T028 [P] [US2] Integration tests in `Integration/MlStageTests.cs`: US2 scenarios 1–4, uncertain key allocated by step 3, below threshold stays Unallocated, stored confidence is weighted probability, kept `Ml` row rescored gets a confidence-only update (+1 version, no audit row, `ViewChangesPending`), null-confidence `Ml` row gets one (FR-003, FR-010–FR-012, FR-021–FR-023, US3 scenario 6)
- [ ] T029 [US2] Create `Domain/Categorisation/MatchWeighting.cs` per plan.md Design Match weighting (FR-010); T024 passes
- [ ] T030 [US2] Add `TransactionDate` and `History` to `CategoryFeatures` in `Application/Categorisation/ICategoryClassifier.cs` (FR-010, FR-011)
- [ ] T031 [US2] Add date and history tokens and `FeatureVersion` 2 in `Infrastructure/Categorisation/MlNetCategoryClassifier.cs` (FR-010, FR-011); T025 passes
- [ ] T032 [US2] Build the match per row (description key plus nearest family set, same direction) in `Application/Categorisation/EvidenceReader.cs` (FR-008, FR-010)
- [ ] T033 [US2] Build leave-one-out history and apply weighting in calibration in `Application/Categorisation/ModelTrainer.cs` (FR-012, FR-013); T026 passes
- [ ] T034 [US2] Weight before `MlRetention.Decide`, store confidence, and add the confidence-only update in `Application/Categorisation/CategorisationRunner.cs` per plan.md Design Confidence storage (FR-010, FR-021, FR-023); T028 passes
- [ ] T035 [US2] Add ML evidence confidence to `Application/Categorisation/CategorisationAuditWriter.cs` per contracts/audit.md and `confidence` change tag to `CategorisationMetrics.cs` (FR-023)

**Checkpoint**: US2 tests pass; reference histories meet SC-002 and SC-003.

---

## Phase 5: User Story 3 - See How Each Transaction Was Allocated (Priority: P1)

**Goal**: The Budget transactions list shows 100%, the step 3 percentage or the manual icon for every allocated transaction | **Independent Test**: One transaction of each kind shows "100%", a lower percentage, the manual icon with its explanation, and nothing.

- [ ] T036 [P] [US3] Unit tests in `Unit/ConfidenceTests.cs`: rounding down, 0.934 → 93, 0.996 → 99, `Ml` capped at 99, `Exact`/`Merchant` 100 (FR-021)
- [ ] T037 [P] [US3] Integration tests in `tests/Clutch.API.Tests/Integration/Budget/BudgetReviewTransactionsTests.cs`: `allocation` and `confidencePercent` per contracts/api.md for each kind, owner-only (FR-020, FR-021, SC-004)
- [ ] T038 [P] [US3] Component tests in `web/BudgetTransactionsCard.test.tsx`: Confidence column after Category, each cell kind, manual icon tooltip, `aria-label`, focusable, no "Manual" text, updates on refetch per contracts/ui.md (FR-020, FR-022, FR-024, SC-004)
- [ ] T039 [US3] Create `Domain/Categorisation/Confidence.cs` percent rounding (FR-021); T036 passes
- [ ] T040 [US3] Add `Allocation` and `ConfidencePercent` to items in `Application/Budget/BudgetReviewService.cs` per contracts/api.md (FR-020, FR-021); T037 passes
- [ ] T041 [US3] Require `allocation` and `confidencePercent` in the item schema in `web/api.ts` and update `web/testSupport.ts` fixtures
- [ ] T042 [US3] Create `web/AllocationConfidence.tsx` per contracts/ui.md Confidence column, using `tooltip.tsx` like `InfoTip.tsx` (FR-020, FR-024)
- [ ] T043 [US3] Add the Confidence column to `web/BudgetTransactionsCard.tsx` per contracts/ui.md (FR-020, FR-022); T038 passes

**Checkpoint**: US3 tests pass; `npm --prefix src/clutch-web test -- src/features/budget` green.

---

## Phase 6: User Story 4 - Relearn And Reallocate On Demand (Priority: P2)

**Goal**: A Relearn button runs a cancellable full relearn with live progress on every open Budget page | **Independent Test**: Press Relearn, watch phases and counts; restart and cancel mid-reallocation, see "Cancelling" until the batch ends and earlier batches kept.

- [ ] T044 [P] [US4] Unit tests in `Unit/CategorisationRelearnTests.cs`: every allowed and refused state change, phase reset of `Done`, single end outcome per data-model.md CategorisationRelearns (FR-041, FR-045)
- [ ] T045 [P] [US4] Integration tests in `Integration/RelearnTests.cs`: start, one run per user, retrain regardless of revision, ML-inactive skip, every non-manual row re-evaluated, no manual change, audit trigger text (FR-041, FR-042, FR-050, SC-006)
- [ ] T046 [P] [US4] Integration tests in `Integration/RelearnCancelTests.cs`: cancel while waiting, training (previous model kept), checking, mid-batch (batch completes, rest unchanged), double cancel; restart marks `Failed`, no resume; heartbeat at least every 5 s in each phase (FR-045, FR-046, FR-049, SC-007, SC-008)
- [ ] T047 [P] [US4] Integration tests in `Integration/RelearnTests.cs`: waits behind an overdue ML run, stops a non-overdue run, other work waits behind it, manual allocation saves and wins during it, skipped batches counted (FR-048, FR-047)
- [ ] T048 [P] [US4] Integration tests in `Integration/BudgetEventsTests.cs` and new `tests/Clutch.API.Tests/Integration/Budget/RelearnEndpointTests.cs`: GET/POST/cancel codes, CSRF, owner-only, 409, `relearn` event on connect and rise (FR-044, FR-050, SEC-001)
- [ ] T049 [P] [US4] Add `clutch.categorisation.relearns` and `relearn` trigger to `tests/Clutch.API.Tests/Unit/Telemetry/MetricDescriptionTests.cs` per contracts/metrics.md
- [ ] T050 [US4] Complete `Domain/Categorisation/CategorisationRelearn.cs` state methods (FR-041, FR-045); T044 passes
- [ ] T051 [US4] Create `Application/Categorisation/RelearnService.cs`: status, start, cancel per plan.md Design Full relearn and contracts/api.md (FR-041, FR-045, FR-050)
- [ ] T052 [US4] Run the three phases, heartbeat, safe-point cancel and end in `Application/Categorisation/CategorisationRunner.cs` per plan.md Design Full relearn (FR-041–FR-043, FR-046, FR-047, SC-008); T045, T046 pass
- [ ] T053 [US4] Start waiting relearns, protect `RunIsRelearn` leases and fail orphaned rows in `Infrastructure/Categorisation/CategorisationWorker.cs` (FR-048, FR-049); T047 passes
- [ ] T054 [US4] Add relearn trigger text to `Application/Categorisation/CategorisationAuditWriter.cs` and relearns instrument to `CategorisationMetrics.cs`, with redacted start/phase/cancel/end logs (FR-050, OPS-001, SEC-003); T049 passes
- [ ] T055 [US4] Read `RelearnRevision` and send `relearn` in `Application/Budget/BudgetEventsHub.cs`; update `Unit/BudgetEventsHubTests.cs` (FR-044)
- [ ] T056 [US4] Map the three relearn endpoints and event in `Api/Endpoints/BudgetReviewEndpoints.cs` per contracts/api.md (FR-041, FR-045, FR-050); T048 passes
- [ ] T057 [P] [US4] Component tests in `web/RelearnControl.test.tsx` and `web/BudgetPage.test.tsx`: placement after `MonthSelector`, button accessible name per contracts/ui.md, each status, Cancel hidden while cancelling, refetch on `relearn` event and mount, end toast only when seen in progress, POST error toast (FR-040–FR-045, FR-047)
- [ ] T058 [US4] Add relearn status query, start and cancel mutations to `web/api.ts` per contracts/api.md
- [ ] T059 [US4] Handle the `relearn` event in `web/useCategorisationEvents.ts` (FR-044, SC-008)
- [ ] T060 [US4] Create `web/RelearnControl.tsx` per contracts/ui.md Relearn control (FR-040, FR-043, FR-045, FR-047)
- [ ] T061 [US4] Render `RelearnControl` after `MonthSelector` in `web/BudgetPage.tsx` (FR-040); T057 passes

**Checkpoint**: US4 tests pass, including every cancellation case.

---

## Phase 7: Release

- [ ] T062 Integration test in `Integration/ReleaseTests.cs`: after migration, uncertain step 1/2 rows decided again and `Ml` rows rescored with confidence within 2 minutes, manual unchanged (FR-030, SC-005)

---

## Phase 8: Completion Gates

- [ ] T063 Browser test in `src/clutch-web/e2e/budget-review.spec.ts`: 100% and manual icon, Relearn phases, second tab progress, completion and cancel toasts (WEB-001, US3, US4)
- [ ] T064 Add the Confidence column and relearn indicator states to `src/clutch-web/e2e/style-guide.spec.ts` (WEB-001, `clutch-ui-style` §12)
- [ ] T065 Independent query review of the age-rule poll, phase 2 read, confidence-only update, relearn status read and migration (DOT-002, `clutch-data-access`)
- [ ] T066 Migration review with backfill and rollback plan, and audit append-only check (OPS-001, AUD-001, `clutch-data-access`)
- [ ] T067 Independent security review of the full diff, incl. owner scoping, CSRF on relearn POSTs, event payload and log redaction (SEC-001, SEC-003, `clutch-security-review`)
- [ ] T068 Validate every UI compliance checklist item in both themes; record each result in `specs/075-certain-match-confidence/validation.md` (WEB-001, `clutch-ui-style`)
- [ ] T069 Confirm layering matches plan.md Project Structure and the 500 ms Relearn feedback and 5 s progress (ARC-001, Perf & Observability, SC-008)
- [ ] T070 Run `node scripts/affected-tests.mjs --run` and record results (ENG-001, DOT-001)

---

## Dependencies & Execution Order

- Setup → Foundational → US1 → US2 → US3 → US4 → Release → Completion Gates. US2 needs US1's pipeline pass-on; US3 needs T034's stored confidence; US4 needs US1–US2 runner changes.
- T005 and T006–T007 before T008; T008 before T009.
- T018, T034, T052 edit `CategorisationRunner.cs` in sequence; T019 and T053 edit `CategorisationWorker.cs` in sequence.
- T021, T035, T054 edit `CategorisationAuditWriter.cs` in sequence; T023, T035, T054 edit `CategorisationMetrics.cs` in sequence.
- T010 and T032 edit `EvidenceReader.cs` in sequence; T041 and T058 edit `api.ts` in sequence; T007 before T050.

## Parallel Opportunities

- Foundational: T002, T003, T006, T007
- US1: T011–T015, T020, T022
- US2: T024–T028
- US3: T036–T038
- US4: T044–T049, T057

## Implementation Strategy

MVP = User Story 1. Deliver stories incrementally; each must pass its own tests before the next starts.
