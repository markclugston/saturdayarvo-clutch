# Contract: Dashboard UI (changes)

Unchanged parts: `specs/045-dashboard-cash-delta/contracts/dashboard-ui.md`, except as stated here. Data: the existing `months[].total` of each chart (`specs/045-dashboard-cash-delta/contracts/cash-at-bank-delta-api.md`).

## Landing Page (FR-010)

- Dashboard is shown when the application is first opened and after sign-in. An asset URL opens its own page.
- Back from an Assets page to the root URL returns to Dashboard when Assets was opened from it or from its own URL.

## Values (FR-009)

- `total` and `delta` count an account with no available amount and a balance below zero as zero. Reported account values stay as recorded.

## Height (FR-011)

- Both plots grow equally so the cards fill the content area without vertical scrolling. Each plot is at least 152 px; where that does not fit (short screen, several currencies) the page scrolls.

## Delta Chart (FR-012)

- No hover or focus panel; the 045 "Hover Panel" section no longer applies. Bars stay focusable with month and signed amount.

## Cards

- Per currency, in order: the new card "Cash at Bank (End of Month)", then the delta card, retitled "Cash at Bank Delta (End of Month)". With more than one currency both titles end with ` (CODE)`.
- Empty states on the new card, as on the delta card: no accounts → one new card before the delta card's, saying there are no accounts to chart yet; a chart with no months → that currency's card saying the chart appears once there are two month ends of data.
- The Last Month / Prior Month boxes are on the new card, above its chart; none on the delta card.

## Cash At Bank Balance Chart

- One point per entry in `months`, valued at `total`, joined by a line; newest on the left, oldest on the right; month labels on the x axis (`MMM yyyy`); no amount labels on points.
- Amount axis, guides and zero line as the delta chart; the axis always includes zero and extends below it for negative totals.
- Same month width, scroll and opening position as the delta chart: 12 fill the plot at desktop width; more scroll horizontally inside the card; 12 or fewer, no scroll bar. The amount axis stays in view while scrolling.
- Line in `primary`; each point a filled marker so a single month is still visible.
- Each month is focusable; its accessible name is month and value (`Nov 2026: $150.00`, negatives `−$30.00`).

## Hover Panel

- Shown on pointer hover and keyboard focus of a month; dismissed with Escape or by moving away (WCAG 1.4.13).
- Content: month, then its cash at bank. Nothing else.
- Stays inside the card, beside the point on whichever side has room.
