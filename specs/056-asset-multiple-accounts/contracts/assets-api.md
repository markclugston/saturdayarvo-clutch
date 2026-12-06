# Contract: Assets API Changes

Replaces the rule fields of `specs/055-asset-account-links/contracts/assets-api.md`; everything else is unchanged.

## Schemas

```text
IncomeAccount  { accountId: uuid, descriptions: string[] /* entry order, 0..5 */ }
ExpenseAccount { accountId: uuid }
AssetDetail    { ...existing without incomeAccountId, expenseAccountId, incomeDescriptions,
                 incomeAccounts: IncomeAccount[]   /* entry order, 0..5 */,
                 expenseAccounts: ExpenseAccount[] /* entry order, 0..5 */ }
AssetInput     unchanged for POST (rules are not read)
PUT body       AssetInput + editId + { incomeAccounts?: IncomeAccount[], expenseAccounts?: ExpenseAccount[] }
```

- On PUT an absent list means none; an absent `descriptions` means none. The UI always sends both lists. The old fields are no longer read.
- Wrong JSON types are named through `JsonBody`: `incomeAccounts`, `incomeAccounts[i]`, `incomeAccounts[i].accountId`, `incomeAccounts[i].descriptions`, `incomeAccounts[i].descriptions[j]`, and the same for `expenseAccounts` without descriptions.
- `EditLease.asset` and the PUT response carry the new `AssetDetail` fields.

## Validation (server; the UI enforces the same rules and messages except ownership)

| Field key | Message |
|---|---|
| `incomeAccounts` | more than 5: "Add up to 5 income accounts" |
| `expenseAccounts` | more than 5: "Add up to 5 expense accounts" |
| `incomeAccounts[i].accountId`, `expenseAccounts[i].accountId` | missing or null entry: "Choose an account or remove this entry"; not a GUID, not owned, or deleted before the save commits (research R3): "Choose one of your accounts"; a later repeat in the same list: "This account is already in the list" |
| `incomeAccounts[i].descriptions` | more than 5: "Add up to 5 descriptions per account" |
| `incomeAccounts[i].descriptions[j]` | the 055 messages: blank "Enter a description"; over 100 "Enter a description of up to 100 characters"; identifier "Remove account and card numbers from the description"; a later case-insensitive repeat within the entry "This description is already in the list" |

- A list over its limit is refused whole, before any entry is checked.
- Format checks run before any write; ownership runs once the edit is claimed and a refusal leaves the edit active (as 055).
- Messages never repeat the submitted text.

## Account delete (`DELETE /api/accounts/{id}`)

- Response unchanged. The account's entries leave every asset's lists, an income entry with its descriptions; other entries keep their order (research R1).
