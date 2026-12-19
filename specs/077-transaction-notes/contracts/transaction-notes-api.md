# Contract: Transaction Notes API

All endpoints are in the authorised `/api/budget-review` group (small JSON body limit, CSRF as its siblings). Errors are ProblemDetails (`src/Clutch.API/Api/ProblemDetails/`). Fields and rules: [../data-model.md](../data-model.md).

## Note shape

```json
{ "id": "guid", "coverage": "Description | Merchant | Transaction", "text": "string (FR-007)", "version": 1 }
```

## `GET /api/budget-review/transactions` (changed)

Each item gains:

```json
{
  "notes": [ /* Note, Description or Transaction first, then Merchant */ ],
  "noteCoverages": [ "Description", "Merchant" ]
}
```

`noteCoverages` lists every coverage the transaction may hold (data-model "Coverage offered"), whether or not a note exists for it.

## `POST /api/budget-review/notes`

Request:

```json
{ "transactionId": "guid", "coverage": "Description | Merchant | Transaction", "text": "string" }
```

| Result | When |
|---|---|
| 201 + Note | Added |
| 400, `errors.transactionId` | Missing or not a GUID |
| 400, `errors.coverage` | Missing, unknown, or not offered for this transaction |
| 400, `errors.text` | Missing, blank after trimming, or over the FR-007 limit |
| 400, field named | Any field of the wrong JSON type (`JsonBody.cs`) |
| 404 | Transaction not found or not the caller's |
| 409, reload message | A note already exists for this coverage and key |

## `PUT /api/budget-review/notes/{noteId}`

Request:

```json
{ "text": "string", "version": 1 }
```

| Result | When |
|---|---|
| 200 + Note | Text saved, version increased |
| 204 | Text blank after trimming: note removed |
| 400, `errors.text` | Missing or over the FR-007 limit |
| 400, `errors.version` | Missing or not a whole number of at least 1 |
| 409, reload message | Note not found for the caller, or its version differs |

A note of another user is treated as not found (409 here, since it may have been removed), revealing nothing about it. The 409 reuses the mortgage changed-problem pattern (`src/Clutch.API/Application/Mortgages/MortgageService.cs`) with note wording.
