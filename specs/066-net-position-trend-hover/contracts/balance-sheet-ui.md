# Contract: Net Position Trend hover panel (UI)

Behaviour is in [spec.md](../spec.md) (FR-001–FR-007). This fixes structure in `src/clutch-web/src/features/balance-sheet/NetPositionTrendChart.tsx`.

## Structure

- Frame: the chart's axis-and-plot row becomes `relative` with a ref (`frame`) and `onPointerLeave` closing the panel, as `CashAtBankBalanceChart.tsx`.
- The existing plot (one SVG of guides, zero line, lines and points, then the month-label row) is drawn as today, so `data-part` `point`, `line` and `month-label` counts do not change. Its accessible name (`Net Position from … to …, latest …`) stays on a `role="img"` element that no longer wraps focusable content.
- Month columns: over the plot, inside the scrolling region (`scroller` ref), one absolutely positioned column per month in the same order and width as the labels, `data-part="month"`, covering plot and label. A month with data: `tabIndex={0}`, `role="img"`, `aria-label="{Mon yyyy}: Net Position {amount}"`, `aria-describedby` the panel while shown, `rounded-control focus-visible:focus-ring focus-visible:[outline-offset:-2px]`, and `onPointerEnter`/`onFocus` open, `onBlur` closes, as the Dashboard chart. A month with no data: no `tabIndex`, `aria-hidden`, no handlers (FR-004).
- Scroll region: keeps `role="region"` and its name; it drops `tabIndex` because the month columns are now its keyboard stops, unless no month has data, when it keeps `tabIndex={0}` so a scrollable region is still keyboard reachable. Its `onScroll` follows the Dashboard chart: a focused month scrolled into view moves its panel, any other scroll closes it.

## Panel

`ChartHoverPanel` (`features/dashboard/ChartHoverPanel.tsx`), unchanged, with `y` = the point's `axis.y(netPosition)`:

```tsx
<p className="font-medium">{monthText(month)}</p>
<dl className="tabular-nums">
  <PanelRow label="Total Assets" value={…} />
  <PanelRow label="Total Liabilities" value={…} />
  <PanelRow label="Net Position" value={…} />
</dl>
```

- Values: `formatCurrencyAmount(amount, currencyCode)`, as `PositionBoxes.tsx`.
- `PanelRow` moves from `AssetNetPositionChart.tsx` into `ChartHoverPanel.tsx` as an export, unchanged, and both charts import it.

## Screen-reader table

Caption stays "Net Position by month"; columns Month, Total Assets, Total Liabilities, Net Position (`th scope="col"`, amounts `text-right`). A month with no data shows "No data" in each amount cell.

## Test ids

Unchanged: `net-position-trend`; panel found by `role="tooltip"`.
