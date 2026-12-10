# Data Model: Balance Sheet Tab

No stored entity or schema change. All records are calculated per request from existing rows
(accounts, transaction balances, available balances, assets, asset valuations), read for the
signed-in owner only. Behaviour rules are in [spec.md](spec.md); this file gives shapes and constraints.

## Inputs (domain, `Domain/Dashboard/BalanceSheet.cs`)

| Record | Fields | Notes |
|---|---|---|
| `BalanceSheetAccount` | `Id`, `Description`, `CurrencyCode` | `CashAccount` plus the description shown on a liability line |
| `BalanceSheetAsset` | `Id`, `Name`, `CurrencyCode` | `NetPositionAsset` plus the name shown on an asset line |
| `CashBalance`, `CashAvailable`, `NetPositionValuation` | existing | Same rows `NetPosition.Calculate` takes |
| `asOf` | `DateOnly` | The browser's date; the latest month is the one before `asOf`'s month, as `NetPosition` |

## Outputs

**`BalanceSheet`** (one per currency, ordered by code, ordinal; currencies never combined)

| Field | Type | Constraint |
|---|---|---|
| `CurrencyCode` | string | |
| `Latest` | `MonthEndNetPosition` | Equals `NetPosition.Calculate(...)`'s `Latest` for the same inputs and currency |
| `Prior` | `MonthEndNetPosition?` | Null when no data by the prior month end; equals `NetPosition`'s `Prior` |
| `AssetLines` | `BalanceSheetLine[]` | Sum of `Amount` = `Latest.TotalAssets` |
| `LiabilityLines` | `BalanceSheetLine[]` | Sum of `Amount` = `Latest.TotalLiabilities` |
| `Trend` | `MonthEndNetPosition?[]` | Every month from the earliest data (any currency) to latest, at least `MinTrendMonths` = 13, oldest first; null before the currency's first data |

A currency appears under the same condition as a `NetPositionCard`: it has data on or before the
latest month end. With none at all, one empty sheet in `AUD` is returned (research R3).

**`BalanceSheetLine`**

| Field | Type | Constraint |
|---|---|---|
| `Kind` | `Asset` \| `Savings` \| `Account` | Chooses the icon (research R1) |
| `Name` | string | Asset name, `Savings.Name`, or the account's description |
| `Amount` | decimal | ≥ 0. Liabilities hold the account value negated |

### Line rules (cite spec)

- Asset line: an owned asset with a valuation on or before the month end, at its latest such value (FR-004). Zero values are listed.
- Savings line: `Savings.Total` of the currency's account values at the month end, listed whenever the currency has a sheet (FR-004, FR-005).
- Liability line: an account whose `AccountValue.Of(balance, available)` at the month end is below zero, at the negated value (FR-005, FR-006).
- Order: `Amount` descending, then `Name` ordinal, then `Id`, so ties are stable (FR-009).

Shares, percentages, bar widths and the list and allocation "Other" groupings are presentation and are
worked out in the browser from the amounts ([contracts/balance-sheet-ui.md](contracts/balance-sheet-ui.md)).
