# Contract: GET /api/balance-sheet (line item change)

Additive. Everything else in the response is as in 064.

```jsonc
// BalanceSheetLineItem: each entry of sheets[].assets and sheets[].liabilities
{
  "kind": "asset" | "savings" | "account",
  "id": "3f2a…-uuid" | null,   // NEW: asset id (asset), account id (account), null (savings)
  "name": "Property",
  "amount": "850000.00"
}
```

Web schema (`lib/api/schemas.ts`, `BalanceSheetLineSchema`):

```ts
id: z.string().uuid().nullable()
// refine: kind 'savings' ⇔ id === null
```
