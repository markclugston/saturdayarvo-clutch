# Contract: Dashboard Response Addition

`GET /api/dashboard/cash-at-bank-delta?asOf=yyyy-MM-dd` — route, auth, `asOf` validation and errors unchanged (`src/Clutch.API/Api/Endpoints/DashboardEndpoints.cs`).

The response gains one property; `charts` and `netPositions` are unchanged.

```jsonc
{
  "charts": [ /* unchanged */ ],
  "netPositions": [ /* unchanged */ ],
  "assetNetPositions": [               // qualifying assets only, ordered by name (data-model.md)
    {
      "name": "Rental Unit",           // the asset's name exactly
      "currencyCode": "AUD",           // ^[A-Z]{3}$
      "latestValuation": {             // null when the asset has no valuation
        "value": "420000.00",          // ≥ 0
        "valuationDate": "2026-09-01"  // yyyy-MM-dd
      },
      "debt": "-200000.00",            // ≤ 0; no-description expense accounts' latest balances
      "months": [                      // oldest first; empty when nothing matches
        { "month": "2026-10", "position": "-500.00", "income": "0.00", "expense": "500.00" },
        { "month": "2026-11", "position": "700.00", "income": "2000.00", "expense": "800.00" }
      ]
    }
  ]
}
```

- Amounts are signed and formatted as `charts` amounts are (`CashAtBankDeltaService.AmountFormatter`), invariant culture.
- No ids, account names, descriptions or transactions (FR-011). Only the signed-in user's assets.
- Empty list when no asset qualifies.

## Client schema

`src/clutch-web/src/lib/api/schemas.ts`: `CashAtBankDeltaSchema` gains `assetNetPositions`, an array of `AssetNetPositionSchema` (`name` non-empty string, `currencyCode` `CurrencyCodeSchema`, `latestValuation` nullable object with `value` `SignedAmountSchema` and `valuationDate` the existing date pattern, `debt` `SignedAmountSchema`, `months` with the existing month pattern and `SignedAmountSchema` amounts). Export `type AssetNetPosition`.
