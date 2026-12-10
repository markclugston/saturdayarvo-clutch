# Contract: Balance Sheet API (trend item change)

`GET /api/balance-sheet?asOf=yyyy-MM-dd` is unchanged (auth, `asOf` rule, errors, other fields: `specs/064-balance-sheet/contracts/balance-sheet-api.md`) except each `trend` item:

```jsonc
"trend": [
  { "month": "2025-11", "totalAssets": null, "totalLiabilities": null, "netPosition": null },
  { "month": "2025-12", "totalAssets": "3020000.00", "totalLiabilities": "1260000.00", "netPosition": "1760000.00" }
]
```

- `totalAssets`, `totalLiabilities`: additive; strings in the currency's minor units, as `latest`. Null together with `netPosition` for a month before the currency's first data (field rules: [data-model.md](../data-model.md)).
- The last item's three amounts equal `latest`'s.
- Property order in each item: `month`, `totalAssets`, `totalLiabilities`, `netPosition` (endpoint test checks the names).
