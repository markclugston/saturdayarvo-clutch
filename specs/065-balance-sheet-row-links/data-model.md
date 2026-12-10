# Data Model: Balance Sheet Row Links

No stored data changes. One computed record gains a field.

## BalanceSheetLine (`Domain/Dashboard/BalanceSheet.cs`)

| Field | Type | Change | Rule |
|---|---|---|---|
| Kind | `BalanceSheetLineKind` | unchanged | |
| Id | `Guid?` | **new** | The asset's id for `Asset`, the account's id for `Account`, null for `Savings`. |
| Name | `string` | unchanged | |
| Amount | `decimal` | unchanged | |

- `Ordered` sorts by `Line.Id` in place of the separate tuple id; order is unchanged (Savings sorts as `Guid.Empty` did, FR-007).
- Ids come only from the owner-scoped rows `BalanceSheet.Calculate` already receives.

## Shown line (`clutch-web/src/features/balance-sheet/topLines.ts`)

- `ShownLine` keeps `id`; the "Other" line has `id: null`. A line is clickable exactly when `id` is not null (FR-004).
