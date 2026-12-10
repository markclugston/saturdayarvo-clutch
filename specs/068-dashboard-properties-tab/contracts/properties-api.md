# Contract: GET /api/dashboard/properties

Group `/api/dashboard`, `RequireAuthorization`. Fields: data-model.md `PropertiesResponse`.

| Case | Status | Body |
|---|---|---|
| Signed in, valid or absent `asOf` | 200 | `{ "assets": AssetNetPosition[] }` |
| `asOf` not a valid date | 400 | ProblemDetails naming `asOf` (same as `/cash-at-bank-delta`) |
| Not signed in | 401 | — |

```json
{
  "assets": [
    {
      "name": "string",
      "currencyCode": "AUD",
      "latestValuation": { "value": "650000.00", "valuationDate": "2026-10-31" } | null,
      "months": [{ "month": "2026-11", "position": "-1200.00", "income": "2400.00", "expense": "3600.00" }],
      "debt": "-410000.00"
    }
  ]
}
```

Client schema: `PropertiesSchema = z.object({ assets: z.array(AssetNetPositionSchema) })` in `src/clutch-web/src/lib/api/schemas.ts`. Query key `['properties', asOf]`, `refetchOnMount: 'always'`.
