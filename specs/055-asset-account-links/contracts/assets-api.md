# Contract: Assets API Changes

Extends `specs/029-asset-register/contracts/assets-api.md`; everything not listed here is unchanged.

## Schemas

```text
AssetDetail   { ...existing,
                incomeAccountId: uuid|null,
                expenseAccountId: uuid|null,
                incomeDescriptions: string[] /* entry order, 0..20 */ }
AssetInput    unchanged for POST (rule fields are not read; a new asset has no rules)
PUT body      AssetInput + editId +
              { incomeAccountId?: uuid|null, expenseAccountId?: uuid|null, incomeDescriptions?: string[] }
```

- On PUT an absent or null account field means no link; an absent `incomeDescriptions` means none. The UI always sends all three.
- A wrong JSON type names its field through `JsonBody` (`incomeAccountId`, `expenseAccountId`, `incomeDescriptions`, `incomeDescriptions[i]`).
- `EditLease.asset` and the PUT response carry the new `AssetDetail` fields.

## Validation (server; the UI enforces the same rules except ownership)

| Field key | Message |
|---|---|
| `incomeAccountId`, `expenseAccountId` | not a GUID, not owned by the caller, or deleted before the save commits (FK refusal, research R2): "Choose one of your accounts" |
| `incomeDescriptions` | more than 20: "Add up to 20 descriptions" |
| `incomeDescriptions[i]` | blank: "Enter a description"; over 100: "Enter a description of up to 100 characters"; identifier: "Remove account and card numbers from the description"; a later case-insensitive repeat: "This description is already in the list" |

- Format checks run before any write with the other field checks; ownership is checked once the edit is claimed, as the currency check is, and a refusal leaves the edit active.
- Messages never repeat the submitted text.

## Account delete (`DELETE /api/accounts/{id}`)

- Response unchanged. Assets linked to the account keep everything except that link (FR-010, research R1).
