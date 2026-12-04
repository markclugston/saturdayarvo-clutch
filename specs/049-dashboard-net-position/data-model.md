# Data Model: Dashboard Net Position Card

No schema change. New in-memory domain types in `src/Clutch.API/Domain/Dashboard/NetPosition.cs`; the calculation is pure, like `CashAtBankDelta`.

## Inputs

Reuses `CashAccount`, `CashBalance`, `CashAvailable` (`CashAtBankDelta.cs`), plus:

| Type | Fields | Notes |
|------|--------|-------|
| `NetPositionAsset` | `Id: Guid`, `CurrencyCode: string` | Owner's assets only. |
| `NetPositionValuation` | `AssetId: Guid`, `Date: DateOnly`, `Value: decimal` | One per asset per date (research R3). |

## Outputs

| Type | Fields | Rules |
|------|--------|-------|
| `MonthEndNetPosition` | `Month: DateOnly` (first day), `TotalAssets: decimal`, `TotalLiabilities: decimal` (≥ 0), `Net: decimal` | `Net = TotalAssets − TotalLiabilities` (FR-007). |
| `NetPositionCard` | `CurrencyCode: string`, `Latest: MonthEndNetPosition`, `Prior: MonthEndNetPosition?` | One per currency, ordered by code (ordinal). |

## Rules

- **Latest month**: the month before `asOf`'s month (same as the Cash at Bank Latest Month, FR-002). **Prior month**: the month before that.
- **Month-end value of a point series** (balances by date then sequence; available amounts and valuations by date): the latest point dated on or before the month end, carried forward (FR-008). The forward-reading series in `CashAtBankDelta` moves to `Domain/Dashboard/MonthEndSeries.cs` and both calculations use it.
- **Account value** at a month end: balance `b` (zero when absent, research R2); if `b < 0` and an available amount `a` exists, `b + a` (FR-004).
- **TotalAssets** = Σ latest valuation of each asset in the currency + Σ account values > 0 (FR-005).
- **TotalLiabilities** = Σ |account values < 0| (FR-006). Mortgages are not read.
- **Card present** for a currency when any of its accounts or assets has a balance, available amount or valuation dated on or before the latest month end; otherwise absent (empty state in the UI). **Prior present** when such a point is dated on or before the prior month end; otherwise null (FR-012).
- Currencies are never combined (FR-015).

## Examples (unit-test cases, from the spec's edge cases)

| Account balance | Available | Value | Adds to |
|---|---|---|---|
| −500,000 | 40,000 | −460,000 | Liabilities 460,000 |
| −1,000 | 1,500 | 500 | Assets 500 |
| −200 | none | −200 | Liabilities 200 |
| 3,000 | any | 3,000 | Assets 3,000 |
| none | 2,000 | 0 | neither |
