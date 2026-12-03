# Data Model: Dashboard Cash At Bank Delta

No schema change. Read from existing entities: `Account` (owner, currency), `Transaction` (`TransactionDate`, `Sequence`, optional `Balance`) and `AvailableBalance` (`BalanceDate`, `Amount`). Derived values only; nothing is stored.

046 FR-013: the account values and account list below are inputs to the totals only; neither is returned.

## Month End (derived)

| Field | Rule |
|-------|------|
| Date | Last day of the month; the month containing `asOf` has not ended and has none. |
| Inputs | Only data dated on or before Date and on or before `asOf`. |

## Account Month-End Value (derived, per account per Month End)

| Field | Rule |
|-------|------|
| AvailableBalance | `Amount` of the account's `AvailableBalance` with the latest `BalanceDate` ≤ Date, else none. |
| Balance | `Balance` of the account's transaction with the latest (`TransactionDate`, `Sequence`) ≤ Date whose `Balance` is not null, else none. Transactions without a balance are ignored. |
| Value | AvailableBalance if present (sign as stored), else Balance if not below 0, else 0 (FR-004–FR-006; 046 FR-009). |

## Cash At Bank Delta Chart (derived, one per currency)

| Field | Rule |
|-------|------|
| CurrencyCode | Shared by every account in the chart; accounts of other currencies go to their own chart (FR-010). |
| Accounts | Every owned account in the currency, ordered by description; included even with no data (counts 0). |
| First data month | Earliest month whose Month End has any account with an AvailableBalance or Balance. |
| Months | From the month after the first data month through the month before that of `asOf`, none skipped (FR-007). Empty when fewer than two Month Ends have data. |
| Total (per month) | Sum of Account Month-End Values (FR-003). |
| Delta (per month) | Total − prior month's Total, exact in the currency's minor units (SC-002). |

Charts are ordered by currency code. A user with no accounts, or no chart with months, gets the empty state ([contracts/dashboard-ui.md](contracts/dashboard-ui.md)).
