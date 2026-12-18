# Implementation Plan: Intelligent Transaction Categorisation Engine

**Branch**: `074-categorisation-engine` | **Date**: 2026-12-14 | **Spec**: [spec.md](spec.md)

## Summary

Add a background categorisation engine inside the API service. Transactions gain an allocation source,
decision time, automatic stage, allocation version and stored description and merchant keys. Manual
allocation, category delete, transaction delete, account delete and import confirm record pending work in
the same database transaction as their change. A hosted worker runs the four-stage pipeline per user under
a database lease, in all-or-none batches with audit rows; stage 3 trains a per-user ML.NET
LbfgsMaximumEntropy model, stored in the database. Each run bumps a per-user view revision when its stages
1–2 complete and when its stage 3 completes. The open Budget page receives it as a server-sent event, from
any instance, and refetches, holding the refetch during a bulk selection. The API scales out with the
database as its only shared channel (FR-066): no new infrastructure.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**:

- Package: `Microsoft.ML` (current stable, pinned in `Clutch.API.csproj`), used only in
  `Infrastructure/Categorisation/`.
- Schema: new `Transactions` columns and three tables (`CategorisationStates`, `CategorisationWorkItems`,
  `CategorisationModels`). One migration. Fields, constraints and the release backfill:
  [data-model.md](data-model.md).
- Endpoints: `GET /api/budget-review/events`, a server-sent event stream of the caller's own
  `ViewRevision` ([contracts/ui.md](contracts/ui.md), research R5; FR-071). `POST /api/budget-review/allocations` keeps its request and response; it now
  marks the allocation manual and records work (FR-041, FR-043, FR-044).
- Write paths that record work in the same `SaveChanges`: `AllocationService.AllocateAsync`,
  `CategoryNodeService.DeleteAsync`, `TransactionService` delete, `AccountService.DeleteAsync`,
  `ConfirmImportService` confirm.
- Audit: `TransactionAutoCategorise` and `TransactionAllocateCorrection` events:
  [contracts/audit.md](contracts/audit.md).
- Metrics: `CategorisationMetrics` meter, added to `TelemetryMeters.Names`:
  [contracts/metrics.md](contracts/metrics.md).
- UI: the Budget page opens an `EventSource` on the stream while open and refetches its queries on a newer
  revision or a reconnect, held while a bulk selection is active: [contracts/ui.md](contracts/ui.md). No
  visual change.

**Execution model** (spec Assumptions leave scheduling and storage to the plan):

- Scale-out (FR-066): the database is the only shared channel ([research.md](research.md) R4, R5).
- `CategorisationWorker` (`BackgroundService`, sibling of `ImportReviewCleanupService`) wakes on an
  in-process signal from the write paths, so immediate re-evaluation starts at once on the instance that
  took the change (FR-043, SC-005). Every 5 seconds it runs one query per instance for work on other
  instances, ML due times and resume after a crash or restart (FR-063). Nothing runs inside the user's
  request (FR-060, FR-061).
- `BudgetEventsHub` (singleton) holds this instance's open event streams. It pushes a same-instance
  revision bump at once, and while any stream is open it reads `ViewRevision` for every connected user in
  one query each second, pushing those that rose (R5).
- One run per user under the `CategorisationStates` lease ([research.md](research.md) R2). At most 4 runs
  per instance work `Account` or `All` items or stage 3, and one ML training at a time per instance, so
  interactive requests keep the thread pool and database (FR-060). A run's `Keys` items never wait
  for a slot: a user with `Keys` work starts at once, and if no slot is free the run stops after its `Keys`
  items, leaving the rest recorded for the poll (FR-043, SC-005).
- A run bumps `CategorisationStates.ViewRevision` when [data-model.md](data-model.md) `ViewRevision` says
  (FR-071), including a run stopped after stage 2 (FR-039) or after its `Keys` items for lack of a slot,
  then tells the local `BudgetEventsHub`.
- Lease taking, renewal during training and the order of work in a run (`Keys` first, then `Account` and
  `All` from their resume points): [research.md](research.md) R2, R4.
- Batches of 500 transactions, newest first, each one database transaction holding its conditional
  allocation updates (version check, FR-050), audit rows and lease renewal (FR-053, FR-062). A failed batch
  ends its run with outcome `failed` and releases the lease (FR-085). A new run with trigger `retry` follows
  after 1 s, 5 s and 30 s (FR-084), each continuing from the stored resume points (R4). The attempt count
  and retry time are stored on the work item ([data-model.md](data-model.md) `FailedAttempts`,
  `RetryNotBeforeUtc`), so every instance's poll honours them; after the third retry fails, the next run
  skips that batch, logs it and continues (FR-063, FR-064).
- Write order, to avoid deadlocks with the user's allocation (FR-050, FR-060): a batch reads evidence and
  scores before its database transaction opens. The transaction holds only writes, in the order every write
  path also uses: `Transactions` updates by `Id` ascending, then audit rows and work items, then the
  user's `CategorisationStates` row last (lease renewal and its own-`RunId` check, `ViewChangesPending`;
  in write paths, the revisions). Each engine batch transaction first runs `SET DEADLOCK_PRIORITY LOW`
  (EF `ExecuteSqlRawAsync` inside that transaction), so a deadlock with a user write, such as a category
  delete that locks `CategoryNodes` before `Transactions`, always rolls back the batch, which is then
  retried (FR-050, FR-064). Production relies on read committed snapshot (the Azure SQL default), so
  reads never wait on a batch's locks (FR-060, FR-061). Concurrency tests run on a database with
  READ_COMMITTED_SNAPSHOT ON, as `DeleteAccountTests` does.
- Stage 3 timing (FR-034, FR-039, FR-055, FR-056) is computed from `CategorisationStates`
  (`SignalsRevision`, `MlSignalsRevision`, `ManualActionsRevision`, `MlManualActionsRevision`,
  `LastSignalChangeAtUtc`, `LastOverdueCompletedAtUtc`, `ScoringPending`, `Stage3FailedAttempts`,
  `Stage3RetryNotBeforeUtc`), never from
  in-memory timers, so any instance can pick stage 3 up.
- Pipeline rules, keys, consensus, threshold calibration and retention are pure domain code in
  `Domain/Categorisation/` (ARC-001); ML.NET sits behind `ICategoryClassifier`.
- ML predicts only categories eligible in the transaction's direction, from one model per user, with
  calibration and retention under the same rule ([research.md](research.md) R6; FR-006, FR-030).
- Model bytes are stored per user ([research.md](research.md) R3); a model whose `FormatVersion` differs
  from the code's, or that fails to load, is discarded and retrained (FR-064).

**Performance Goals**: SC-005 and SC-006 (2 s immediate, 2 min ML).

**Constraints**:

- The engine never writes a row whose `AllocationSource` is `Manual` (FR-002): every engine update is
  conditional on `AllocationSource <> 'Manual'` and the version it read.
- Logs carry user, run and batch ids and counts only (FR-083, SEC-003).
- Metric tags are limited to `trigger`, `furthest_stage`, `outcome`, `stage`, `change` and `reason`
  (FR-087).
- Thresholds and limits are constants in `Domain/Categorisation/CategorisationSettings.cs` (spec
  Assumptions), not configuration.

**Scale/Scope**: A user's whole transaction history; no volume target is tested (SC-007 and SC-008 removed).

## Constitution Check

*Procedure: `clutch-constitution-check` skill.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Keys, consensus, pipeline decisions and calibration in `Domain/Categorisation/`; orchestration in `Application/Categorisation/`; ML.NET and the worker in `Infrastructure/Categorisation/`; no UI added beyond the event refresh FR-071 requires. | Review | PASS (design) |
| DOT-001 | Yes | .NET 10; unit tests for normaliser (FR-020 table), consensus, pipeline, calibration, retention, age weight, stage-3 timing; reference-history accuracy tests (SC-001, SC-003, SC-004). | Build, tests | PENDING |
| DOT-002 | Yes | EF Core only, incl. the lease and conditional updates (R2); query review of evidence grouping, batch updates, work recording and backfill; SQL Server integration tests for the lease, stop and wait (FR-054, FR-055), manual-wins (FR-050), batch atomicity, resume (SC-010), category delete. | Independent query review, provider-backed integration tests | PENDING |
| AUD-001 | Yes | Automatic changes and corrections add `Audit` rows in the batch's own `SaveChanges`; never updated or deleted; work items are not audit data. | Audit append-only check | PENDING |
| ENG-001 | Yes | Unit, integration, component and browser tests per story; coverage map gains the `Categorisation` API area. | Test tasks, quality gates | PENDING |
| OPS-001 | Yes | Structured, redacted logging in worker, runs and event streams; open streams and poll query time in metrics; the database health check already covers the new tables; migration review with backfill (data-model.md) and rollback (`Down` drops new columns and tables; allocations are kept). | Logging, health checks, migration review | PENDING |
| SEC-001 | Yes | One new read-only event stream in the authorised `/api/budget-review` group, carrying only the caller's own revision, at most 5 open per user; every engine query is scoped by `Account.OwnerUserId` and categories by owner (FR-005, FR-051); dependency review of `Microsoft.ML`; models load only from the owner's own row. | Independent security review | PENDING |
| SEC-003 | Yes | Descriptions and amounts never in logs or metrics; audit text follows the existing `TransactionAllocate` format. | Security review | PENDING |
| WEB-001 | Yes | One `EventSource` and refetch on a newer revision; no new component, text or list; refetch never removes rows under a selection. | Frontend gates, UI compliance checklist | PENDING |
| Perf & Observability | Yes | Allocation response unchanged (no engine work in the request); `CategorisationMetrics` with descriptions, checked by `MetricDescriptionTests`. | 500 ms feedback, OpenTelemetry metrics | PENDING |

N/A: SEC-002 (no secrets or configuration added), SEC-004 (no UI data entry added or changed: the
allocation request is unchanged, and the stream's one input, `Last-Event-ID`, is set by the browser and
validated on the server under SEC-001 per [contracts/ui.md](contracts/ui.md)).

**Style guide sections**: §12 (Budget transaction list behaviour during a background refetch; no change to
its approved 071 differences). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

## Project Structure

### Documentation (this feature)

```text
specs/074-categorisation-engine/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── audit.md
│   ├── metrics.md
│   └── ui.md
└── tasks.md             # /speckit-tasks output
```

### Source Code (files this feature touches)

```text
src/Clutch.API/
├── Clutch.API.csproj                                   # Microsoft.ML
├── Domain/Transactions/Transaction.cs                  # source, stage, decided-at, version, keys
├── Domain/Categorisation/
│   ├── CategorisationSettings.cs                       # spec constants
│   ├── DescriptionKey.cs                               # FR-010 (case via NameKey)
│   ├── MerchantKey.cs                                  # FR-020 normaliser
│   ├── MerchantRules.json                              # versioned rule set (embedded)
│   ├── AustralianPlaceNames.txt                        # place names (embedded)
│   ├── Consensus.cs                                    # consensus rule (FR-011..013, FR-022)
│   ├── MerchantFamily.cs                               # names that share a leading merchant name (FR-024)
│   ├── CategorisationPipeline.cs                       # stage order, abstain, decision (FR-001, FR-012, FR-038)
│   ├── MlActivation.cs                                 # FR-030, eligible categories per direction (R6)
│   ├── ThresholdCalibration.cs                         # FR-033
│   ├── MlRetention.cs                                  # FR-036
│   ├── TrainingWeight.cs                               # FR-037
│   └── Stage3Schedule.cs                               # FR-034, FR-039, FR-055, FR-056
├── Application/Categorisation/
│   ├── CategorisationWork.cs                           # records work + signals revision (write paths)
│   ├── CategorisationRunner.cs                         # one run: lease, batches, audit, metrics
│   ├── EvidenceReader.cs                               # learning signals by key, per user
│   ├── ICategoryClassifier.cs                          # train, score
│   ├── CategorisationAuditWriter.cs
│   └── CategorisationMetrics.cs
├── Application/Budget/AllocationService.cs             # manual source, correction audit, work
├── Application/Budget/BudgetEventsHub.cs               # open streams, local push, 1 s revision read
├── Api/Endpoints/BudgetReviewEndpoints.cs              # GET events (server-sent events)
├── Application/Categories/CategoryNodeService.cs       # work on delete
├── Application/Transactions/TransactionService.cs      # work on delete
├── Application/Accounts/AccountService.cs              # work on delete
├── Application/Imports/ConfirmImportService.cs         # keys on new rows, work on confirm
├── Application/TelemetryMeters.cs                      # add meter
├── Infrastructure/Categorisation/
│   ├── CategorisationWorker.cs                         # BackgroundService: signal + poll, concurrency
│   ├── CategorisationSignal.cs                         # in-process wake-up
│   ├── MlNetCategoryClassifier.cs                      # LbfgsMaximumEntropy, features, 5-fold
│   └── CategorisationBackfill.cs                       # keys, decision times (R1), rule-version refresh
├── Program.cs                                          # register services and worker
└── Infrastructure/Persistence/
    ├── AppDbContext.cs                                 # mapping
    └── Migrations/<timestamp>_CategorisationEngine.cs

tests/Clutch.API.Tests/
├── Unit/Categorisation/                                # domain rules, reference history replay
└── Integration/Categorisation/                         # runner, lease, write paths against SQL Server

src/clutch-web/src/features/budget/
├── api.ts                                              # refetch on event, hold flag
├── useCategorisationEvents.ts                          # EventSource, revision, reconnect
├── BudgetPage.tsx / CategoryDetail.tsx                 # pass selection state to queries
└── BudgetPage.test.tsx                                 # refetch and selection tests

src/clutch-web/e2e/budget-review.spec.ts                # automatic categorisation appears while open

scripts/affected-tests.json                             # Categorisation area
```

**Structure Decision**: Existing layout, following sibling files (`ImportReviewCleanupService` for the
worker, `Account.ActiveImportId` for the lease, `BudgetReviewMetrics` for metrics, `AllocationService`
for audit text).

## Complexity Tracking

None.
