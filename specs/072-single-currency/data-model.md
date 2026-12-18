# Data Model: Single Currency

Rules and behaviour are in `spec.md`; this file holds fields and constraints only.

## Account (`Accounts`)

| Change | Detail |
|---|---|
| Drop column | `CurrencyCode` |
| Drop constraint | `CK_Accounts_SupportedCurrency` |
| Unchanged | every other column, index and relationship |

## Asset (`Assets`)

| Change | Detail |
|---|---|
| Drop column | `CurrencyCode` |
| Drop constraint | `CK_Assets_SupportedCurrency` |
| Unchanged | every other column, index and relationship; valuation values |

## Amounts (all stored decimals)

No column type or value changes. Transactions, balances, available balances, valuations and mortgage figures keep their stored values (FR-005). The rule for new values is at most 2 decimal places, in the domain validators and the web entry fields.

## Audit (`Audit`)

No change. Existing rows that name a currency stay as written. The migration does not read or write this table.

## Migration `<timestamp>_SingleCurrency`

- **Up**: drop both check constraints, then both columns. No data is moved or converted.
- **Down**: re-add `CurrencyCode NOT NULL DEFAULT 'AUD'` to both tables, with the original types (`Accounts` `varchar(3)`, `Assets` `nvarchar(3)`), and recreate both checks. The original codes are lost: after a rollback every account and asset reads AUD. Restore from a pre-deployment backup if the original codes are needed.
- **Test** (provider-backed, sibling of `tests/Clutch.API.Tests/Integration/Persistence/AssetsMigrationTests.cs`): seed accounts and assets in AUD, USD and JPY with transactions, valuations and audit rows; migrate; assert the columns and checks are gone, every row and amount is unchanged, and audit rows are byte-identical.
- **Seed**: `.specify/tools/test-seed-data.ps1` sets no currency; the `speckit-clutch-seed-check` hook confirms after implement.
