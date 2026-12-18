# Implementation Plan: Certain Matches And Allocation Confidence

**Branch**: `075-certain-match-confidence` | **Date**: 2026-12-18 | **Spec**: [spec.md](spec.md)

## Summary

Steps 1 and 2 of the 074 engine replace the consensus rule with a certainty rule (one option after the
13-month rule) and pass every uncertain transaction on to step 3 instead of stopping. Step 3 gains date
patterns and the match's history as features, weights the match's categories up, and calibrates without
leave-in leakage. Every automatic allocation stores its confidence, which the Budget transactions list
shows in a new Confidence column beside a manual allocation icon. A Relearn button beside the month
selector starts a full relearn: a run of the existing engine, holding its lease, with stored progress
pushed to every open Budget page over the existing event stream, and cancellable at safe points.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`), and the 074
engine as built (`specs/074-categorisation-engine/plan.md` Execution model). Only changes are listed.

**Feature-specific changes**:

- Schema: `Transactions.AutomaticConfidence`; three `CategorisationStates` columns; new table
  `CategorisationRelearns`. One migration, `CertainMatchConfidence`, with the release work of FR-030:
  [data-model.md](data-model.md).
- Endpoints: `GET`, `POST /api/budget-review/relearn`, `POST /api/budget-review/relearn/cancel`; a
  `relearn` event on the existing stream; `Allocation` and `ConfidencePercent` on each Budget transaction
  item: [contracts/api.md](contracts/api.md).
- UI: Confidence column and manual icon in `BudgetTransactionsCard`; Relearn button and progress
  indicator beside `MonthSelector`: [contracts/ui.md](contracts/ui.md).
- Audit: changed evidence text, confidence and the full relearn trigger: [contracts/audit.md](contracts/audit.md).
- Metrics: trigger `relearn`, abstention reasons, one new instrument: [contracts/metrics.md](contracts/metrics.md).
- No new package.

**Design** (spec Assumptions leave these to the plan):

- **Certainty** (FR-001, FR-002, FR-005, FR-006, FR-008): `Domain/Categorisation/Certainty.cs` replaces
  `Consensus.cs`. Input: the key's or family set's signals in the transaction's direction (as today) and
  the evaluation date. Output: the one category, or the options left, and how many signals were set aside.
  The 13-month line is `evaluationDate.AddMonths(-13)` against `TransactionDate`; ties by earliest
  `AllocationDecidedAtUtc`. `CategorisationPipeline.Decide` drops `AmbiguousKey`: step 1 certain →
  allocate; else step 2 on the nearest family set that has signals (as today), certain → allocate; else
  pass on. `NoMerchantMinimumSignals`, `ConsensusWindow` and `ConsensusAgreement` are removed.
- **Uncertain rows in stage 1–2 runs** (`Keys`, `Account`, `All` items): a step 1 or 2 allocation whose
  key is no longer certain returns to Unallocated with reason `not certain`, and the run sets
  `ScoringPending` while ML is active, so the next stage 3 run scores it (074 FR-035 timing; edge case
  "certain to not certain"). Step 3 allocations stay for stage 3 to re-evaluate, as today.
- **Age rule over time** (FR-007): each poll picks users whose `AgeRuleCheckedOn` is before today and
  records one `Keys` item per distinct (direction, description key, merchant key) of the signals whose
  `TransactionDate` crossed the 13-month line since that date, then sets `AgeRuleCheckedOn` to today, in
  one database transaction. Only those keys can change certainty with age.
- **Step 3 features** (FR-010, FR-011): `CategoryFeatures` gains `TransactionDate` and `History` (the
  match's signals: category, date, amount). `MlNetCategoryClassifier` adds tokens: day of month, part of
  month (1–10, 11–20, 21–end), day of week, month of year; per match category `h:{category}`, plus
  `ha:{category}` when an amount is within 10% and `hd:{category}` when a day of month is within 3 days.
  `FeatureVersion` becomes 2, so stored models are discarded and retrained (074 FR-064).
- **Match** for step 3: the description key's signals plus the nearest merchant family set with signals,
  same direction (FR-008), built by `Evidence` for scoring and in memory by `ModelTrainer` for training.
- **Leave-one-out** (FR-012): a training example's `History` never contains its own signal (by
  transaction id); cross-check folds build held-out history from the other signals in the same way.
- **Match weighting** (FR-010): `Domain/Categorisation/MatchWeighting.cs` multiplies the probabilities of
  the match's categories by `MlMatchCategoryWeight` (2.0) and renormalises over eligible categories,
  before `MlRetention.Decide` and in calibration. The weighted probability is the confidence.
- **Confidence storage** (FR-021, FR-023): set with every automatic allocation: 1.0000 for `Exact` and
  `Merchant`, the weighted probability for `Ml`. A kept step 3 allocation whose probability changed by
  0.0001 or more, or whose stored confidence is null, is a confidence-only update: conditional on version, +1 version, no audit row, sets
  `ViewChangesPending` (FR-022). `ConfidencePercent` is `floor(confidence × 100)`, capped at 99 for `Ml`.
- **Full relearn** (FR-041–FR-049) is a categorisation run with trigger `relearn`, started by the worker
  from a `Waiting` row in `CategorisationRelearns`:
  - Start (`POST`): creates or replaces the user's row as `Waiting` unless one is `Waiting`, `Running` or
    `Cancelling` (then returns it unchanged), bumps `RelearnRevision`, signals the worker. Behind a
    non-overdue run, the relearn is newer work and stops it at its next safe point (074 FR-054); behind an
    overdue ML run it stays `Waiting` (FR-048). The poll starts a `Waiting` relearn as soon as the
    user's lease is free, no other relearn is running in the instance and a background slot is free.
    Both slots are taken without waiting, before the lease, and freed when the run ends. Until then the
    user's other work runs as usual.
  - While it holds the lease, `CategorisationStates.RunIsRelearn` is set: the poll and signal never
    replace it while it has not expired, so other work waits (FR-048). Manual allocations save as usual; their `Keys` items run
    after it, and every engine update stays conditional on version and source (074 FR-050).
  - Phase 1 `Relearning`: trains on every signal whatever `MlSignalsRevision` says (FR-041), stores the
    model as 074 does; `MlSkipped` when ML is inactive (FR-042). Progress: training steps done (5 folds,
    then the final fit) out of 6.
  - Phase 2 `Checking`: reads all of the user's signals once, builds `Evidence` for every key and family
    set with the 13-month rule and counts the transactions to reallocate (`Total`). Read-only, so it
    stops at once on cancel.
  - Phase 3 `Reallocating`: batches of 500 over every non-manual transaction, newest first, through
    steps 1–3 with the phase 2 evidence and the phase 1 model. Each batch commits its changes, audit rows
    and `Done` together (074 FR-062). A batch that is finally skipped (074 FR-064) adds to `Skipped`.
  - Cancel (`POST cancel`): sets `Cancelling`, or `Cancelled` when `Waiting`, with a conditional update
    ([contracts/api.md](contracts/api.md) Cancel). The run reads the row at every
    safe point: before each batch, between phases, and every 2 s during training (with the existing lease
    renewal loop), where it cancels the training token, discarding the new model (FR-046). Completed and
    cancelled are decided by one conditional update, so only one wins (edge case "Cancel pressed twice").
  - Progress pushes: every change to the row bumps `CategorisationStates.RelearnRevision`; the
    `BudgetEventsHub` 1 s read includes it and sends a `relearn` event; pages then `GET` the status. Throughout
    the run (training, Checking, and inside each Reallocating batch) the existing lease renewal loop
    touches the row's `HeartbeatAtUtc` every 5 s, which bumps `RelearnRevision` (SC-008).
  - Restart (FR-049): the poll marks a `Running` or `Cancelling` row `Failed` when the user's lease is
    not its run's or has expired and, in the same conditional update, clears `RunIsRelearn`; the
    expired lease is then free as in 074, so pending work carries on. It never resumes.
  - Ends: `Completed`, `Cancelled` or `Failed`, with `EndedAtUtc`; on `Completed` only, it sets
    `AgeRuleCheckedOn` to the date the Checking phase ran (FR-007: after a cancelled or failed run the
    daily check still does it); the run then clears `RunIsRelearn`,
    bumps `ViewRevision` (FR-047) and releases the lease, and waiting work runs.
- **Release** (FR-030): the migration records one `All` item and sets `ScoringPending` for every user with
  a `CategorisationStates` row; the new `FeatureVersion` makes stage 3 retrain (SC-005).

**Performance Goals**: SC-005 (2 min after release), SC-008 (progress at least every 5 s). Constitution
defaults otherwise; the Relearn press answers within 500 ms because the run is background work.

**Constraints**:

- The engine still never writes a `Manual` row (074 FR-002); every update stays conditional.
- Constants (`ConflictAgeMonths = 13`, `MlMatchCategoryWeight`, relearn timings) live in
  `CategorisationSettings.cs`, not configuration.
- Logs and metrics carry ids and counts only (SEC-003): no descriptions, amounts or confidences per row.

**Scale/Scope**: A user's whole history; the full relearn's cost is one 074 `All` run plus one training.

## Constitution Check

*Procedure: `clutch-constitution-check` skill.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Certainty, age rule, match weighting and confidence rounding in `Domain/Categorisation/`; relearn orchestration in `Application/Categorisation/`; ML.NET features in `Infrastructure/`; UI only what FR-020, FR-024, FR-040–FR-047 require. | Review | PASS (design) |
| DOT-001 | Yes | Unit tests for certainty and the 13-month rule (US1 1–13, edge cases), pipeline order, match weighting, leave-one-out, confidence rounding; reference-history tests for SC-001–SC-003. | Build, tests | PENDING |
| DOT-002 | Yes | EF Core only; query review of the age-rule poll, phase 2 read, confidence-only update, relearn status read and migration; SQL Server integration tests for relearn lease, cancel at each phase and mid-batch (SC-007), manual-wins during a relearn, restart, release. | Independent query review, provider-backed integration tests | PENDING |
| AUD-001 | Yes | Automatic changes keep adding `TransactionAutoCategorise` rows in their batch, now with confidence and trigger; confidence-only updates add none; nothing updates or deletes audit rows. | Audit append-only check | PENDING |
| ENG-001 | Yes | Unit, integration, component and browser tests per story; coverage map entries for any new spec or area file. | Test tasks, quality gates | PENDING |
| OPS-001 | Yes | Structured, redacted logs for relearn start, phase, cancel and end; migration review with backfill (confidence of existing rows, release work) and rollback (`Down` drops the new table and columns; allocations stay). | Logging, health checks, migration review | PENDING |
| SEC-001 | Yes | Three endpoints in the authorised `/api/budget-review` group, CSRF on both `POST`s, scoped to the caller's own rows; no input beyond the route; the event carries a revision only. | Independent security review | PENDING |
| SEC-003 | Yes | Confidence shown only to the owner; logs and metrics carry no descriptions, amounts or per-row confidences; error responses use the existing ProblemDetails. | Security review | PENDING |
| WEB-001 | Yes | Title Case labels, icon with tooltip and accessible name, progress with `role="progressbar"` and live status text, toast on end; component and browser tests including axe. | Frontend gates, UI compliance checklist | PENDING |
| Perf & Observability | Yes | Relearn press shows the indicator within 500 ms; progress at least every 5 s; metrics per [contracts/metrics.md](contracts/metrics.md), checked by `MetricDescriptionTests`. | 500 ms feedback, OpenTelemetry metrics | PENDING |

N/A: SEC-002 (no secrets or configuration added), SEC-004 (no data entry: the new requests have no body,
query or user-supplied value; the route is the only input).

**Style guide sections**: §5 (button variant, toast, status not by colour alone), §7–§9 (Title Case,
reduced motion for the progress animation, focus and tooltip accessibility), §12 (Budget transactions
list: one added column; no change to its approved 071 differences). Gate: every item in
`clutch-ui-style/references/compliance-checklist.md`.

The added Confidence column follows §12 as the list's other columns do; no list difference is planned.

## Project Structure

### Documentation (this feature)

```text
specs/075-certain-match-confidence/
├── plan.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── api.md
│   ├── audit.md
│   ├── metrics.md
│   └── ui.md
└── tasks.md             # /speckit-tasks output
```

No `research.md`: Technical Context had no NEEDS CLARIFICATION.

### Source Code (files this feature touches)

```text
src/Clutch.API/
├── Domain/Transactions/Transaction.cs                  # AutomaticConfidence
├── Domain/Categorisation/
│   ├── Certainty.cs                                    # new; replaces Consensus.cs (FR-001..006)
│   ├── Consensus.cs                                    # removed
│   ├── CategorisationPipeline.cs                       # no AmbiguousKey; pass on (FR-003, FR-004)
│   ├── MatchWeighting.cs                               # new (FR-010)
│   ├── Confidence.cs                                   # new: percent rounding (FR-021)
│   ├── CategorisationSettings.cs                       # constants
│   ├── CategorisationState.cs                          # AgeRuleCheckedOn, RunIsRelearn, RelearnRevision
│   └── CategorisationRelearn.cs                        # new entity
├── Application/Categorisation/
│   ├── EvidenceReader.cs                               # signals with id, amount; match per row
│   ├── ICategoryClassifier.cs                          # features: date, history
│   ├── ModelTrainer.cs                                 # leave-one-out history, weighting in calibration
│   ├── CategorisationRunner.cs                         # certainty, confidence, relearn phases, cancel
│   ├── RelearnService.cs                               # new: status, start, cancel
│   ├── CategorisationAuditWriter.cs                    # text
│   └── CategorisationMetrics.cs                        # tags, relearns instrument
├── Application/Budget/BudgetReviewService.cs           # Allocation, ConfidencePercent
├── Application/Budget/BudgetEventsHub.cs               # relearn event
├── Api/Endpoints/BudgetReviewEndpoints.cs              # relearn endpoints, event
├── Infrastructure/Categorisation/
│   ├── MlNetCategoryClassifier.cs                      # tokens, FeatureVersion 2
│   └── CategorisationWorker.cs                         # age rule, waiting relearns, restart
└── Infrastructure/Persistence/
    ├── AppDbContext.cs
    └── Migrations/<timestamp>_CertainMatchConfidence.cs

tests/Clutch.API.Tests/
├── Unit/Categorisation/                                # CertaintyTests, MatchWeightingTests, rules, reference history
└── Integration/Categorisation/                         # RelearnTests, AgeRuleTests, ReleaseTests, matching

src/clutch-web/src/features/budget/
├── api.ts                                              # item fields, relearn queries and mutations
├── BudgetTransactionsCard.tsx                          # Confidence column
├── AllocationConfidence.tsx                            # new: percent or manual icon
├── RelearnControl.tsx                                  # new: button, progress, cancel, end toast
├── BudgetPage.tsx                                      # RelearnControl beside MonthSelector
├── useCategorisationEvents.ts                          # relearn event
└── *.test.tsx                                          # component tests

src/clutch-web/e2e/budget-review.spec.ts                # confidence, relearn and cancel

scripts/affected-tests.json                             # map entries for new files if needed
```

**Structure Decision**: Existing layout, following sibling files (`InfoTip.tsx` and `tooltip.tsx` for the
icon, `toast.tsx` for the end notice, the 074 lease and work-item patterns for the relearn).

## Complexity Tracking

None.
