# Contract: Dashboard Response Addition

`GET /api/dashboard/cash-at-bank-delta?asOf=yyyy-MM-dd` — route, auth, `asOf` validation and errors unchanged (`src/Clutch.API/Api/Endpoints/DashboardEndpoints.cs`).

The response gains one property; `charts` is unchanged.

```jsonc
{
  "charts": [ /* unchanged */ ],
  "netPositions": [
    {
      "currencyCode": "AUD",            // ^[A-Z]{3}$, ordered by code
      "latest": {
        "month": "2026-11",             // yyyy-MM
        "totalAssets": "842317.56",     // ≥ 0, fixed to the currency's minor units
        "totalLiabilities": "613102.18",// ≥ 0
        "netPosition": "229215.38"      // signed
      },
      "prior": {                        // null when the month before has no data
        "month": "2026-10",
        "totalAssets": "794096.17",
        "totalLiabilities": "600663.41",
        "netPosition": "193432.76"
      }
    }
  ]
}
```

- Amounts are formatted as `charts` amounts are (`CashAtBankDeltaService.ToItem`), invariant culture.
- Nothing else is added: no account or asset ids, names or per-item amounts (FR-017).
- Empty list when no currency has month-end data.

## Client schema

`src/clutch-web/src/lib/api/schemas.ts`: `CashAtBankDeltaSchema` gains `netPositions`, an array of `NetPositionSchema` (`currencyCode`, `latest`, `prior` nullable), amounts validated with `SignedAmountSchema`, month with the existing month pattern. Export `type NetPosition`.
