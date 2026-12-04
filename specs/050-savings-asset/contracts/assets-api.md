# Contract: Assets API Changes

Base contract: `specs/029-asset-register/contracts/assets-api.md`. Routes, auth, edit leases and error format are unchanged except as below.

## `GET /api/assets` response

```jsonc
{
  "assets": [
    {                                   // Savings rows first, one per currency (data-model.md), ordered by code
      "id": null,
      "isSystem": true,
      "name": "Savings",
      "description": null,
      "currencyCode": "AUD",
      "latestValuation": { "value": 3500.00, "valuationDate": "2026-12-04" } // date null when no account counts
    },
    {                                   // user assets as before, created order
      "id": "3f0c…",
      "isSystem": false,
      "name": "House",
      "description": "…",
      "currencyCode": "AUD",
      "latestValuation": { "value": 10000.00, "valuationDate": "2026-11-30" }
    }
  ],
  "totals": [ { "currencyCode": "AUD", "totalValue": "13500.00" } ] // includes each Savings line once (FR-004)
}
```

- `totals` covers every currency with a Savings line or an asset, so it is never empty.
- Nothing about individual accounts is returned (SEC-003).

## Validation additions (POST and PUT, key `name`)

Rules and messages: [data-model.md](../data-model.md) "Asset (changed)". Returned as the existing 400 `AssetProblems.Invalid`. A unique-index violation from a concurrent save returns the same duplicate-name error.

## Savings is not addressable

Savings has no id, so PUT, DELETE, `/edits`, `/edit-status` and `/active-edit` cannot target it; any id that is not one of the user's stored assets returns the existing 404 `AssetNotFound` (research R2).

## Client schema

`src/clutch-web/src/lib/api/schemas.ts`: `AssetListItemSchema` becomes a discriminated union on `isSystem` — `false`: as today plus `isSystem`; `true`: `id: null`, `name: "Savings"`, `description: null`, `latestValuation.value` ≥ 0 (no 999,999,999,999.99 cap), `valuationDate` nullable.
