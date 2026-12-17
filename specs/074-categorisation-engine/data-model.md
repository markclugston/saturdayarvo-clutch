# Data Model: Intelligent Transaction Categorisation Engine

Behaviour is in [spec.md](spec.md); this file holds fields and constraints only. One migration,
`CategorisationEngine`.

## Transactions (changed)

| Column | Type | Rules |
|---|---|---|
| `AllocationSource` | `varchar(16)` null | `Manual` or `Automatic` (check constraint). Null when the user set Unallocated (FR-045) or never allocated. Category delete sets `AllocationSource` and `AutomaticStage` to null and adds 1 to `AllocationVersion` on the transactions of every category in the deleted subtree, in the same database transaction as the delete (spec Edge Cases, FR-045), so the engine may categorise them again. Check constraint `AllocationSource IS NULL OR CategoryNodeId IS NOT NULL`, so a category delete that has not cleared the source fails instead of leaving a manual row with no category. The delete path first updates the subtree's `CategoryNodes` rows in that same database transaction, before it clears the transactions and removes the nodes, so a concurrent engine batch assigning into the subtree waits on its foreign-key check, fails once the delete commits, is retried and refuses the deleted category (FR-050, FR-051). A deadlock between the two always rolls back the engine batch (plan.md Execution model, write order), so the user's delete never fails because of the engine. |
| `AutomaticStage` | `varchar(16)` null | `Exact`, `Merchant` or `Ml`. Not null exactly when `AllocationSource = 'Automatic'` (check constraint). |
| `AllocationDecidedAtUtc` | `datetimeoffset` null | Set with every allocation change; the consensus order (FR-041). |
| `AllocationVersion` | `int` not null, default 0 | +1 on every allocation change, manual or automatic. Engine updates are conditional on the version and `CategoryNodeId` they read and on `AllocationSource` not `Manual` (FR-002, FR-050). |
| `DescriptionKey` | `nvarchar(max length of Description)` null | FR-010. Set at creation; null only until the release backfill runs. A row with a null key is neither evaluated nor evidence. |
| `MerchantKey` | `nvarchar(200)` null | FR-020; null is no merchant. Null never matches null: stage 2 is skipped for a null key, and a `Keys` item with a null `MerchantKey` selects by description key only. |
| `MerchantRulesVersion` | `int` not null, default 0 | Rule-set version `MerchantKey` was computed with; 0 = not computed. Rows below the current version are recomputed and re-evaluated (FR-023). |

Indexes (query review confirms against the evidence and batch queries):

- `IX_Transactions_DescriptionKey` on (`AccountId`, `DescriptionKey`, `Direction`) including
  `CategoryNodeId`, `AllocationSource`, `AllocationDecidedAtUtc`, `TransactionDate`. Leading with
  `AccountId` makes evidence seek once per account of the owner, so cost does not grow with other users'
  rows for a common key.
- `IX_Transactions_MerchantKey` on (`AccountId`, `MerchantKey`, `Direction`), filtered `MerchantKey IS NOT
  NULL`, same includes plus `DescriptionKey`.
- `IX_Transactions_AllocationSource` on (`AccountId`, `AllocationSource`) including `CategoryNodeId`,
  `TransactionDate`, `AllocationVersion`.
- `IX_Transactions_Batch` on (`AccountId`, `TransactionDate` desc, `Id` desc), filtered `DescriptionKey IS
  NOT NULL`, including `AllocationSource`, `AutomaticStage`, `CategoryNodeId`: the engine's batches pick
  their ids per owner account on it, newest first after the resume point (independent query review F1).
- `IX_Transactions_CategoryNodeId` gains `AllocationSource` as an include, so a category delete finds the
  subtree's decisions by seek (query review F4).

The last two are in a second migration, `CategorisationEngineIndexes`, added after the independent query
review.

Keys are stored because evidence is grouped over a user's whole history (SC-006) and the normaliser
cannot run in SQL.

Domain: `Transaction.AllocateManually(categoryId, now)`, `Transaction.TryAllocateAutomatically(categoryId,
stage, now)` (refuses a manual row), and `Transaction.SetKeys(descriptionKey, merchantKey, rulesVersion)`.
The 071 `Allocate` is replaced by `AllocateManually`; Unallocated clears source and stage.
`AllocateManually` changes the row when its category or its source differs: making an automatic row manual
in the same category is a change (US3 scenario 5), with no audit row ([contracts/audit.md](contracts/audit.md)).

## CategorisationStates (new, one row per user)

| Column | Type | Rules |
|---|---|---|
| `OwnerUserId` | `nvarchar(450)` PK | FK to users, cascade delete. Created on first need. |
| `SignalsRevision` | `bigint` not null | +1 per manual allocation action (a bulk action counts once, FR-055) and per learning-signal removal (category, transaction or account delete). |
| `LastSignalChangeAtUtc` | `datetimeoffset` null | Time of the latest learning-signal change: a manual allocation action or a removal (FR-034, FR-039). |
| `MlSignalsRevision` | `bigint` not null, default 0 | `SignalsRevision` the last stage 3 run started with; used only to decide whether to retrain (FR-035). Written only in the commit that completes a stage 3 run, with the value that run started with; a stopped or failed stage 3 run leaves it unchanged. |
| `ManualActionsRevision` | `bigint` not null, default 0 | +1 per manual allocation action only (a bulk action counts once); removals do not change it. |
| `MlManualActionsRevision` | `bigint` not null, default 0 | `ManualActionsRevision` the last stage 3 run started with. `ManualActionsRevision - MlManualActionsRevision` is the count of FR-055. Written only in the commit that completes a stage 3 run, with the value that run started with; a stopped or failed stage 3 run leaves it unchanged. |
| `ScoringPending` | `bit` not null, default 0 | Set when a run stops after stage 2 (FR-039) while ML is active, and by import confirm, in its `SaveChanges`, while a usable model exists, so the imported rows are scored (FR-035); cleared by a completed stage 3 run. `Stage3Schedule` treats it as stage 3 needed, scoring without retraining (FR-035). |
| `Stage3FailedAttempts` | `int` not null, default 0 | Consecutive stage 3 failures (a scoring batch or training, FR-064). Set in its own database transaction after the failed one rolls back; reset to 0 by a completed stage 3 run, a change to `SignalsRevision` or a newly stored model. |
| `Stage3RetryNotBeforeUtc` | `datetimeoffset` null | Earliest next stage 3 attempt after a failure: +1 s, +5 s, +30 s for attempts 1–3; `Stage3Schedule` treats stage 3 as not due until then. Once `Stage3FailedAttempts` reaches 4, stage 3 is logged and skipped (`batches.failed` outcome `skipped`) until the counter is reset, and runs go on to their `Account` and `All` items (FR-064). |
| `LastOverdueCompletedAtUtc` | `datetimeoffset` null | FR-056. |
| `RunId` | `uniqueidentifier` null | Current run's lease ([research.md](research.md) R2). |
| `RunIsOverdue` | `bit` not null | True while the leased run is an overdue ML run; newer runs wait (FR-055). |
| `RunIncludesStage3` | `bit` not null, default 0 | True when the leased run had stage 3 due at its start; lets the poll replace a run that did not ([research.md](research.md) R4, SC-006). |
| `RunWorkItemId` | `bigint` null | Highest `CategorisationWorkItems.Id` the leased run took; null with no lease. Only a newer item lets the poll replace a live lease ([research.md](research.md) R4). |
| `ViewRevision` | `bigint` not null, default 0 | +1 while `ViewChangesPending` is set, when a run finishes its `Keys` items (before stage 3 or any `Account` or `All` item, FR-071), when a run's stages 1–2 complete, when a run stops after its `Keys` items because no slot is free (plan.md Execution model), or when its stage 3 completes; pushed to the Budget page (FR-071, research R5). |
| `ViewChangesPending` | `bit` not null, default 0 | Set in the commit of every batch that applies a change; cleared by the `ViewRevision` bump. A run stopped by a newer run (FR-054) leaves it set, so the run that replaced it pushes the changes it saved (FR-071). |
| `RunLeaseExpiresAtUtc` | `datetimeoffset` null | 2 minutes; renewed by each batch and every 30 seconds during training ([research.md](research.md) R2). An expired lease may be taken by any instance. |

## CategorisationWorkItems (new)

Pending work, worked out from stored state (FR-063). Not audit data: deleted once a completed run covered it.

| Column | Type | Rules |
|---|---|---|
| `Id` | `bigint` identity PK | A run takes every item with `Id <=` the highest at its start and deletes those on completion. |
| `OwnerUserId` | `nvarchar(450)` | FK to users, cascade. Index (`OwnerUserId`, `Id`). |
| `Kind` | `varchar(16)` | `Keys` (immediate re-evaluation, FR-043; also a transaction delete, with the deleted signal's keys, FR-042; and, once per direction, a merchant name that rows which teach nothing add or remove and that longer names start with, FR-024), `Account` (import, FR-035), `All` (release, rules change, ML deactivation, category delete, account delete; FR-033, FR-042, FR-065). `Account` and `All` items take every non-manual transaction (Unallocated or `Automatic`) of the account or user through the full pipeline (FR-004, FR-023). |
| `Direction` | `varchar(16)` null | With `Keys`. |
| `DescriptionKey` | `nvarchar(max length of Description)` null | With `Keys`. |
| `MerchantKey` | `nvarchar(200)` null | With `Keys`. |
| `AccountId` | `uniqueidentifier` null | With `Account`; no FK (the account may be deleted first; the run then finds nothing). |
| `ResumeAfterDate` | `date` null | With `Account` and `All`: `TransactionDate` of the last transaction a committed batch covered (newest first); null = not started. Updated in that batch's database transaction ([research.md](research.md) R4). |
| `ResumeAfterId` | `uniqueidentifier` null | With `ResumeAfterDate`: that transaction's `Id`, the tie-breaker within a date. |
| `CreatedAtUtc` | `datetimeoffset` | |
| `FailedAttempts` | `int` not null, default 0 | Consecutive failures of the item's next batch (FR-064). Set in its own database transaction after the failed one rolls back; reset to 0 by the commit of any batch on the item. Shared by every instance, so a run started by the poll counts like a `retry` run. |
| `RetryNotBeforeUtc` | `datetimeoffset` null | Earliest next attempt after a failure: +1 s, +5 s, +30 s for attempts 1–3. The poll and the signal skip the item until then. Once `FailedAttempts` reaches 4, the next run skips that batch: it logs it and advances `ResumeAfterDate`/`ResumeAfterId` past the batch (`Account`, `All`) or deletes the item (`Keys`), then resets both fields. A stage 3 batch has no item; its failure fails the run, leaves the previous model and counts in `CategorisationStates.Stage3FailedAttempts` (FR-064). |

## CategorisationModels (new, at most one row per user)

| Column | Type | Rules |
|---|---|---|
| `OwnerUserId` | `nvarchar(450)` PK | FK to users, cascade. |
| `Model` | `varbinary(max)` | ML.NET model ([research.md](research.md) R3). |
| `FormatVersion` | `int` | Code's feature-pipeline version, including the merchant rule-set version (`MerchantRules.json` `version`, FR-023, FR-032); a mismatch discards the model (FR-064). |
| `ModelVersion` | `int` | +1 per stored model; written to audit entries (FR-081). |
| `TrainedAtUtc` | `datetimeoffset` | |
| `SignalsRevision` | `bigint` | Revision the stored model was trained on (diagnostics only). The retrain decision uses `CategorisationStates.MlSignalsRevision` (FR-035). |
| `ApplyThreshold` | `decimal(3,2)` | 0.90–0.99 (check constraint, FR-033). |
| `CrossCheckedPrecision` | `decimal(5,4)` | ≥ 0.97 (check constraint). |

A training run whose model fails calibration deletes the row (FR-033); a failed training run leaves it
(FR-064). Discarding an unusable model (format mismatch or failed load, FR-064) deletes the row and sets
`CategorisationStates.MlSignalsRevision` to 0 in the same database transaction, so stage 3 retrains; a
model that fails calibration does not reset it.

## Merchant rule set (embedded resources)

`Domain/Categorisation/MerchantRules.json` (`version`, payment-channel prefixes, web suffixes, state and
country codes, channel words, generic words) and `AustralianPlaceNames.txt` (one name per line, upper case).
Raising `version` is the only way to change a rule (FR-023).

## Migration and release backfill (FR-065, OPS-001)

- **Up**: adds columns, tables and indexes; sets `AllocationSource = 'Manual'` where `CategoryNodeId IS NOT
  NULL`; adds one `All` work item and one `CategorisationStates` row per user with an account, with
  `SignalsRevision = 1` and `LastSignalChangeAtUtc` = release time, so stage 3 is due for existing users
  (FR-035, FR-065).
- **Backfill** (`CategorisationBackfill`, at worker start, in batches, safe to repeat): rows with
  `MerchantRulesVersion` below current get keys; manual rows with null `AllocationDecidedAtUtc` get their
  decision time ([research.md](research.md) R1). Users with rows still missing keys or times are not run
  until they are filled. A row with a category and no source, which only an instance on the previous
  code writes, becomes `Manual` (FR-002) and is filled the same way. After the start-up pass, a user's
  run that finds such rows fills that user's (FR-063, FR-066). A run never changes a row that has a
  category and no source. An instance on the previous code that changes an `Automatic` allocation leaves
  its source as it was, so the engine may change it back; do not run old and new instances side by side.
- **Down**: drops the new tables, indexes and columns. Allocations are kept; source, stage and decision
  times are lost.
