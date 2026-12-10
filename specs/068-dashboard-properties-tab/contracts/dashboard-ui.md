# Contract: Dashboard UI

## Tab strip (`DashboardTabs.tsx`)

`DashboardTab = 'cash-at-bank' | 'balance-sheet' | 'properties' | 'mortgages'`, shown in that order.

| Value | Label | Icon (`aria-hidden`) |
|---|---|---|
| `properties` | Properties | `Gem` (the Assets navigation icon) |

Look, keyboard, `aria-current`, unsaved-changes check and per-tab error boundary: unchanged from 067.

## Properties tab (`PropertiesTab.tsx`)

| State | Shows |
|---|---|
| Loading | `<p role="status">Loading properties…</p>` |
| Error (not fetching) | `ErrorMessage` "Unable to load the properties. Please try again." and secondary Retry button |
| No assets | "There are no properties to show yet." (`text-fg-secondary`) |
| Data | One `AssetCard` per `assets` item, in response order; plots share height via `usePlotHeight(content, assetsWithMonths)` with the `PROPERTIES_PLOT_MIN_HEIGHT` (72) floor. The asset card keeps its stacked layout, with tighter spacing (card padding and gaps, smaller figures and icon, 12 px chart top and bottom room), so two properties fit a 1920×1080 window with no vertical scroll (FR-012, research R2) |

## Cash at Bank tab (`CashAtBankTab.tsx`)

| State | Shows |
|---|---|
| No accounts | Cash at Bank and Cash at Bank Delta cards, each "There are no accounts to chart yet." |
| Data | Per currency (sorted): Cash at Bank card (month totals, balance chart), Cash at Bank Delta card. No Net Position or asset cards. |

Plots: `usePlotHeight(content, 2 × chartedCurrencies, CASH_PLOT_MIN_HEIGHT)`. Loading and error states unchanged.

## usePlotHeight

`usePlotHeight(content, plots, minimum = PLOT_HEIGHT)`: same behaviour, floor is `minimum`.

## Balance Sheet total boxes

Each of the three `PositionBoxes` boxes shows the "As of" date (`asOfText(latest.month)`) under its amount; the Balance Sheet page no longer shows it once under the page (FR-010, research R3).
