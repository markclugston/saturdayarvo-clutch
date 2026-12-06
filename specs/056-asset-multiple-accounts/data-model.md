# Data Model: Asset Multiple Accounts

Behaviour is in `spec.md`; this file holds fields and constraints only. Messages are in `contracts/assets-api.md`.

## Assets (changed)

- Dropped: `IncomeAccountId`, `ExpenseAccountId`, their indexes and keys `FK_Assets_Accounts_IncomeAccountId`, `FK_Assets_Accounts_ExpenseAccountId`.

## AssetIncomeAccounts (new)

| Column | Type | Constraint |
|---|---|---|
| `Id` | `uniqueidentifier` | PK, generated in code |
| `AssetId` | `uniqueidentifier` | FK → `Assets.Id`, `CASCADE` |
| `AccountId` | `uniqueidentifier` | FK `FK_AssetIncomeAccounts_Accounts_AccountId` → `Accounts.Id`, `CASCADE` (research R1); index |
| `Position` | `int` | order of entry, 0-based |

- Unique `(AssetId, AccountId)`; unique `(AssetId, Position)`.
- At most 5 rows per asset (`Asset.MaximumIncomeAccounts = 5`, checked in code).

## AssetIncomeAccountDescriptions (new; replaces AssetIncomeDescriptions)

| Column | Type | Constraint |
|---|---|---|
| `Id` | `uniqueidentifier` | PK, generated in code |
| `AssetIncomeAccountId` | `uniqueidentifier` | FK → `AssetIncomeAccounts.Id`, `CASCADE` |
| `Description` | `nvarchar(100)` | required; trimmed; 1–100 characters; no card or labelled account number (`AccountDescriptionValidator.ContainsFinancialIdentifier`) |
| `DescriptionKey` | `nvarchar(100)` | `NameKey.For(Description)`; collation `Latin1_General_100_BIN2` |
| `Position` | `int` | order of entry within the account, 0-based |

- Unique `(AssetIncomeAccountId, DescriptionKey)`; unique `(AssetIncomeAccountId, Position)`.
- At most 5 rows per income account (`AssetIncomeAccount.MaximumDescriptions = 5`, checked in code).

## AssetExpenseAccounts (new)

| Column | Type | Constraint |
|---|---|---|
| `Id` | `uniqueidentifier` | PK, generated in code |
| `AssetId` | `uniqueidentifier` | FK → `Assets.Id`, `CASCADE` |
| `AccountId` | `uniqueidentifier` | FK `FK_AssetExpenseAccounts_Accounts_AccountId` → `Accounts.Id`, `CASCADE`; index |
| `Position` | `int` | order of entry, 0-based |

- Unique `(AssetId, AccountId)`; unique `(AssetId, Position)`.
- At most 5 rows per asset (`Asset.MaximumExpenseAccounts = 5`).
- An account may appear in both tables for one asset, and under several assets.
- Every linked account is owned by the asset's owner (checked at save; no cross-table constraint).

## Domain

- `Asset`: `IncomeAccounts` (read-only list of `AssetIncomeAccount`, each with read-only `Descriptions`) and `ExpenseAccounts` (read-only list of `AssetExpenseAccount`), field access like `Valuations`; `OrderedIncomeAccounts()` / `OrderedExpenseAccounts()` sort by `Position`; `SetCashFlowRules(ValidCashFlowRules)` per research R3.
- `CashFlowRulesCandidate(IReadOnlyList<IncomeAccountCandidate?> IncomeAccounts, IReadOnlyList<string?> ExpenseAccountIds)`; `IncomeAccountCandidate(string? AccountId, IReadOnlyList<string?> Descriptions)`. Still null on create.
- `ValidCashFlowRules(IReadOnlyList<ValidIncomeAccount> IncomeAccounts, IReadOnlyList<Guid> ExpenseAccountIds)`; `ValidIncomeAccount(Guid AccountId, IReadOnlyList<string> Descriptions)`.

## Validation (server and browser)

| Field key | Rule |
|---|---|
| `incomeAccounts`, `expenseAccounts` | at most 5 entries; more refuses the list without per-entry checks |
| `incomeAccounts[i].accountId`, `expenseAccounts[i].accountId` | present (a null entry counts as a missing account); a GUID; not earlier in the same list; owned by the caller (server only) |
| `incomeAccounts[i].descriptions` | at most 5 entries |
| `incomeAccounts[i].descriptions[j]` | trimmed non-empty; ≤ 100 characters; no financial identifier; `NameKey` unique within that entry |

## Audit (AUD-001)

`AssetUpdate` text replaces 055's rule clauses with, each only when changed:

- `Income accounts changed from {ids in order joined by ", "|(none)} to {…}.`
- `Expense accounts changed from {…} to {…}.`
- Per account id present after the save: `Income descriptions added for account {id}: a; b.` and, per account id present before: `Income descriptions removed for account {id}: c.` (compared by `DescriptionKey` between the before and after entries of that account id; an entry new to the list has all its descriptions added, a removed entry all removed).

`AccountDelete` keeps ` Assets unlinked: {asset ids ordered|none}.`, now the distinct assets with the account in either table.

## Migration `AssetMultipleAccounts`

Research R2. Seed: `speckit.clutch.seed-check` runs after implement.
