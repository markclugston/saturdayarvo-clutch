# Contract: API

All in the authorised `/api/budget-review` group (Identity cookie), scoped to the caller's own data
(SEC-001). `POST`s need the existing CSRF header. Errors use the existing ProblemDetails form. None of
these requests has a body or query value.

## Budget transaction item (changed)

`GET /api/budget-review/transactions` items (`BudgetTransactionItem`) gain:

| Field | Type | Value |
|---|---|---|
| `allocation` | `"Manual"` \| `"Automatic"` \| `null` | The transaction's `AllocationSource`; `null` when Unallocated. |
| `confidencePercent` | integer 0–100 \| `null` | For `Automatic` only: `floor(AutomaticConfidence × 100)`, at most 99 for `Ml` (FR-021); `100` for `Exact` and `Merchant`. `null` for `Manual`, Unallocated, or an `Ml` row not yet rescored after release. |

The web schema (`features/budget/api.ts`) requires both fields.

## Relearn status

`GET /api/budget-review/relearn` → `200`:

```json
{
  "relearnId": "guid",
  "state": "Waiting | Running | Cancelling | Completed | Cancelled | Failed",
  "phase": "Relearning | Checking | Reallocating | null",
  "mlSkipped": false,
  "done": 0,
  "total": 0,
  "skipped": 0,
  "endedAtUtc": "ISO 8601 | null"
}
```

`204` when the user has never started one. Fields are those of `CategorisationRelearns`
([data-model.md](../data-model.md)); no transaction or category data.

## Start

`POST /api/budget-review/relearn` → `202` with the status body above: the new run, or the run already
`Waiting`, `Running` or `Cancelling` (FR-041: never a second run). No rate limit is added: a repeat
press while one runs changes nothing, a run holds the user's engine lease, and only one relearn runs at
a time in an instance (FR-048), so relearns cannot take up the other background slots.

## Cancel

`POST /api/budget-review/relearn/cancel` → `202` with the status body: now `Cancelling` (a `Running`
run), now `Cancelled` (a `Waiting` run, which has no batch or training to finish), or already
`Cancelling`, or already ended (the run reached a safe point first). `409` ProblemDetails, title
"No Relearn In Progress", when the user has no row.

## Event stream (changed)

`GET /api/budget-review/events` (074 `contracts/ui.md`) adds one event kind:

| Line | When |
|---|---|
| `event: relearn` `data: {relearnRevision}` | On connect when `RelearnRevision` > 0, then each time it rises |

`id:` stays the `categorised` revision, so `Last-Event-ID` keeps its 074 meaning; a reconnect always sends
the current `relearn` revision. The data is the revision only (SEC-003).
