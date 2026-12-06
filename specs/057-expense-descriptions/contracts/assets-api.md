# Contract: Assets API Changes

Changes `specs/056-asset-multiple-accounts/contracts/assets-api.md`; everything else is unchanged.

## Schemas

```text
ExpenseAccount { accountId: uuid, descriptions: string[] /* entry order, 0..5 */ }
```

- `AssetDetail.expenseAccounts`, `EditLease.asset`, the PUT body and the PUT response carry the new field.
- On PUT an absent `descriptions` means none, as for income. The UI always sends it.
- Wrong JSON types are named through `JsonBody`: `expenseAccounts[i].descriptions`, `expenseAccounts[i].descriptions[j]`.

## Validation (server; the UI enforces the same rules and messages)

| Field key | Message |
|---|---|
| `expenseAccounts[i].descriptions` | more than 5: "Add up to 5 descriptions per account" |
| `expenseAccounts[i].descriptions[j]` | blank "Enter a description"; over 100 "Enter a description of up to 100 characters"; identifier "Remove account and card numbers from the description"; a later case-insensitive repeat within the entry "This description is already in the list" |

- Identical to the `incomeAccounts[i].descriptions…` rules and messages (FR-007).
- Ordering of checks, edit-lease behaviour and non-echoing messages as 056.

## Account delete (`DELETE /api/accounts/{id}`)

- Response unchanged. An expense entry leaves every asset with its descriptions; other entries keep their order.
