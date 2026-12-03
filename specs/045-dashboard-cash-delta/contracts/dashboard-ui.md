# Contract: Dashboard UI

## Navigation

- "Dashboard" `SideNavItem` directly above "Accounts", with a Lucide outline icon; active state and expand/collapse behaviour as today (§3). The page after sign-in stays Accounts (superseded: `specs/046-dashboard-cash-balance/spec.md` FR-010).

## Dashboard Page

- Page heading "Dashboard"; one card per chart titled "Cash at Bank (End of Month)", with the currency code in the title when there is more than one chart (FR-010).
- States: loading (progress at once), error (message and a "Retry" `Button`), empty (card with text saying there are no accounts, or not yet two month ends of data), chart.

## Cash At Bank Totals

Moved to the line chart's card: `specs/046-dashboard-cash-balance/spec.md` FR-001.

- Above the chart in each card, two information boxes (style guide §5): "Last Month" (the most recent completed month) and "Prior Month" (the one before), each with its cash at bank and month (`MMM yyyy`) (FR-013).
- Not shown when the chart has no months.

## Cash At Bank Delta Chart

- One bar per month from the API's `months`, newest on the left and oldest on the right, a zero line, faint horizontal guides at round amount ticks, month labels on the x axis (`MMM yyyy`).
- Increase: bar above the zero line in `primary`; decrease: bar below it in `accent-navy`. Each bar has its signed amount as text (`+$50.00`, `−$30.00`); zero shows `$0.00` with no bar height. When the longest amount is wider than a month, all amounts turn upright so months do not widen.
- Bar width set so 12 months fill the plot at desktop width (SC-003); with more months the plot scrolls horizontally inside the card and opens at the left, on the latest month, and scrolls right for older months; with 12 or fewer, no scroll bar (FR-008). The amount axis stays in view while scrolling.
- Each bar is focusable; its accessible name is the month and signed amount (FR-009).

## Hover Panel

Removed: `specs/046-dashboard-cash-balance/spec.md` FR-012.

- Shown on pointer hover and on keyboard focus of a bar; dismissed with Escape or by moving away (WCAG 1.4.13).
- Heading: month; then the month's delta; then one line per account in `accounts` order: description, "Available Balance" value and "Balance" value, each "-" when null (FR-012). A line wraps only where the chart is too narrow for it.
- Stays inside the card; not a list under §12.
