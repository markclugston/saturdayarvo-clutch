# Contract: Net Position Card UI

Component `src/clutch-web/src/features/dashboard/NetPositionCard.tsx`; change logic in `netPositionChange.ts` (pure, unit tested).

## Placement (DashboardPage)

- Currencies shown = union of `charts[].currencyCode` and `netPositions[].currencyCode`, ordered by code. For each: Net Position card, then that currency's Cash at Bank cards if it has a chart (FR-001, FR-015).
- Title "Net Position", suffixed " (CODE)" when more than one currency is shown, as the Cash at Bank titles are.
- A currency with a chart but no net position, or a response with neither, shows the Net Position card with the empty state "There is no month-end data yet." (`text-fg-secondary`, as the other cards).
- Card height is taken from the plots by the existing `usePlotHeight` (it measures the section), so FR-016 needs no new mechanism: the plots stay at their smallest height and the page scrolls when the screen is too short.

## Card header

`CardTitle` (h2) left, no subtitle; nothing else in the header.

## Boxes (in order, `flex flex-wrap gap-3`, left aligned, content width as `MonthTotals`; three on one line at 1920 wide)

| Box | Icon (lucide) | Box tint / icon tint | Good direction | Amount |
|-----|---------------|----------------------|----------------|--------|
| Total Assets | `Landmark` | blue: `chart-forecast-tint` / `chart-forecast` | up | `totalAssets` |
| Total Liabilities | `CreditCard` | red: `danger-bg` / `danger` | down | `totalLiabilities` |
| Net Position | `ChartColumn` | green: `chart-actual-tint` / `chart-actual` | up | `netPosition` (minus sign when negative) |

Each box: icon circle (`aria-hidden`), `<dl>` with label, amount (`formatCurrencyAmount`, `text-2xl font-semibold tabular-nums`), `monthText(latest.month)` beneath it, then when `prior` exists: badge, then beneath it one line "{percentage} vs {monthText(prior.month)}".

Final token choices are confirmed by the style-guide axe checks in both themes; only existing tokens are used.

## Badge

- `change = latest − prior`, computed in the currency's minor units; zero (including −0) is no change.
- Status from direction and the box's good direction: good → `success` + `ArrowUp`/`ArrowDown`; bad → `danger`; zero → `warning` + `Minus`, unsigned `$0.00` (FR-010, as `MonthTotals`' `ChangeBadge`).
- Text: `signedAmount(change)` (`chartAxis.ts`).
- Percentage beneath: `change / |prior| × 100`, one decimal, sign from the change's direction ("+6.1%", "−2.1%", "0.0%"). Omitted when the prior amount is zero (spec edge cases).
- The `MonthTotals` badge is extracted to a shared `ChangeBadge.tsx` taking a `goodWhen: 'up' | 'down'` prop; `MonthTotals` keeps today's behaviour (`'up'`).

## Accessibility (FR-013, US2 scenario 4)

Badge holds a visually hidden direction word ("Increase", "Decrease", "No change") before the amount; percentage and "vs" line are plain text in the same `<dd>`, so a box reads: label, amount, direction, change, percentage, comparison month. Visible text Title Case.

## Test ids

`net-position-card`, `net-total-assets`, `net-total-liabilities`, `net-position`, and the shared `month-change` on each change block.
