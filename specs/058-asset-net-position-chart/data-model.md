# Data Model: Asset Net Position Chart

No schema change. Everything below is calculated per read from existing rows: `Asset`, `AssetIncomeAccount(+Description)`, `AssetExpenseAccount(+Description)`, `AssetValuation`, `Account`, `Transaction` (`src/Clutch.API/Domain/`).

## Calculation inputs (`Domain/Dashboard/AssetNetPosition.cs`)

| Record | Fields | Source |
|---|---|---|
| `NetPositionAssetRules` | `AssetId`, `Name`, `CurrencyCode`, `IncomeAccounts`, `ExpenseAccounts` | owned assets; each linked account as (`AccountId`, `CurrencyCode`, `Descriptions`) |
| `NetPositionTransaction` | `AccountId`, `Date`, `Description`, `Amount` (≥ 0), `Direction` | transactions on linked accounts dated before the first day of `asOf`'s month |
| `NetPositionValuation` | existing record (`AssetId`, `ValuationDate`, `Value`) | all valuations of qualifying assets |

## Qualifying test (FR-001, FR-002)

An asset gets a card only when, counting only linked accounts whose currency equals the asset's:
- at least one income account and at least one expense account remain, and
- every account id in both lists has expense descriptions (stored data from before FR-013 may not), and
- every remaining income account has at least one description (stored data from before FR-003; spec edge case).

Linked accounts in another currency are dropped before the test and from every amount.

## Matching (FR-004)

- A transaction matches its account's rule when the account has no descriptions (expense only), or its `Description` contains any description, `StringComparison.OrdinalIgnoreCase`.
- Per matching transaction, by side:

| Linked as | Direction | Counts as |
|---|---|---|
| Income account (always has descriptions) | Incoming (deposit) | income + Amount |
| Income account | Outgoing | nothing |
| Expense account with descriptions | Outgoing (withdrawal) | expense + Amount |
| Expense account with descriptions | Incoming | nothing |
| Expense account with no descriptions (a loan account) | Incoming | expense + Amount |
| Expense account with no descriptions | Outgoing | nothing |

A month's expense is never negative.

When one account is linked as both income and expense, a transaction the income entry matches counts once, as income; the expense entry counts only the transactions the income entry does not match.

## Asset Net Position Month

| Field | Rule |
|---|---|
| `Month` | first day of the month; from the first month with any matching transaction to the month before `asOf`'s, none skipped (FR-006) |
| `Income` | sum for the month; 0 when none (FR-005) |
| `Expense` | sum for the month; 0 when none |
| `Position` | sum of (Income − Expense) over this and every earlier month |

## Asset Net Position (one per qualifying asset)

| Field | Rule |
|---|---|
| `Name`, `CurrencyCode` | the asset's |
| `LatestValuation` | the valuation with the latest `ValuationDate` (value, date), or none |
| `Debt` | sum over expense accounts with no descriptions of `min(latest balance on or before asOf, 0)`; 0 when none; zero or less (FR-014) |
| `Months` | as above; empty when no transaction matches (empty state) |

Ordered by `Name` with `StringComparer.OrdinalIgnoreCase`, then `StringComparer.Ordinal`.

## Edit Asset save rules (FR-003, FR-013)

Added to `AssetValidator` and `assetCashFlowRules.ts`; keys and messages in `contracts/assets-api.md`. Nothing stored is migrated.
