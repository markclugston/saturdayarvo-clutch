# Contract: Audit Entries

Rows in the `Audit` table (AUD-001), added in the same `SaveChanges` as the change. `ActingUserId` is the
transaction's owner. Paths are category paths as `AllocationService.Paths` builds them; `Unallocated` when
none. Date and amount use the formats of `TransactionAllocate`.

## TransactionAutoCategorise (FR-081)

One per automatic change (applied, changed, returned to Unallocated).

```text
Transaction {Description} ({yyyy-MM-dd}, {Amount}) was categorised automatically from {OldPath} to {NewPath}
by {stage}: {evidence}.
```

| `{stage}` | `{evidence}` |
|---|---|
| `exact matching` | `{n} of {m} matching decisions for this description` |
| `merchant matching` | `{n} of {m} matching decisions for merchant {MerchantKey}` |
| `ML model {ModelVersion}` | `confidence {0.000}` |
| `re-evaluation` (returned to Unallocated) | the reason: `description ambiguous`, `merchant ambiguous`, `no evidence`, `ML confidence {0.000} below {threshold}`, `ML inactive`, `no eligible category` |

A category delete is the user's own action, not an automatic change (FR-081): the delete path clears its
rows without an entry here, and the engine then evaluates them like any other Unallocated row.

## TransactionAllocate (unchanged, 071)

Still written for every manual change that is not a correction.

## TransactionAllocateCorrection (FR-044)

Replaces `TransactionAllocate` when the transaction's source before the change was `Automatic` and its
category changes. A same-category confirmation (an automatic row made manual, US3 scenario 5) writes no
audit row and records no correction metric: the allocation is unchanged.

```text
Transaction {Description} ({yyyy-MM-dd}, {Amount}) was moved from {OldPath} to {NewPath},
correcting {stage}.
```

`{stage}`: `exact matching`, `merchant matching` or `ML`, from the transaction's `AutomaticStage` before
the change.

Corrections (spec Key Entities) are derived from these rows.
