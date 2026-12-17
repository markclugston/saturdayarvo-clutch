# Contract: Audit Entries (changes to 074)

Changes to `specs/074-categorisation-engine/contracts/audit.md`; everything else there stays.

## TransactionAutoCategorise (FR-023, FR-050)

```text
Transaction {Description} ({yyyy-MM-dd}, {Amount}) was categorised automatically from {OldPath} to {NewPath}
by {stage}: {evidence}. Confidence {percent}%.{trigger}
```

| `{stage}` | `{evidence}` |
|---|---|
| `exact matching` | `all {n} decisions for this description name this category` and, when signals were set aside, `; {k} older than 13 months set aside` |
| `merchant matching` | `all {n} decisions for merchant {MerchantKey} name this category`, with the same set-aside suffix |
| `ML model {ModelVersion}` | `confidence {0.000}` (the weighted probability) |
| `re-evaluation` (returned to Unallocated) | `not certain`, `no evidence`, `ML confidence {0.000} below {threshold}`, `ML inactive`, `no eligible category` |

- `{percent}`: the confidence as shown (`ConfidencePercent`); the sentence ` Confidence {percent}%.` is
  omitted for a return to Unallocated.
- `{trigger}`: ` During a full relearn.` for changes made by a relearn run; empty otherwise.
- `description ambiguous` and `merchant ambiguous` are no longer written; past rows keep them (AUD-001).
- A confidence-only update writes no entry: the allocation did not change.
