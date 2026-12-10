# Contract: GET /api/dashboard/cash-at-bank-delta (narrowed)

Auth, `asOf` rule and status codes unchanged. The body keeps only `charts`:

```json
{ "charts": [{ "currencyCode": "AUD", "months": [{ "month": "2026-11", "total": "12000.00", "delta": "-300.00" }] }] }
```

`netPositions` and `assetNetPositions` are no longer returned (data-model.md). Client: `CashAtBankDeltaSchema = z.object({ charts: z.array(CashDeltaChartSchema) })`.
