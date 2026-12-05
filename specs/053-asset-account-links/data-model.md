# Data Model: Asset Account Links

Behaviour is in `spec.md`; this file holds fields and constraints only.

## Assets (changed)

| Column | Type | Constraint |
|---|---|---|
| `IncomeAccountId` | `uniqueidentifier NULL` | FK `FK_Assets_Accounts_IncomeAccountId` → `Accounts.Id`, `NO ACTION` (research R1); index `IX_Assets_IncomeAccountId` |
| `ExpenseAccountId` | `uniqueidentifier NULL` | FK `FK_Assets_Accounts_ExpenseAccountId` → `Accounts.Id`, `NO ACTION`; index `IX_Assets_ExpenseAccountId` |

- Both may be null, equal to each other, or shared with other assets.
- A linked account is owned by the asset's owner (checked at save, FR-008; no cross-table constraint).

## AssetIncomeDescriptions (new)

| Column | Type | Constraint |
|---|---|---|
| `Id` | `uniqueidentifier` | PK, generated in code |
| `AssetId` | `uniqueidentifier` | FK → `Assets.Id`, `CASCADE` |
| `Description` | `nvarchar(100)` | required; trimmed; 1–100 characters; no card or labelled account number (`AccountDescriptionValidator.ContainsFinancialIdentifier`) |
| `DescriptionKey` | `nvarchar(100)` | `NameKey.For(Description)`; collation `Latin1_General_100_BIN2`; unique index `IX_AssetIncomeDescriptions_AssetId_DescriptionKey` |
| `Position` | `int` | order of entry, 0-based; unique with `AssetId` |

- At most 20 rows per asset (`Asset.MaximumIncomeDescriptions = 20`, checked in code).

## Domain

- `Asset`: `IncomeAccountId`, `ExpenseAccountId`, `IncomeDescriptions` (read-only list of `AssetIncomeDescription`, field access like `Valuations`); `SetCashFlowRules(ValidCashFlowRules)` replaces all three.
- `AssetCandidate` gains `CashFlowRulesCandidate? CashFlowRules` (`IncomeAccountId`, `ExpenseAccountId` as text, `IncomeDescriptions` list of text); null on create (rules are read on PUT only).
- `ValidAsset` gains `ValidCashFlowRules? CashFlowRules` (`Guid?`, `Guid?`, `IReadOnlyList<string>`).

## Validation rules (server and browser; messages in `contracts/assets-api.md`)

| Field key | Rule |
|---|---|
| `incomeAccountId`, `expenseAccountId` | null/empty, or a GUID of an account the caller owns |
| `incomeDescriptions` | at most 20 entries |
| `incomeDescriptions[i]` | trimmed non-empty; ≤ 100 characters; no financial identifier; `NameKey` unique within the list |

## Audit (AUD-001)

- `AssetUpdate` text appends, when changed: `Income account changed from {id|(none)} to {id|(none)}.`, the same for `Expense account`, `Income descriptions added: a; b.`, `Income descriptions removed: c.` (compared by `DescriptionKey`; text as stored).
- `AccountDelete` text appends ` Assets unlinked: {asset ids ordered|none}.`

## Migration `AssetCashFlowRules`

- Up: add both columns, indexes, FKs; create `AssetIncomeDescriptions`. Additive, no backfill (existing assets have no rules).
- Down: drop the table, FKs, indexes and columns. Stored rules are lost; acceptable as no other data depends on them.
- Seed: `speckit.clutch.seed-check` runs after implement.
