# Research: Intelligent Transaction Categorisation Engine

Only the NEEDS CLARIFICATION items from the plan's Technical Context, each resolved from the code.

## R1. Decision time for existing allocations (FR-065)

- **Unknown**: FR-065 takes each existing allocation's decision time from its latest allocation audit entry, but `Audit` rows (`src/Clutch.API/Domain/Audit/Audit.cs`) hold no transaction id.
- **Decision**: The release backfill rebuilds, for each allocated transaction, the exact text `AllocationService` writes (`Transaction {Description} ({yyyy-MM-dd}, {Amount}) was moved from`, `src/Clutch.API/Application/Budget/AllocationService.cs`) and takes the latest `TransactionAllocate` row of the owner whose description starts with it. No match → the release time.
- **Rationale**: The text is built from the transaction's own fields, so it is matched, never parsed. Two transactions that share description, date and amount share a description key, so giving both the same time cannot change a consensus result.
- **Alternatives considered**: release time for every row (loses the order the consensus rule needs on day one).

## R2. One run per user across application instances (FR-054, FR-055)

- **Unknown**: The code has no distributed lock.
- **Decision**: A lease on the user's `CategorisationStates` row (`RunId`, `RunIsOverdue`, `RunLeaseExpiresAtUtc`), taken and checked with conditional `ExecuteUpdateAsync`, the pattern of `Account.ActiveImportId` and its abandoned-claim recovery in `src/Clutch.API/Infrastructure/Imports/ImportReviewCleanupService.cs`. A new run replaces `RunId` unless `RunIsOverdue`, and only under the conditions in R4; every batch renews the lease in its own database transaction and commits only while `RunId` is still its own. Work that commits no batch (ML training, cross-checking, waiting for the instance's training slot) renews the lease every 30 seconds while `RunId` is still its own; a run that finds `RunId` is no longer its own stops at once. An expired lease (crashed instance) may be taken by any instance.
- **Rationale**: EF Core only (DOT-002), works across instances, and a stopped run learns it was replaced at the batch commit, which is its safe point (FR-062).
- **Alternatives considered**: `sp_getapplock` (raw SQL, session-bound, cannot be taken over by a newer run).

## R3. Where the trained model is stored (FR-064, Categorisation Model)

- **Unknown**: The code has no blob or file storage.
- **Decision**: `CategorisationModels.Model` (`varbinary(max)`), one row per user, written by ML.NET's model save to a stream.
- **Rationale**: Survives restarts and is shared by every instance; a per-user model of linear weights over hashed text features is small (low megabytes).
- **Alternatives considered**: local disk (not shared across instances, lost on redeploy).

## R4. Engine work across scaled-out instances (FR-054, FR-063, FR-066)

- **Unknown**: The API must scale out with no new infrastructure (user decision), and the code has no
  cross-instance messaging.
- **Decision**: The database is the only shared channel, and `CategorisationWorker` uses it in two ways:
  - **Same instance, at once**: write paths commit their work item, then raise an in-process
    `CategorisationSignal`, so the instance that took the change starts the run at once (FR-043, SC-005).
  - **Every 5 seconds, one query per instance**: the worker finds users with pending work, an expired
    lease or stage 3 due (from `CategorisationStates`, FR-034, FR-039, FR-055, FR-056), and tries the R2
    lease for each. This covers work recorded on another instance, ML due times and resume after a crash
    or restart (FR-063, SC-010).
  - **When a lease is taken**: the poll takes only a free or expired lease. A live, non-overdue lease is
    replaced (FR-054) only by a write path's signal, or by the poll when the user has a work item with an
    `Id` above the running run's `RunWorkItemId`, or when stage 3 is due and the running run's
    `RunIncludesStage3` is false; the replacing run does `Keys` items, then stage 3, then resumes `Account`
    and `All` items from their resume points (SC-006). Work and stage 3 that the running run already took
    never replace it.
  - **Order of work in a run**: `Keys` items first (FR-043, SC-005), then `Account` and `All` items, each
    continuing after its stored resume point (with stage 3 due, stage 3 comes between them: see Stage 3
    scope). Each batch commit advances the resume point of the item it
    worked on, so a run that replaces a stopped one continues where that run stopped (FR-062).
  - **Stage 3 scope**: a run with stage 3 due (scheduled, overdue or `ScoringPending`) does its `Keys`
    items first, then takes every Unallocated or `Ml` transaction of the user through stages 1–3, newest
    first, in batches of 500 (FR-004, FR-035, FR-036), then continues its `Account` and `All` items from
    their resume points (SC-006). Stage 3 has no resume point: a stopped stage 3 run starts again from the
    newest. A failed stage 3 is retried and then skipped per [data-model.md](data-model.md)
    `Stage3FailedAttempts`, so it never blocks the `Account` and `All` items after it (FR-064).
  - **Overdue lease**: a run that finds an overdue run holding the lease leaves its work recorded. The
    overdue run re-reads pending work after releasing its lease, so nothing is stranded (FR-055).
- **Rationale**: No new infrastructure. The poll is one indexed query per instance, not per user. The
  database is already the source of truth (work items, revisions), so a missed wake-up only delays work by
  up to 5 seconds and never loses it.
- **Alternatives considered**:
  - Service Bus or RabbitMQ: new infrastructure, rejected by the user for now.
  - Redis pub/sub: new infrastructure, and it does not deliver work again after a crash.

## R5. Budget page refresh across instances (FR-071, FR-066)

- **Unknown**: A run can finish on a different instance from the one holding the user's browser
  connection, and the app has no push channel.
- **Decision**: Server-Sent Events.
  - **The stream**: `GET /api/budget-review/events` (`TypedResults.ServerSentEvents`, in the authorised
    budget-review group) sends `categorised` events whose data and event id are the user's
    `CategorisationStates.ViewRevision`.
  - **One watcher per instance**: `BudgetEventsHub` keeps this instance's open streams.
    - Same instance: a run raises an in-process event as it bumps the revision, and the hub forwards it
      at once.
    - Other instances: while any stream is open, the hub reads `ViewRevision` for every connected user in
      one query each second and pushes the ones that rose.
  - **Keeping streams healthy**: a comment line every 15 seconds keeps proxies from closing the stream.
    Response compression is off for the stream.
  - **Reconnects**: the browser's `EventSource` reconnects itself and sends `Last-Event-ID`; the server
    answers with the current revision when it is newer.
- **Rationale**:
  - Cross-instance refresh within about 1 second (SC-005), with one query per instance each second however
    many users are connected.
  - Same-instance changes are pushed at once.
  - Identity cookie authentication works with same-origin `EventSource`.
- **Alternatives considered**:
  - Polling an endpoint from the browser: one request per open page per second.
  - SignalR: scaling out needs a backplane or Azure SignalR Service (new infrastructure).

## R6. Direction-limited ML predictions (FR-006, FR-030, FR-033, FR-036)

- **Unknown**: FR-031 asks for one classifier per user, but FR-030 limits each prediction to categories
  with at least 5 learning signals in the transaction's own direction.
- **Decision**: One model per user, trained on both directions (direction stays a feature, FR-032).
  `MlActivation` returns the eligible categories per direction. Scoring takes the model's probabilities
  unchanged and picks the most probable eligible category for the transaction's direction; no eligible
  category, or a probability below the threshold, leaves it Unallocated. Calibration (FR-033) and
  retention (FR-036, "the category stays eligible") apply the same rule to the cross-checked predictions.
- **Rationale**: Probabilities are not renormalised over the eligible set, so confidence is never inflated
  by removing classes, and calibration measures exactly the rule that scoring applies.
- **Alternatives considered**: one model per direction (a second model for a direction that has almost no
  signals, against FR-031); renormalising over eligible categories (raises confidence the model did not
  give).
