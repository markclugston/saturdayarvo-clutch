# API Contract Changes: Single Currency

Only changes are listed. Every other field, status code and error shape stays as it is in the code (`src/clutch-web/src/lib/api/schemas.ts` is the client copy and changes to match). Amount strings are invariant decimals with at most 2 decimal places.

## Removed

| Endpoint / field | Note |
|---|---|
| `GET /api/currencies` | Removed (404). The import amount formats move to `features/imports/importNumberFormat.ts`. |
| `currencyCode` in `POST /api/accounts` and `POST`/`PUT /api/assets` bodies | No longer read; a body that still sends it is accepted and the property ignored. Error key `currencyCode` is never returned. |
| `currencyCode` in responses | Removed from: account (`GET /api/accounts`, `GET /api/accounts/{id}`, `POST /api/accounts`), asset list item, asset detail (and edit lease `asset`), import review, period balances, asset net position item. |

## Reshaped (per-currency arrays become one value)

| Endpoint | Before | After |
|---|---|---|
| `GET /api/assets` | `{ assets: [...], totals: [{ currencyCode, totalValue }] }` | `{ assets: [...], totalValue: string }` — `assets` has at most one Savings row (`isSystem: true`). |
| `GET /api/dashboard/cash-at-bank-delta` | `{ charts: [{ currencyCode, months }] }` | `{ months: [{ month, total, delta }] }` |
| `GET /api/balance-sheet` | `{ month, sheets: [{ currencyCode, latest, prior, assets, liabilities, trend }] }` (min 1) | `{ month, latest, prior, assets, liabilities, trend }` — always present, zeroed when no data, as the old default sheet was. |
| `GET /api/dashboard/properties` | each asset item's `months` counts only accounts in the asset's currency | every linked income and expense account counts (spec FR-006); item shape otherwise unchanged apart from `currencyCode` removed. |

## Validation messages (server, matched by the UI)

| Field | Rule | Message |
|---|---|---|
| `amount` (available balance), `valuations[i].value`, transaction amount and balance | more than 2 decimal places | `Enter at most 2 decimal places` |
| Import `Amount`, `Debit`, `Credit`, `Balance` | anything but a number, including a currency code or symbol | existing `InvalidAmount` refusal, row and field named |

The `CurrencyMismatch` and `InvalidCurrency` import codes are no longer produced.
