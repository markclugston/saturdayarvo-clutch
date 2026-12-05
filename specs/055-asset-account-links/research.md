# Research: Asset Account Links

## R1 Clearing links on account delete

- **Decision**: Both FKs `Assets → Accounts` use `NO ACTION`. `AccountService.DeleteAsync` clears them with one `ExecuteUpdate` on `Assets` (income and expense separately set to null where equal to the account) before deleting the account, as it unlinks mortgages, and adds `Assets unlinked: {ids|none}` to the `AccountDelete` audit text.
- **Rationale**: SQL Server refuses two cascading (`SET NULL`) FKs from one table to the same parent (multiple cascade paths). The explicit update keeps FR-010 in one transaction; the FK still stops any row pointing at a missing account (SC-004).
- **Alternatives**: one `SET NULL` FK plus trigger (no triggers in the code base); no FK (loses SC-004 enforcement).

## R2 Lock order: asset save vs account delete

- **Decision**: Keep both existing orders: Save locks the asset (`LockAssetAsync`) then checks account ownership with `AccountService.GetOwnedAsync`; Delete locks the account then updates assets. A crossing deadlock is retried by the configured `EnableRetryOnFailure` strategy that already wraps both transactions. An FK violation (SQL 547) at Save, from an account deleted after the check, maps to the field error for that account.
- **Rationale**: Mirrors the mortgage account link (`MortgageService`), which has the same order. Both bodies already run inside `CreateExecutionStrategy().ExecuteAsync` and clear the change tracker, so a retry is safe.
- **Alternatives**: locking linked accounts before the asset in Save (adds account row locks that interfere with import leases on `Accounts.ActiveImportId`).

## R3 Description storage and comparison

- **Decision**: Child table `AssetIncomeDescriptions` (`data-model.md`), cascade-deleted with the asset, ordered by `Position`. Case-insensitive uniqueness uses `NameKey.For` (server) and `nameKey.ts` (browser), stored as `DescriptionKey` under a unique index `(AssetId, DescriptionKey)`. Save replaces the asset's rows when the list differs.
- **Rationale**: Reuses the established "differs only by letter case" rule and its parity; the index backs the rule against races.
- **Alternatives**: JSON column (no index for uniqueness; harder query review).

## R4 Account list and names

- **Decision**: The selects use the existing GET `/api/accounts` (`getAccounts`, query key `['accounts']`). An account's name is its `description`; options read `"{description} ({currencyCode})"`, sorted with `localeCompare(..., { sensitivity: 'base' })` as `LoanDetailsForm` does. Once the list has loaded, a stored id not in it shows and is sent as none; while the list is unavailable the stored ids are sent unchanged (`contracts/cash-flow-rules-ui.md`).
- **Rationale**: No new endpoint; same ordering as the mortgage account select.
- **Alternatives**: a new asset-scoped accounts endpoint (unrequested).
