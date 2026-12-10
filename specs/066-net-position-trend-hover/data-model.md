# Data Model: Net Position Trend Hover Panel

No database change. Rules are in [spec.md](spec.md) (FR-002, FR-004).

## Trend month (domain, unchanged)

`BalanceSheet.Trend` (`src/Clutch.API/Domain/Dashboard/BalanceSheet.cs`) is already `IReadOnlyList<MonthEndNetPosition?>`: each month's `TotalAssets`, `TotalLiabilities` and `Net`, from the same `NetPosition.Calculate` the total boxes use; null before the currency's first data. The last item equals `Latest`.

## Trend item (response, changed)

`BalanceSheetTrendItem` in `src/Clutch.API/Application/Dashboard/BalanceSheetService.cs`:

| Field | Type | Rule |
|---|---|---|
| `Month` | string `yyyy-MM` | unchanged |
| `TotalAssets` | string? | new; the month's `TotalAssets` in the currency's minor units; null when the month is null |
| `TotalLiabilities` | string? | new; as above for `TotalLiabilities` (0 when the month has no liabilities, never null for a month with data) |
| `NetPosition` | string? | unchanged; `Net` |

Invariant: the three amounts are all null or all present; when present, `TotalAssets − TotalLiabilities = NetPosition` exactly (all from one `MonthEndNetPosition`).

## Browser schema (changed)

`BalanceSheetCurrencySchema.trend` items in `src/clutch-web/src/lib/api/schemas.ts` gain `totalAssets` and `totalLiabilities`, each `SignedAmountSchema.nullable()`, refined so the three are null together.
