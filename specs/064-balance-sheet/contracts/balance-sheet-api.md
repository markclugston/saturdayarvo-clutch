# Contract: Balance Sheet API

## `GET /api/balance-sheet?asOf=yyyy-MM-dd`

- Auth: required (`RequireAuthorization`); 401 without a session. Reads only the caller's accounts and assets.
- `asOf`: the browser's local date, same rule and messages as `/api/dashboard/cash-at-bank-delta` (shared `AsOfDate`). Missing or not a date → 400 `errors.asOf: ["Enter a date"]`; outside today UTC−12…UTC+14 → 400 `errors.asOf: ["Enter today's date"]`. ProblemDetails title: "The balance sheet request is invalid."
- No request body. No state change.

### 200 response

```jsonc
{
  "month": "2026-11",                 // latest completed month (yyyy-MM)
  "sheets": [                         // ≥ 1, ordered by currencyCode
    {
      "currencyCode": "AUD",
      "latest": { "month": "2026-11", "totalAssets": "3774354.94", "totalLiabilities": "1257499.19", "netPosition": "2516855.75" },
      "prior":  { "month": "2026-10", "totalAssets": "3779617.61", "totalLiabilities": "1314061.59", "netPosition": "2465556.02" },  // or null
      "assets": [
        { "kind": "asset",   "name": "Property", "amount": "2574842.80" },
        { "kind": "savings", "name": "Savings",  "amount": "126877.84" }
      ],
      "liabilities": [
        { "kind": "account", "name": "Home Loan Offset", "amount": "872416.32" }
      ],
      "trend": [                       // every month from the first data, at least 13, oldest first
        { "month": "2025-11", "netPosition": "1760000.00" },
        { "month": "2025-12", "netPosition": null }
      ]
    }
  ]
}
```

- Amounts are strings in the currency's minor units (as the Dashboard response). `latest`/`prior` reuse the Dashboard's `NetPositionMonthItem` shape. `netPosition` in `trend` is null for a month before the currency's first data.
- Browser schema: `BalanceSheetSchema` in `src/clutch-web/src/lib/api/schemas.ts`, reusing `MonthEndNetPositionSchema`; `kind` is an enum; `trend` has at least 13 items (`min(13)`).
