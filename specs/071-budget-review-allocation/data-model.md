# Data Model: Budget Review & Manual Transaction Allocation

Behaviour is in [spec.md](spec.md); this file holds fields and constraints only.

## Transaction (changed) — `Transactions`

| Field | Type | Constraints |
|---|---|---|
| `CategoryNodeId` | `uniqueidentifier NULL` | FK → `CategoryNodes.Id`, `ON DELETE SET NULL` (spec Edge Cases, FR-019). `NULL` = Unallocated. |

- Index `IX_Transactions_CategoryNodeId`.
- Domain: `Transaction.Allocate(Guid? categoryNodeId)`; the service checks the category belongs to the
  owner of the transaction's account before calling it (FR-021). Existing rows migrate as `NULL`.
- The month reads filter `Direction = 'Outgoing'` and `TransactionDate` within the month, joined to
  `Accounts` on `OwnerUserId`; the existing `(AccountId, TransactionDate, Sequence)` index serves them.

## Category Budget (new) — `CategoryBudgets`

| Field | Type | Constraints |
|---|---|---|
| `Id` | `uniqueidentifier` | PK |
| `CategoryNodeId` | `uniqueidentifier` | Required; FK → `CategoryNodes.Id`, `ON DELETE CASCADE` (spec Edge Cases). |
| `Month` | `date` | Required; first day of the month: `CK_CategoryBudgets_FirstOfMonth` (`DAY([Month]) = 1`). |
| `Amount` | `decimal(19,4)` | Required; `CK_CategoryBudgets_NonNegativeAmount` (`[Amount] >= 0`). |
| `UpdatedAtUtc` | `datetimeoffset` | Required. |

- Unique index `(CategoryNodeId, Month)`: at most one per category per month.
- No owner column: ownership is the category's `OwnerUserId`. No currency column (FR-024).
- Clearing deletes the row (spec FR-008a "clear").
- Unallocated has no row and no id, so it cannot hold a budget (FR-020).

### Budget amount rules (server `BudgetAmountValidator`, browser `budgetValidation.ts`, shared `budgetAmountSamples.json`)

| Rule | Message (field `amount`) |
|---|---|
| Required, a decimal number | "Enter a budget amount." |
| ≥ 0 | "Enter a budget of 0 or more." |
| At most 2 decimal places | "Enter a budget with at most 2 decimal places." |
| ≤ 999,999,999,999.99 (same maximum as `AssetValidator.MaximumValue`) | "Enter a budget up to 999,999,999,999.99." |

## Allocation request rules (server request validation, browser bulk bar)

| Rule | Message (field `transactionIds`) |
|---|---|
| 1 to 500 transactions | "Select 500 or fewer transactions." (over 500); "Select at least one transaction." (none) |
| No duplicate ids | "Each transaction can be selected once." |

## Budget Month (value)

- Text form `yyyy-MM` (for example `2026-11`), years 0001–9999; parsed exactly, otherwise field
  `month`: "Enter a month as YYYY-MM.".
- Covers `TransactionDate` from the 1st to the last day of the month.

## Monthly Category Total (derived, not stored)

Computed by `MonthlyCategoryTotals` from the owner's category tree and per-category outgoing sums:

| Field | Meaning |
|---|---|
| `ownTotal`, `ownCount` | Outgoing transactions allocated directly to the node in the month. |
| `total`, `count` | `own*` plus every descendant's `own*` (FR-005, FR-006). |

Unallocated: `total`, `count` of outgoing transactions with `CategoryNodeId IS NULL` in the month.

## Audit events (rows in `Audit`, AUD-001)

| Event code | When | Description holds |
|---|---|---|
| `TransactionAllocate` | Each transaction whose allocation changed (none for a no-op, spec Edge Cases) | Transaction description, date, amount, previous and new category path (or "Unallocated"). |
| `CategoryBudgetSet` | Budget created or changed | Category path, month, previous amount (or "none"), new amount. |
| `CategoryBudgetClear` | Budget removed by the user | Category path, month, previous amount. |
