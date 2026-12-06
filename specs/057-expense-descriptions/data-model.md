# Data Model: Expense Descriptions

Behaviour is in `spec.md`; this file holds fields and constraints only. Messages are in `contracts/assets-api.md`. Tables not listed are as in `specs/056-asset-multiple-accounts/data-model.md`.

## AssetExpenseAccountDescriptions (new)

| Column | Type | Constraint |
|---|---|---|
| `Id` | `uniqueidentifier` | PK, generated in code |
| `AssetExpenseAccountId` | `uniqueidentifier` | FK → `AssetExpenseAccounts.Id`, `CASCADE` |
| `Description` | `nvarchar(100)` | required; trimmed; 1–100 characters; no card or labelled account number (`AccountDescriptionValidator.ContainsFinancialIdentifier`) |
| `DescriptionKey` | `nvarchar(100)` | `NameKey.For(Description)`; collation `Latin1_General_100_BIN2` |
| `Position` | `int` | order of entry within the account, 0-based |

- Unique `(AssetExpenseAccountId, DescriptionKey)`; unique `(AssetExpenseAccountId, Position)`.
- At most 5 rows per expense account (checked in code).
- Same columns and constraints as `AssetIncomeAccountDescriptions`.
- Account delete: `Accounts` → `AssetExpenseAccounts` → `AssetExpenseAccountDescriptions`, all `CASCADE` (FR-006).

## Domain

- Description limits shared by both sides: `Asset.MaximumAccountDescriptions = 5`, `Asset.MaximumAccountDescriptionLength = 100`, replacing `AssetIncomeAccount.MaximumDescriptions` and `AssetIncomeAccountDescription.MaximumLength`.
- `AssetExpenseAccount`: constructor takes `descriptionTexts`; read-only `Descriptions` (field access) and `OrderedDescriptions()`, as `AssetIncomeAccount`.
- `AssetExpenseAccountDescription`: as `AssetIncomeAccountDescription`, keyed by `AssetExpenseAccountId`.
- `CashFlowRulesCandidate(IReadOnlyList<IncomeAccountCandidate?> IncomeAccounts, IReadOnlyList<ExpenseAccountCandidate?> ExpenseAccounts)`; `ExpenseAccountCandidate(string? AccountId, IReadOnlyList<string?> Descriptions)`.
- `ValidCashFlowRules(IReadOnlyList<ValidIncomeAccount> IncomeAccounts, IReadOnlyList<ValidExpenseAccount> ExpenseAccounts)`; `ValidExpenseAccount(Guid AccountId, IReadOnlyList<string> Descriptions)`.
- `Asset.SetCashFlowRules` replaces the expense rows when the account ids in order or any entry's descriptions in order (ordinal) differ, as for income (056 research R3).

## Validation (server and browser)

Adds to the 056 table:

| Field key | Rule |
|---|---|
| `expenseAccounts[i].descriptions` | at most 5 entries; more refuses the list without per-item checks |
| `expenseAccounts[i].descriptions[j]` | trimmed non-empty; ≤ 100 characters; no financial identifier; `NameKey` unique within that entry |

Both sides run the same description rule code (`AssetValidator.ValidateDescriptions`, `descriptionErrors` in `assetCashFlowRules.ts`) with only the key prefix differing.

## Audit (AUD-001)

`AssetUpdate` text adds, after the income description clauses, each only when non-empty:

- Per account id present after the save: `Expense descriptions added for account {id}: a; b.`
- Per account id present before: `Expense descriptions removed for account {id}: c.`

Compared by `DescriptionKey` between the before and after expense entries of that account id, as for income. `AssetAuditDetails.ExpenseAccountIds` becomes `ExpenseAccounts: IReadOnlyList<AssetAuditAccount>`; `AssetAuditIncomeAccount` is renamed `AssetAuditAccount` and used for both. `AccountDelete` text unchanged.

## Migration `AssetExpenseAccountDescriptions`

- Up: create the table, keys and indexes. No data copied (spec: existing expense accounts have no descriptions).
- Down: drop the table; all expense descriptions are lost (recorded for the migration review, OPS-001).
- Seed: `speckit.clutch.seed-check` runs after implement.
