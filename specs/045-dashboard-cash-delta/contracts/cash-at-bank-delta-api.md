# Contract: Cash At Bank Delta API

`GET /api/dashboard/cash-at-bank-delta?asOf=yyyy-MM-dd`

- Requires sign-in; reads only the caller's accounts. No request body.
- `asOf`: required; rules in [research.md](../research.md) R1.

## 200 OK

Superseded by 046 FR-013: both `accounts` arrays are no longer returned. A chart is `currencyCode` and `months`; a month is `month`, `total` and `delta`.

```json
{
  "charts": [
    {
      "currencyCode": "AUD",
      "accounts": [ { "id": "guid", "description": "string" } ],
      "months": [
        {
          "month": "2026-11",
          "total": "150.00",
          "delta": "50.00",
          "accounts": [
            { "accountId": "guid", "availableBalance": "string | null", "balance": "string | null" }
          ]
        }
      ]
    }
  ]
}
```

- Amounts are invariant-culture decimal strings with the currency's minor units (as `PeriodBalanceService.cs`).
- `months` oldest first; `months[].accounts` has one entry per chart account, in `accounts` order.
- `charts` is empty when the user has no accounts. A chart with no months means fewer than two month ends have data.
- Derivations: [data-model.md](../data-model.md).

## Errors (ProblemDetails, existing format)

| Status | When |
|--------|------|
| 400 | `asOf` missing, not a valid `yyyy-MM-dd` date, or outside the allowed window; `errors.asOf` names why. |
| 401 | Not signed in. |
