# Contract: Dashboard Asset Cards

`src/clutch-web/src/features/dashboard/DashboardPage.tsx`. Data from `assetNetPositions` (`dashboard-api.md`); loading and error states are the page's existing ones.

## Placement

- After all existing cards, one row per asset, in response order.
- Each row is one card per asset: the figures tiles above the chart (`AssetFigures.tsx`).

## Asset card

| Part | Content |
|---|---|
| Title (`h2`) | the asset's name exactly |
| Figures | Valuation, Outlay, Debt, Net Position tiles (below), wrapping on narrow screens |
| Subtitle | `asOfText` of the newest month, as other chart cards; none when empty |
| Chart | line in `primary` through each month's `position`; months newest left to oldest right, 12 in view, older by horizontal scroll; axis always includes zero (`chartAxis.ts`, `usePlotHeight.ts`) |
| One month | a single point, still hoverable and focusable |
| Empty | `No transactions match this asset's income or expense accounts yet.` |

## Hover panel

- Opens on point hover or keyboard focus, over the point; closes on leave or blur. Look, placement and behaviour are the Cash at Bank line chart's (048), using one shared component.
- Rows, in order: month (`monthText`), `Outlay`, `Income`, `Expense`, each in the asset's currency via `signedAmount`; zero shows as a zero amount.
- Each point: `role="img"`, `aria-label` `"{month}: outlay {amount}"`, `aria-describedby` the open panel.

## Figures tiles

Same look as the Dashboard Net Position tiles, no icons. Order and colour:

| Tile (test id) | Content | Colour |
|---|---|---|
| `Valuation` (`asset-valuation`) | `latestValuation.value` (`formatCurrencyAmount`) and the long date, e.g. `1 Sep 2026`; `No valuation yet.` when none | blue (`bg-chart-forecast-tint`) |
| `Outlay` (`asset-outlay`) | the newest month's `position`, `0` with no months | blue |
| `Debt` (`asset-debt`) | `debt` | blue |
| `Net Position` (`asset-net-position`) | valuation + outlay + debt; only with a valuation | green (`bg-chart-actual-tint`) when ≥ 0, red (`bg-danger-bg`) when negative |

## Assets page

No layout change. The new server messages (`assets-api.md`) show on their fields in the Cash Flow Rules card through the existing error display; the UI raises them before save.
