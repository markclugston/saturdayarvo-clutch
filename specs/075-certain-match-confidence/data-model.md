# Data Model: Certain Matches And Allocation Confidence

Behaviour is in [spec.md](spec.md); this file holds fields and constraints only. Everything in
`specs/074-categorisation-engine/data-model.md` not named here stays as it is. One migration,
`CertainMatchConfidence`.

## Transactions (changed)

| Column | Type | Rules |
|---|---|---|
| `AutomaticConfidence` | `decimal(5,4)` null | 0.0000–1.0000 (check constraint). Null unless `AllocationSource = 'Automatic'` (check constraint `AutomaticConfidence IS NULL OR AllocationSource = 'Automatic'`). `1.0000` exactly when `AutomaticStage` is `Exact` or `Merchant`; the weighted probability when `Ml` (FR-021). Written with every automatic allocation change and by a confidence-only update (plan.md Design); cleared by every manual change and by return to Unallocated. |

Domain: `Transaction.TryAllocateAutomatically(categoryId, stage, confidence, now)`; `AllocateManually` and
Unallocated clear the confidence. No new index: the Budget list reads it by the existing month query.

## CategorisationStates (changed)

| Column | Type | Rules |
|---|---|---|
| `AgeRuleCheckedOn` | `date` null | Last day the age rule check (FR-007) recorded its `Keys` items for the user; null = never, treated as release day. Set by that check and by a full relearn that ends `Completed`. |
| `RunIsRelearn` | `bit` not null, default 0 | True while the leased run is a full relearn; the poll and signal never replace such a lease (FR-048). Cleared with the lease, or when the poll fails an orphaned relearn (FR-049). |
| `RelearnRevision` | `bigint` not null, default 0 | +1 in every database transaction that changes the user's `CategorisationRelearns` row; read by `BudgetEventsHub` with `ViewRevision` and pushed as the `relearn` event ([contracts/api.md](contracts/api.md)). |

## CategorisationRelearns (new, at most one row per user)

The latest full relearn. Not audit data: replaced by the next start.

| Column | Type | Rules |
|---|---|---|
| `OwnerUserId` | `nvarchar(450)` PK | FK to users, cascade delete. |
| `RelearnId` | `uniqueidentifier` | New per start; the run's `RunId` while it holds the lease. |
| `State` | `varchar(16)` | `Waiting`, `Running`, `Cancelling`, `Completed`, `Cancelled`, `Failed` (check constraint). Allowed changes: `Waiting` → `Running` or `Cancelled`; `Running` → `Cancelling`, `Completed` or `Failed`; `Cancelling` → `Cancelled`, `Completed` or `Failed`. Every change is a conditional update on the state read. A new start replaces the row only when its state is `Completed`, `Cancelled` or `Failed`. |
| `Phase` | `varchar(16)` null | `Relearning`, `Checking`, `Reallocating` (check constraint); null while `Waiting`. |
| `MlSkipped` | `bit` not null, default 0 | Phase 1 skipped because ML is inactive (FR-042). |
| `Done` | `int` not null, default 0 | In `Relearning`: training steps done; in `Reallocating`: transactions in committed batches, written in each batch's database transaction (FR-046). Reset to 0 at each phase start. |
| `Total` | `int` not null, default 0 | In `Relearning`: 6 (5 folds and the final fit); in `Reallocating`: transactions to reallocate, counted by the Checking phase. `Done <= Total` is not constrained: rows imported during the run may be added to a later batch. |
| `Skipped` | `int` not null, default 0 | Transactions in batches finally skipped (074 FR-064); shown at the end (FR-047). |
| `RequestedAtUtc` | `datetimeoffset` | Start press. |
| `StartedAtUtc` | `datetimeoffset` null | When it took the lease. |
| `HeartbeatAtUtc` | `datetimeoffset` null | Touched at every progress change and every 5 s for the whole run (SC-008). |
| `CancelRequestedAtUtc` | `datetimeoffset` null | Set with `Cancelling`. |
| `EndedAtUtc` | `datetimeoffset` null | Set with `Completed`, `Cancelled` or `Failed`. |
| `ResumeAfterDate`, `ResumeAfterId` | `date`, `uniqueidentifier` null | Reallocation cursor within the run (newest first, as 074 `All` items); never used after a restart (FR-049). |

Index: none beyond the primary key. The poll's candidate filter adds users whose
`CategorisationRelearns` row is `Waiting`, `Running` or `Cancelling` (by primary key), so waiting and
orphaned rows are found.

Domain: `CategorisationRelearn` with `Start(now)`, `TryCancel(now)`, `BeginPhase(phase, total)`,
`Advance(done)`, `End(outcome, now)`, each refusing a change the state table above does not allow.

## Learning signal (in memory)

`LearningSignal` gains `TransactionId` (leave-one-out, FR-012) and `Amount` (FR-010), read by
`EvidenceReader`'s existing projections.

## Migration and release (FR-030, OPS-001)

- **Up**: adds the columns, table and constraints; sets `AutomaticConfidence = 1.0000` where
  `AutomaticStage IN ('Exact', 'Merchant')`; leaves `Ml` rows null (no confidence shows) until their release
  rescoring; adds one `All` work item and sets `ScoringPending = 1` for every `CategorisationStates` row
  (FR-030, SC-005). The new `FormatVersion` discards each stored model when stage 3 next loads it, so it
  retrains (074 FR-064).
- **Down**: drops the new table and columns. Allocations are kept; confidences, relearn history and the
  age-rule date are lost. Code of 074 then reads allocations as before.
