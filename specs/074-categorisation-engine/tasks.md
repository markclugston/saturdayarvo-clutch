---

description: "Task list for 074 Intelligent Transaction Categorisation Engine"
---

# Tasks: Intelligent Transaction Categorisation Engine

**Input**: `specs/074-categorisation-engine/` (plan.md, spec.md, data-model.md, research.md, contracts/, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.
- `Unit/` = `tests/Clutch.API.Tests/Unit/Categorisation/`, `Integration/` = `tests/Clutch.API.Tests/Integration/Categorisation/`
  (SQL Server fixture, `Category=SqlServer`), `Domain/`, `Application/`, `Infrastructure/` = under `src/Clutch.API/`.
- Worker registration follows its sibling `ImportReviewCleanupService` in `Infrastructure/DependencyInjection.cs`
  (plan names `Program.cs`; the sibling is registered in `DependencyInjection.cs`).

---

## Phase 1: Setup

- [X] T001 Add pinned `Microsoft.ML` package to `src/Clutch.API/Clutch.API.csproj`; dependency review noted for T078 (SEC-001)
- [X] T002 [P] Add a `categorisation` area (Domain/Application/Infrastructure `Categorisation/` paths, dotnet `Categorisation`, budget spec) to `scripts/affected-tests.json` (ENG-001)

---

## Phase 2: Foundational (blocks all stories)

- [X] T003 [P] Unit tests in `Unit/TransactionAllocationTests.cs`: `AllocateManually`, `TryAllocateAutomatically` refuses manual, Unallocated clears source/stage, version +1, same-category automatic→manual changes (FR-002, FR-041, FR-045, FR-080)
- [X] T004 [P] Migration test in `tests/Clutch.API.Tests/Integration/Persistence/CategorisationEngineMigrationTests.cs`: Up/Down, check constraints incl. source needs category, `Manual` + `All` + states-row backfill per data-model.md (FR-065, OPS-001)
- [X] T005 Create `Domain/Categorisation/CategorisationSettings.cs` with the spec Assumptions constants (consensus window, ML thresholds, minimums, half-life, quiet period, overdue count, batch size)
- [X] T006 Extend `Domain/Transactions/Transaction.cs` per data-model.md Transactions: columns, `AllocateManually`, `TryAllocateAutomatically`, `SetKeys` (FR-002, FR-041, FR-080)
- [X] T007 [P] Create `CategorisationState.cs`, `CategorisationWorkItem.cs`, `CategorisationModel.cs` in `Domain/Categorisation/` per data-model.md (FR-063)
- [X] T008 Map new columns, tables, check constraints and indexes per data-model.md in `Infrastructure/Persistence/AppDbContext.cs`
- [X] T009 Generate `Infrastructure/Persistence/Migrations/<timestamp>_CategorisationEngine.cs` with the Up backfill and Down per data-model.md (FR-065, OPS-001); T004 passes
- [X] T010 Replace 071 `Allocate` with `AllocateManually` in `Application/Budget/AllocationService.cs`; update `tests/Clutch.API.Tests/Integration/Budget/AllocationTests.cs` for source and decision time (FR-041)
- [X] T011 [P] Integration test in `Integration/WorkRecordingTests.cs`: manual allocate (single and bulk) adds `Keys` work, bumps `SignalsRevision` and `ManualActionsRevision` once, sets `LastSignalChangeAtUtc`, same `SaveChanges` (FR-043, FR-055)
- [X] T012 Create `Application/Categorisation/CategorisationWork.cs` (records work items and signals revision) and call it from `AllocationService.AllocateAsync` (FR-003, FR-043); T011 passes
- [X] T013 [P] Integration test in `Integration/RunLeaseTests.cs`: one run per user across two runners, expired lease taken, poll never replaces a live run without newer work (R4), users never wait on each other's lease (FR-054)
- [X] T014 Implement the lease per research.md R2 and R4 (take, renew, commit-only-if-own, `RunWorkItemId`) in `Application/Categorisation/CategorisationRunner.cs` (FR-054); T013 passes

**Checkpoint**: build + fast tests pass; migration applies and rolls back.

---

## Phase 3: User Story 1 - Identical Transactions Follow A Manual Categorisation (Priority: P1) 🎯 MVP

**Goal**: One manual allocation categorises every other transaction with the same description key | **Independent Test**: Allocate one of three "SNAP FITNESS"; the other two show under Fitness > Gym and every month's totals move.

- [X] T015 [P] [US1] Unit tests in `Unit/DescriptionKeyTests.cs`: case (non-ASCII matches `NameKey`), leading/trailing/repeated spaces ignored, every other character significant (FR-010)
- [X] T016 [P] [US1] Unit tests in `Unit/ConsensusTests.cs`: Terms consensus rule, order by decision then transaction date, one-signal evidence, ambiguous mixes, no-merchant minimum of 3 (FR-011, FR-013, FR-041)
- [X] T017 [P] [US1] Unit tests in `Unit/CategorisationPipelineTests.cs`: stage order, first result decides, ambiguous key stops, too-few signals pass on (FR-001, FR-012, FR-038)
- [X] T018 [P] [US1] Integration tests in `Integration/ExactMatchingTests.cs`: US1 scenarios 1–4, direction, owner isolation, manual kept, totals, 1,000 rows in 2 s, a `Keys` item with null merchant key touches only its description key's rows per data-model.md (FR-002, FR-004, FR-005, FR-006, FR-053, SC-005)
- [X] T019 [P] [US1] Integration test in `Integration/AutoCategoriseAuditTests.cs`: one `TransactionAutoCategorise` row per change in the batch's `SaveChanges`, text per contracts/audit.md (FR-081, SC-011, AUD-001)
- [X] T020 [P] [US1] Add contracts/metrics.md instruments to `tests/Clutch.API.Tests/Unit/Telemetry/MetricDescriptionTests.cs` (FR-082, FR-087)
- [X] T021 [P] [US1] Component tests in `src/clutch-web/src/features/budget/BudgetPage.test.tsx` per contracts/ui.md: refetch, baseline refetches once, held in selection, drop keeps data, no marker (FR-070, FR-071)
- [X] T022 [P] [US1] Integration tests in `Integration/BudgetEventsTests.cs` per contracts/ui.md: auth, owner-only, first event, `Last-Event-ID` (malformed ignored), keep-alive, 429, two instances (FR-066, FR-071, SEC-001)
- [X] T084 [P] [US1] Extend `Integration/RunLeaseTests.cs`: newer run replaces older at batch commit, a stopped run's saved changes pushed by its replacement, `Keys` results pushed before the run's stage 3 or `Account`/`All` items (FR-054, FR-071, SC-005)
- [X] T036 [P] [US1] Unit tests in `Unit/MerchantKeyTests.cs`: every row of the FR-020 table, transfer payee kept in full, generic and short keys are no merchant (FR-020)
- [X] T040 [P] [US1] Create `Domain/Categorisation/MerchantRules.json` and `AustralianPlaceNames.txt` as embedded resources per data-model.md (FR-020, FR-023)
- [X] T023 [P] [US1] Implement `Domain/Categorisation/DescriptionKey.cs`: case via `Domain/Shared/NameKey.For`, then trim and collapse spaces (FR-010); T015 passes
- [X] T041 [US1] Implement `Domain/Categorisation/MerchantKey.cs` normaliser per FR-020, needed by FR-013 in stage 1; T036 passes
- [X] T024 [P] [US1] Implement `Domain/Categorisation/Consensus.cs` (FR-011, FR-013); T016 passes
- [X] T025 [US1] Implement stage 1 and abstention in `Domain/Categorisation/CategorisationPipeline.cs` with stage hooks for 2 and 3 (FR-001, FR-012, FR-038); T017 passes
- [X] T026 [US1] Set `DescriptionKey` at the only create site, `Transaction.TryCreate` in `Application/Imports/ConfirmImportService.cs` (FR-010)
- [X] T043 [US1] Set `MerchantKey` and `MerchantRulesVersion` on create in `ConfirmImportService.cs` (FR-020)
- [X] T027 [US1] Implement `Application/Categorisation/EvidenceReader.cs`: learning signals by key and direction, owner-scoped, current state only (FR-005, FR-006, FR-040, FR-042, SEC-001)
- [X] T028 [P] [US1] Implement `Application/Categorisation/CategorisationAuditWriter.cs` per contracts/audit.md `TransactionAutoCategorise` (FR-081)
- [X] T029 [P] [US1] Create `Application/Categorisation/CategorisationMetrics.cs` per contracts/metrics.md; add meter to `Application/TelemetryMeters.cs` (FR-082, FR-084, FR-085, FR-086, FR-087)
- [X] T030 [US1] Runner batches in `CategorisationRunner.cs`: `Keys` first (each takes Unallocated and Automatic rows sharing its description or merchant key and direction) then resume points (R4), 500 newest first, conditional updates on version and non-manual, audit, lease renew and `ViewChangesPending` in one transaction; record `changes`, `abstentions`, `batches.failed` per contracts/metrics.md (FR-002, FR-043, FR-050, FR-053, FR-062, FR-082)
- [X] T031 [US1] Bump `ViewRevision` per data-model.md `ViewRevision` (incl. stopped after `Keys` for lack of a slot, or after stage 2, then setting `ScoringPending` if ML is active) and raise the in-process revision event the T033 hub forwards, in `CategorisationRunner.cs` (FR-035, FR-039, FR-071); T084 passes
- [X] T032 [US1] Create `Infrastructure/Categorisation/CategorisationSignal.cs`, `CategorisationWorker.cs` (R4 signal + poll, slot limit per plan.md; `Keys` never waits); record `pending_users` per contracts/metrics.md; register in `DependencyInjection.cs` (FR-003, FR-060, FR-066, FR-082)
- [X] T033 [US1] Create `Application/Budget/BudgetEventsHub.cs` (stream and poll metrics) and the events endpoint in `Api/Endpoints/BudgetReviewEndpoints.cs` per research R5 (FR-061, FR-066, FR-071); T022 passes
- [X] T034 [US1] Create `src/clutch-web/src/features/budget/useCategorisationEvents.ts`; refetch in `api.ts`, selection from `BudgetPage.tsx`/`CategoryDetail.tsx` per contracts/ui.md (FR-071); T021 passes
- [X] T035 [US1] Add e2e in `src/clutch-web/e2e/budget-review.spec.ts`: allocate one of three identical, others appear; automatic change shows while open without reload (FR-070, FR-071, WEB-001)

**Checkpoint**: T015–T022, T036, T084 and T035 pass; exact matching works end to end.

---

## Phase 4: User Story 2 - Merchant Variants Follow The Merchant's History (Priority: P1)

**Goal**: Variants of one merchant share evidence | **Independent Test**: Allocate "WOOLWORTHS ALTONA" and "WOOLWORTHS NEWPORT" to Groceries; "WOOLWORTHS ONLINE 1234" shows under Groceries.

- [X] T037 [P] [US2] Extend `Unit/ConsensusTests.cs` and `Unit/CategorisationPipelineTests.cs`: merchant minimum of 2 signals from 2 description keys, ambiguous merchant stops, two no-merchant descriptions never share merchant evidence (FR-012, FR-021, FR-022)
- [X] T038 [P] [US2] Integration tests in `Integration/MerchantMatchingTests.cs`: US2 scenarios 1–5 and audit evidence text (FR-021, FR-022, FR-081)
- [X] T039 [P] [US2] Integration test in `Integration/RulesVersionTests.cs`: raising the rule version recomputes keys and re-evaluates every merchant-matched row (FR-023)
- [X] T042 [US2] Add stage 2 to `CategorisationPipeline.cs` and merchant evidence to `EvidenceReader.cs` (FR-021, FR-022, FR-038); T037 passes
- [X] T044 [US2] Implement `Infrastructure/Categorisation/CategorisationBackfill.cs` key and rule-version refresh, adding `All` work on version change (FR-023); T039 passes

**Checkpoint**: T037–T039 pass.

---

## Phase 5: User Story 3 - Correct An Automatic Categorisation (Priority: P1)

**Goal**: Corrections are learned and revise dependent automatic categorisations | **Independent Test**: Change one of five auto-Fuel "SHELL COLES EXPRESS" to Vehicle Maintenance; the other four return to Unallocated.

- [X] T045 [P] [US3] Integration tests in `Integration/CorrectionTests.cs`: US3 scenarios 1–5, every stage's rows sharing a key re-run the full pipeline, deferred-stage-3 outcome (FR-039, FR-042, FR-043, FR-044, FR-045, SC-009)
- [X] T046 [P] [US3] Integration test in `Integration/CorrectionAuditTests.cs`: `TransactionAllocateCorrection` replaces `TransactionAllocate` for automatic rows; corrections metric (FR-044, AUD-001)
- [X] T047 [P] [US3] Integration tests in `Integration/CategoryLifecycleTests.cs`: category delete (formerly manual rows, subcategories included, re-categorised; a delete while an engine batch assigns into the subtree succeeds and that row ends Unallocated, per data-model.md; a delete that deadlocks with a batch holding subtree rows succeeds and the batch is retried, per plan.md write order), rename and other-owner category per spec Edge Cases (FR-045, FR-051, FR-052)
- [X] T048 [P] [US3] Integration tests in `Integration/DeleteSignalTests.cs`: transaction and account delete remove signals, re-evaluate dependants, bump `SignalsRevision` and set `LastSignalChangeAtUtc` only (FR-034, FR-042, FR-055)
- [X] T049 [US3] Write correction audit and metric for automatic→manual changes in `AllocationService.cs` per contracts/audit.md (FR-044); T046 passes
- [X] T050 [US3] Runner: stage 1–2 evidence or an ambiguous key replaces an `Ml` row from `Keys` work at once, and the deferred-stage-3 outcome (FR-039, FR-043, FR-045); T045 passes
- [X] T051 [US3] Update the subtree's nodes, then clear source and stage across it, per data-model.md `AllocationSource`, and record work on delete in `Application/Categories/CategoryNodeService.cs`; refuse deleted or foreign categories at apply in `CategorisationRunner.cs` (FR-051, FR-052); T047 passes
- [X] T052 [US3] Record work on delete in `Application/Transactions/TransactionService.cs` and `Application/Accounts/AccountService.cs`, per data-model.md `CategorisationStates` (FR-042); T048 passes

**Checkpoint**: T045–T048 pass.

---

## Phase 6: User Story 4 - Machine Learning Categorises The Rest (Priority: P2)

**Goal**: A calibrated per-user model categorises what stages 1–2 cannot | **Independent Test**: With 40 signals over 3 categories, 30 s after the last, "ANYTIME FITNESS NEWPORT" shows under Fitness > Gym.

- [X] T053 [P] [US4] Unit tests in `Unit/MlActivationTests.cs`: 20 signals, 2 categories with 5, eligible categories per direction, none eligible → Unallocated (FR-006, FR-030, research R6)
- [X] T054 [P] [US4] Unit tests in `Unit/ThresholdCalibrationTests.cs`: lowest 0.90–0.99 reaching 97%, ≥ 20 predictions, none → unusable, eligibility per R6 (FR-033)
- [X] T055 [P] [US4] Unit tests in `Unit/MlRetentionTests.cs` (FR-036 keep/change/unallocate, eligibility per R6) and `Unit/TrainingWeightTests.cs` (FR-037)
- [X] T056 [P] [US4] Unit tests in `Unit/Stage3ScheduleTests.cs`: US4 scenarios 3, 6, 7; quiet period, overdue at 4 actions, bulk counts once, rule after overdue, stopped run keeps count, `ScoringPending`, due when ML is inactive but ML rows remain (FR-030, FR-034, FR-035, FR-039, FR-055, FR-056)
- [X] T057 [P] [US4] Unit tests in `Unit/MlNetCategoryClassifierTests.cs`: features per FR-032 only, examples weighted by `TrainingWeight`, exact node predicted, no parent fallback, deterministic training (FR-031, FR-032, FR-037)
- [X] T058 [P] [US4] Integration tests in `Integration/MlStageTests.cs`: US4 scenarios 1, 2, 4, 5; stage 3 scope per R4; incoming stays Unallocated; calibration failure/deactivation re-run stages 1–2; an `Ml` row kept by retention (0.70 to below the threshold) stays after a scoring-only run (FR-006, FR-033, FR-035, FR-036, FR-038)
- [X] T059 [P] [US4] Integration tests in `Integration/OverdueRunTests.cs` on a read-committed-snapshot database: overdue run completes, newer runs wait, training past 2 min keeps the lease (R2), manual save still fast and wins (FR-050, FR-054, FR-055, FR-056)
- [X] T060 [P] [US4] Integration test in `Integration/ModelStorageTests.cs`: format mismatch (incl. a merchant rule-version change) or corrupt model discarded, `MlSignalsRevision` reset, retrained; failed training keeps model (FR-064)
- [X] T061 [P] [US4] Implement `MlActivation.cs`, `ThresholdCalibration.cs`, `MlRetention.cs`, `TrainingWeight.cs` in `Domain/Categorisation/`; T053–T055 pass
- [X] T062 [P] [US4] Implement `Domain/Categorisation/Stage3Schedule.cs` from `CategorisationStates` fields incl. `ScoringPending` (FR-034, FR-035, FR-039, FR-055, FR-056); T056 passes
- [X] T063 [US4] Create `Application/Categorisation/ICategoryClassifier.cs` and `Infrastructure/Categorisation/MlNetCategoryClassifier.cs` (LbfgsMaximumEntropy, 5-fold, example weight column from `TrainingWeight`) (FR-031, FR-032, FR-033, FR-037); T057 passes
- [X] T064 [US4] Stage 3 in pipeline and runner: scope per R4, retrain on revision change, R6 scoring, model per R3, retention, ML audit, `training.duration` metric, `ViewRevision` bump per `ViewChangesPending`, clear `ScoringPending`; on ML inactive or failed calibration delete the model and re-run ML rows through stages 1–2 (FR-030, FR-033, FR-035, FR-036, FR-071, FR-081); T058, T060 pass
- [X] T065 [US4] Worker schedules stage 3 and overdue runs (scope per R4) from `Stage3Schedule`; lease `RunIsOverdue` makes newer runs wait; `RunIncludesStage3` replacement per R4; one training per instance, lease renewed while training or waiting (R2) (FR-054, FR-055, FR-056); T059 passes
- [X] T066 [US4] Create synthetic Australian reference history and chronological replay test in `Unit/ReferenceHistoryTests.cs` (SC-001, SC-003, SC-004)

**Checkpoint**: T053–T060 and T066 pass.

---

## Phase 7: User Story 5 - Large Histories And Imports Categorise In The Background (Priority: P2)

**Goal**: Imports and backfills are evaluated in the background without slowing the user | **Independent Test**: Import a file and keep using the Budget page; every action responds normally and all rows are evaluated.

- [X] T067 [P] [US5] Integration tests in `Integration/ImportCategorisationTests.cs`: confirmed import adds `Account` work and is evaluated, scored by current model without retrain (FR-035, FR-060)
- [X] T068 [P] [US5] Integration tests in `Integration/RunResilienceTests.cs` on a read-committed-snapshot database: interrupt at every batch, resume from stored state, replacing run continues `All` from its resume point with `Keys` first (R4), bulk manual allocation overlapping a batch completes without deadlock and wins, allocation POST and Budget review GET complete without waiting while a test hook holds a batch transaction or stage 3 training open (FR-061), failed batch ends the run and 3 `retry` runs follow then skip, stage 3 scoring or training failure retried then skipped with `Account`/`All` items still run (data-model `Stage3FailedAttempts`), a second worker's poll neither runs it early nor resets the count (FR-050, FR-060, FR-062, FR-063, FR-064, SC-010)
- [X] T069 [P] [US5] Integration test in `Integration/RunMetricsTests.cs`: runs and failures counted once, each retry a new `retry` run, stopped separate, `changes`, `abstentions`, `training.duration`, `batches.failed` and `pending_users` recorded with only their contract tags, no user tags, no financial data in logs (FR-082, FR-083, FR-084, FR-085, FR-086, FR-087, SC-012)
- [X] T070 [P] [US5] Integration test in `Integration/ReleaseBackfillTests.cs`: decision times from matching `TransactionAllocate` text per research.md R1, else release time; users run only once filled (FR-065)
- [X] T071 [P] [US5] Integration tests in `Integration/ScaleOutTests.cs` on a read-committed-snapshot database: two workers on one database; work, ML due time and expired lease picked up by the other; `Keys` work starts while every slot is busy; stage 3 runs within 2 min while an `All` run is in progress (R4) (SC-006, FR-043, FR-063, FR-066, SC-010)
- [X] T073 [US5] Record `Account` work and set `ScoringPending` per data-model.md on confirm in `Application/Imports/ConfirmImportService.cs` (FR-035); T067 passes
- [X] T074 [US5] Failed batch ends the run; stored retry state and `retry` runs per plan.md Execution model, stage 3 retry and skip per data-model `Stage3FailedAttempts` (with `Stage3Schedule.cs`), skip and log, and resume from work items in `CategorisationRunner.cs` and `CategorisationWorker.cs` (FR-062, FR-063, FR-064); T068 passes
- [X] T075 [US5] Record run started, failed and duration with trigger, furthest stage and outcome in `CategorisationRunner.cs`; redacted logs only (FR-083, FR-084, FR-085, FR-086); T069 passes
- [X] T076 [US5] Add decision-time backfill (research.md R1) to `CategorisationBackfill.cs`, run at worker start, holding users until filled (FR-065); T070 passes

**Checkpoint**: T067–T071 pass.

---

## Phase 8: Completion Gates

- [X] T077 Independent query review of evidence grouping, batch updates, lease, work recording and backfill against data-model.md indexes (DOT-002, `clutch-data-access`)
- [X] T078 Migration review with backfill and rollback plan, and audit append-only check (OPS-001, AUD-001, `clutch-data-access`)
- [X] T079 Independent security review of the full diff, incl. owner scoping, event stream, model loading and `Microsoft.ML` dependency (SEC-001, SEC-003, `clutch-security-review`)
- [X] T080 Add Budget refetch/selection state to `src/clutch-web/e2e/style-guide.spec.ts` if §12 needs one; record the decision in `validation.md` (WEB-001, `clutch-ui-style` §12)
- [X] T081 Validate every UI compliance checklist item in both themes; record each result in `specs/074-categorisation-engine/validation.md` (WEB-001, `clutch-ui-style`)
- [X] T082 Confirm Domain/Application/Infrastructure layering matches plan.md Project Structure (ARC-001)
- [X] T083 Run `node scripts/affected-tests.mjs --run` and record results, incl. SC-002 metric readiness (ENG-001, DOT-001, Perf & Observability)

---

## Dependencies & Execution Order

- Setup → Foundational → US1 → US2 → US3 → US4 → US5 → Completion Gates. US2–US5 all need US1's runner, worker and pipeline.
- T006 before T008; T008 before T009; T012 and T014 need T009.
- T025, T042 and T064 edit `CategorisationPipeline.cs` in sequence; T030, T031, T050, T051, T064, T074, T075 edit `CategorisationRunner.cs` in sequence. T033 needs T031.
- T026, T043 and T073 edit `ConfirmImportService.cs` in sequence; T010 and T049 edit `AllocationService.cs` in sequence.
- T044 and T076 edit `CategorisationBackfill.cs` in sequence. T066 needs T041 and T063.
- SC-002 (corrections within 90 days) is measured in use from the T049 corrections metric; no further build work.

## Parallel Opportunities

- Foundational: T003, T004, T007; then T011, T013
- US1: T015–T022, T036, T040, T084; then T023, T024, T028, T029
- US2: T037–T039
- US3: T045–T048
- US4: T053–T060; then T061, T062
- US5: T067–T071

## Implementation Strategy

MVP = Phase 2 + User Story 1 (exact matching end to end, visible on the Budget page). Deliver stories incrementally; each must pass its own tests before the next starts.

## Phase 9: Convergence

- [X] T085 CRITICAL: Have an independent reviewer (not the author) do the query review of evidence grouping, batch updates, lease, work recording, backfill and the FR-024 family reads, including execution plans against the data-model.md indexes; record reviewer and results in `validation.md` (validation.md says the author did it and no plans were examined) per Constitution DOT-002 (contradicts)
- [X] T086 CRITICAL: Have an independent reviewer (not the author) do the OWASP Top 10 and dependency review of the full diff (event stream, owner scoping, model loading, `Microsoft.ML`), recording a result per OWASP category in `validation.md` (validation.md says the author did it) per Constitution SEC-001 (contradicts)
- [X] T087 [US3] Add integration tests in `tests/Clutch.API.Tests/Integration/Categorisation/CorrectionTests.cs`: a manual row set to Unallocated stops being a learning signal at once and the automatic rows that relied on it are re-evaluated; the unallocated row is then categorised again by any stage whose evidence supports it, including the removed category per US3/AC3, US3/AC4, FR-042, FR-045 (partial)
- [X] T088 [US5] Extend `tests/Clutch.API.Tests/Integration/Categorisation/ResumeAndLimitTests.cs` (or `RunResilienceTests.cs`) to interrupt an `All` run at every batch boundary, not only the second, and to interrupt stage 3 mid-scoring, asserting no manual row overwritten, no row skipped and consistent totals per SC-010, FR-062, FR-063 (partial)
- [X] T089 [US4] Add an overdue-run test on a READ_COMMITTED_SNAPSHOT database in `tests/Clutch.API.Tests/Integration/Categorisation/`: while an overdue ML run holds its lease, a manual allocation saves within 500 ms and wins over the overdue run's result, and newer runs wait then start per FR-055, FR-050, FR-061 (partial)
- [X] T090 End an open `GET /api/budget-review/events` stream once the caller's sign-in is no longer valid (for example, re-check the session at each keep-alive) in `src/Clutch.API/Api/Endpoints/BudgetEventStream.cs`, with a test in `Integration/Categorisation/BudgetEventsTests.cs`; the validation.md Low observation is an unremediated security finding per SEC-001 (partial)
- [X] T091 Start the run that follows an overdue ML run with trigger `resume`, not `manual`, in `src/Clutch.API/Infrastructure/Categorisation/CategorisationWorker.cs`, so `runs.started` by trigger reports only user-started runs as `manual` per FR-084, FR-087, contracts/metrics.md (contradicts)
- [X] T092 Hold the refetch whenever `selected` is non-empty, as contracts/ui.md states, instead of only while a selected row is in the cached list, in `src/clutch-web/src/features/budget/useCategorisationEvents.ts`; extend `BudgetPage.test.tsx` per FR-071, contracts/ui.md (contradicts)
- [X] T093 After T085–T092, rerun `node scripts/affected-tests.mjs --run` on the final code and update the gate results in `specs/074-categorisation-engine/validation.md` per Constitution ENG-001 (missing)

## Phase 10: Convergence

- [X] T094 [US2] Re-evaluate a merchant family when a transaction that is not a learning signal adds or removes a whole merchant name: a confirmed import records only `Account` work (other accounts' rows are missed) and deleting a non-signal transaction, or an account with no signals, records no work, in `src/Clutch.API/Application/Imports/ConfirmImportService.cs`, `Application/Transactions/TransactionService.cs` and `Application/Accounts/AccountService.cs`; add tests in `tests/Clutch.API.Tests/Integration/Categorisation/MatchingTests.cs` per FR-004, FR-024 (partial)
- [X] T095 [US5] Fill keys and decision times for rows written after the start-up backfill has finished (for example by an instance still on the previous code during a rolling deployment), so the held check in `src/Clutch.API/Application/Categorisation/CategorisationRunner.cs` never stops a user's runs until the next restart, in `Infrastructure/Categorisation/CategorisationBackfill.cs` and `CategorisationWorker.cs`; add a test in `tests/Clutch.API.Tests/Integration/Categorisation/` per FR-063, FR-065, FR-066 (partial)
- [X] T096 [US4] Cancel a replaced run's training as soon as its lease renewal finds another `RunId` (today `RenewWhileAsync` ignores it and every fold still trains, holding the training slot and one of the user's two run slots), in `src/Clutch.API/Application/Categorisation/CategorisationRunner.cs`; add a test in `tests/Clutch.API.Tests/Integration/Categorisation/ConcurrencyTests.cs` per research R2, FR-054, SC-005 (partial)
- [X] T097 [US1] Reopen the event stream, after a delay, when the browser gives up on it (`readyState` `CLOSED` after a `429`, `502` or `503` response), so an open Budget page keeps refreshing without a reload, in `src/clutch-web/src/features/budget/useCategorisationEvents.ts`; extend `BudgetPage.test.tsx` per FR-071, contracts/ui.md (partial)
- [X] T098 After T094-T097, run the independent query and security reviews on their changes, rerun `node scripts/affected-tests.mjs --run` on the final code and update `specs/074-categorisation-engine/validation.md` per Constitution ENG-001, DOT-002, SEC-001 (missing)
