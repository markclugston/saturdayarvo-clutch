# Data Model: Account Available Balances

## AvailableBalance (new, `Domain/Accounts/`)

| Field | Type | Constraints |
|---|---|---|
| `Id` | `Guid` | Primary key, generated in the domain (`ValueGeneratedNever`). |
| `AccountId` | `Guid` | Required; foreign key to `Accounts.Id`, same delete behaviour as `Transactions.AccountId`. |
| `BalanceDate` | `DateOnly`, column `date NOT NULL` | Required; not later than the latest date anywhere (UTC+14, as `AssetValidator`). Unique per account (FR-011). |
| `Amount` | `decimal`, column `decimal(18,2) NOT NULL` | Required; may be zero or negative; from −999,999,999,999.99 to 999,999,999,999.99; at most the account currency's minor units (`Currency.MinorUnits`). |

Invariants and validation (`AvailableBalanceValidator`, pure, beside `AccountDescriptionValidator`):

- Input `balanceDate` (string `yyyy-MM-dd`) and `amount` (decimal); one error per field key, in [contracts/available-balances.md](contracts/available-balances.md).
- Account ownership is checked by the service before validation; the currency comes from the account, never from the request.
- No update operation: entries are created and deleted only.

## Table `AccountAvailableBalances`

- Index `IX_AccountAvailableBalances_AccountId_BalanceDate`: unique on (`AccountId`, `BalanceDate`), including `Amount`. Serves FR-011 and the newest-first list (FR-009).
- A race on the same date surfaces as a unique violation (SQL 2601/2627) and returns the same date field error, as `CategoryNodeService.IsUniqueViolation` does.

## Audit (existing `Audits` table, AUD-001)

| Event code | When | Description text |
|---|---|---|
| `AvailableBalanceCreate` | Entry saved | "Available balance {yyyy-MM-dd} {amount} {currency} was added to account {account description}." |
| `AvailableBalanceDelete` | Entry deleted | "Available balance {yyyy-MM-dd} {amount} {currency} was deleted from account {account description}." |

Written in the same `SaveChangesAsync` as the change; append-only.

## Migration

- `<timestamp>_AddAccountAvailableBalances`: create the table, foreign key and unique index.
- Rollback: drop the table (data recorded by this feature only). Backfill: none.
