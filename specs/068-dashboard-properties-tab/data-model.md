# Data Model: Dashboard Properties Tab

No stored data changes. Response and metric shapes only; wire formats are in `contracts/`.

## PropertiesResponse (new, `Application/Dashboard/PropertiesService.cs`)

| Field | Type | Rule |
|---|---|---|
| `assets` | `AssetNetPositionItem[]` | One per owned asset with income and expense accounts, ordered by name (`AssetNetPosition.Calculate`, unchanged). Empty when none. |

`AssetNetPositionItem`, `AssetLatestValuationItem`, `AssetNetPositionMonthItem` move unchanged from `CashAtBankDeltaService.cs` to `PropertiesService.cs`.

## CashDeltaResponse (changed)

| Field | Change |
|---|---|
| `charts` | Unchanged. |
| `netPositions` | Removed, with `NetPositionItem`, `NetPositionMonthItem` and their mapping. |
| `assetNetPositions` | Removed (moved to `PropertiesResponse.assets`). |

## Request

| Input | Rule |
|---|---|
| `asOf` (query, optional text) | `AsOfDate.Parse(value, timeProvider, "The properties request is invalid.")`: same rule and 400 format as Cash at Bank. |

## Metrics (`DashboardMetrics`, meter `Clutch.API.Dashboard`)

| Instrument | Unit | Tag | Description (plain English) |
|---|---|---|---|
| `clutch.dashboard.properties.outcomes` | `{read}` | `outcome`: success, invalid, failure | Counts each time the dashboard asks for the property figures, split by outcome. Failures mean the Properties tab cannot show the property cards. |
| `clutch.dashboard.properties.duration` | `ms` | `outcome` | How long working out the property figures takes, in milliseconds, split by outcome. Slow reads make the Properties tab slow to load. |

## Logs

| Service | Message (counts and status codes only) |
|---|---|
| `PropertiesService` | `Property figures were read with {AssetChartCount} asset charts.`; rejected: `A property figures read was rejected with status {StatusCode}.` |
| `CashAtBankDeltaService` | `Cash at bank deltas were read with {ChartCount} charts.` (net position and asset counts removed) |

## Frontend constants

| Name | File | Value |
|---|---|---|
| `CASH_PLOT_MIN_HEIGHT` | `features/dashboard/chartAxis.ts` | 112 (research.md R1) |
| `PROPERTIES_PLOT_MIN_HEIGHT` | `features/dashboard/chartAxis.ts` | 48 (two properties fit 1920×913; lowered from 72 when the asset card took the standard card padding and spacing) |
