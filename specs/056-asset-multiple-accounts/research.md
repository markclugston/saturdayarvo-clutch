# Research: Asset Multiple Accounts

Resolved from the code; each entry replaces or extends `specs/055-asset-account-links/research.md`.

## R1 Removing links on account delete (replaces 055 R1)

- **Decision**: `AssetIncomeAccounts.AccountId` and `AssetExpenseAccounts.AccountId` reference `Accounts` with `CASCADE`; `AssetIncomeAccountDescriptions` cascades from `AssetIncomeAccounts`. `AccountService.DeleteAsync` drops its `ExecuteUpdate` on `Assets`, reads the linked asset ids from both tables for the unchanged `Assets unlinked: {ids|none}` audit text, and lets the account delete remove the rows.
- **Rationale**: 055 needed `NO ACTION` only because two keys ran from `Assets` to `Accounts`. Each new table has one key to `Accounts` and one to `Assets`, both owner keys are `Restrict`, so no table has two cascade paths from one origin. Import reviews already go with the account by cascade in the same method. The key enforces SC-004 for any delete path.
- **Alternatives**: `NO ACTION` plus explicit `ExecuteDelete` (more code, same result).

## R2 Carry-over migration (FR-013)

- **Decision**: One migration `AssetMultipleAccounts`. Up creates the three tables, then copies with SQL: each non-null `Assets.IncomeAccountId` as an income entry at position 0 with its descriptions ranked by `ROW_NUMBER() OVER (PARTITION BY AssetId ORDER BY Position)` and kept where the rank ≤ 5 (positions renumbered 0–4); each non-null `Assets.ExpenseAccountId` as an expense entry at position 0. It then drops `AssetIncomeDescriptions`, the two keys, indexes and columns. Down restores the 055 shape from position-0 entries and their descriptions; other entries are lost.
- **Rationale**: Matches the clarified carry-over; ids generated with `NEWID()`; `DescriptionKey` copied as stored. Lossy Down recorded for the migration review (OPS-001).
- **Alternatives**: carry-over in application code at start-up (runs more than once, outside the migration review).

## R3 Saving the lists (replaces 055 R3 save behaviour)

- **Decision**: `Asset.SetCashFlowRules` compares the incoming lists with the stored ones (account ids in order; each entry's descriptions in order, ordinal); when either list differs it replaces that list's rows. Lock order and the deadlock retry stay as 055 R2. An FK refusal (SQL 547) on either account key re-checks ownership of the submitted ids and names each `incomeAccounts[i].accountId` / `expenseAccounts[i].accountId` whose account is gone.
- **Rationale**: EF Core orders deletes before inserts across the unique indexes, as 055's description replacement already relies on. Replacing rows keeps a changed account's descriptions with the entry (spec edge case) without tracking entry identity across the API.
- **Alternatives**: entry ids in the API to update rows in place (larger contract, no user-visible gain).
