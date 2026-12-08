# Feature Specification: Asset Card Redesign

**Feature Branch**: `061-asset-card-redesign`

**Created**: 2026-12-08

**Status**: Draft

**Input**: User description: "redesign the property dashboard item to match the screen shot. ask any questions you have" (screenshot: "Gympie Property" card with a house icon, a "You are better off" badge, three figure sections — Total Cash Invested (Outlay), Better Off By, Ownership Structure — and a Cash Invested (Outlay) Over Time line chart). Follow-up: "drop the word outlay. use cash invested in its place".

## Clarifications

### Session 2026-12-08

- Q: Your Equity's amount — valuation less debt, or the Better Off By figure as the screenshot shows? → A: Valuation less debt, so the amount agrees with its percentage.
- Q: Chart month order — oldest on the left as in the screenshot? → A: No. Newest on the left, 12 months visible like the current charts, scroll for the rest.
- Q: Hover popup content — month and amount only, as in the screenshot? → A: Keep income and expense under the amount.
- Q: Sign of cash invested? → A: Positive in the text (headline, chart heading, popup); the line stays plotted below zero, as in the screenshot's axis.
- Q: (user, unprompted) Wording → A: Drop the word "outlay" everywhere on the card; use "cash invested" in its place.
- Q: (user, during implementation) Where does the shaded area end? → A: At zero, not at the bottom of the chart as in the screenshot: it highlights that the figure is below zero.
- Q: (user, after first build) Type sizes -> A: The application's own scale, not the screenshot's larger one; the screenshot sets the layout.
- Q: How should Ownership Structure show an asset whose latest valuation is $0? → A: Apply the existing rules in order: with no debt, all equity (Debt 0% $0, Your Equity 100% $0); with any debt, all debt (Debt 100%, Your Equity 0% and −debt in red). Badge and Better Off By work as normal.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - See At A Glance Whether The Asset Leaves Me Better Off (Priority: P1)

A user opens Dashboard and each asset card shows, under a header with a house icon, the asset's name and its "As at" date, a badge saying whether they are better or worse off, then three sections side by side: Total Cash Invested, Better Off By and Ownership Structure.

**Why this priority**: It is the redesign's purpose: the answer first, the figures behind it next.

**Independent Test**: With valuation $1,594,000, cash invested $136,356 and debt $925,815, the card shows the "You Are Better Off" badge, Total Cash Invested $136,356, Better Off By +$531,829, Debt 58% $925,815 and Your Equity 42% $668,185.

**Acceptance Scenarios**:

1. **Given** an asset card, **When** Dashboard opens, **Then** its header shows a house icon, the asset's name and the "As at" date of the chart's latest month.
2. **Given** valuation + (−cash invested) + (−debt) is zero or more, **When** the card shows, **Then** a green badge with a rising-trend icon reads "You Are Better Off".
3. **Given** that result is negative, **When** the card shows, **Then** a red badge with a falling-trend icon reads "You Are Worse Off".
4. **Given** cash invested of $136,356, **When** the card shows, **Then** Total Cash Invested shows $136,356 with the note "Total contributed to date".
5. **Given** a better-off result of $531,829, **When** the card shows, **Then** Better Off By shows +$531,829 in green with the sentence "If you sold today (after repaying the loan), you would be $531,829 ahead of your total cash invested."
6. **Given** a worse-off result of −$20,000, **When** the card shows, **Then** the section reads Worse Off By, shows −$20,000 in red, and its sentence says the user would be $20,000 behind their total cash invested.

---

### User Story 2 - See How The Asset Is Owned Between Debt And Equity (Priority: P1)

The Ownership Structure section shows a bar split into debt (blue) and equity (green), with each share's percentage, label and amount beneath it.

**Why this priority**: It shows how much of the asset the user actually owns.

**Independent Test**: Valuation $1,594,000 and debt $925,815 give a bar 58% blue and 42% green, Debt 58% $925,815 on the left and Your Equity 42% $668,185 on the right.

**Acceptance Scenarios**:

1. **Given** a valuation and debt, **When** the card shows, **Then** Debt's share is debt ÷ valuation and Your Equity's is the rest, each a whole percentage, the two adding to 100%.
2. **Given** a valuation and debt, **When** the card shows, **Then** Your Equity's amount is valuation less debt.
3. **Given** no debt, **When** the card shows, **Then** the bar is all equity: Debt 0% $0, Your Equity 100%. This applies first, even when the valuation is $0.
4. **Given** some debt equal to or above the valuation (including a $0 valuation), **When** the card shows, **Then** the bar is all debt (100%), Your Equity shows 0% and its amount (zero or negative, negative in red).

---

### User Story 3 - Follow Cash Invested Over Time (Priority: P2)

Below the sections, a divider then the "Cash Invested Over Time" chart: its heading on the left, "Total As At <Month Year>:" and the latest cash invested on the right, and the existing line chart restyled to the screenshot, with a shaded area under the line.

**Why this priority**: It explains how the headline figure built up.

**Independent Test**: With a latest month of Nov 2026 and cash invested of $136,356, the chart heading row shows "Total As At Nov 2026: $136,356" and the line's newest point sits at −$136,356 on the axis.

**Acceptance Scenarios**:

1. **Given** an asset with months, **When** the card shows, **Then** the chart heading row shows "Cash Invested Over Time" and "Total As At <latest month>:" with the latest cash invested as a positive amount.
2. **Given** the chart, **When** it draws, **Then** the line is plotted at each month's signed position (cash invested below zero), with points, a shaded area under the line and faint guides, newest month on the left, 12 in view and older months by horizontal scroll, as today.
3. **Given** a point, **When** the user hovers or focuses it, **Then** the popup shows the month, Cash Invested (positive), Income and Expense.
4. **Given** an asset with no matching transactions, **When** the card shows, **Then** the chart area shows the existing empty-state message, worded with "cash invested" instead of "outlay" where it applies.

---

### User Story 4 - Understand Each Figure (Priority: P3)

Each section heading (Total Cash Invested, Better Off By, Ownership Structure, Cash Invested Over Time) has an information icon that, on hover or keyboard focus, explains how the figure is worked out.

**Why this priority**: The figures are derived; the explanation builds trust in them.

**Independent Test**: Focus the Better Off By icon by keyboard: a tooltip says it is the valuation less the debt less the total cash invested.

**Acceptance Scenarios**:

1. **Given** an information icon, **When** the user hovers or focuses it, **Then** a tooltip explains its figure; **When** they leave or press Escape, **Then** it closes.

### Edge Cases

- No valuation → no badge; Better Off By and Ownership Structure each show "No valuation yet." in place of figures; Total Cash Invested and the chart still show.
- Valuation of $0 (allowed by the valuation form) → it is a valuation, so the badge and Better Off By show as normal; Ownership Structure is all equity (Debt 0% $0, Your Equity 100% $0) when there is no debt, otherwise all debt (Debt 100%, Your Equity 0% with −debt in red). No division by zero is shown.
- No months to chart → cash invested is $0; the chart heading row shows no "Total As At" figure and the chart area shows the existing empty-state message.
- Cash invested negative (income has exceeded expense) → text shows it with a minus sign; the line plots above zero.
- Narrow screens → the three sections stack vertically, in the same order, with dividers between them; the badge moves under the header.
- Several assets → one card each, as today; card order unchanged.
- Loading or load failure → the Dashboard's existing progress, or error with retry.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Each asset card MUST have a header with a house icon in a tinted circle, the asset's name as the card title and its "As at" date beneath it, and the better-off badge on the right.
- **FR-002**: The badge MUST read "You Are Better Off" (green, rising-trend icon) when valuation − cash invested − debt is zero or more, and "You Are Worse Off" (red, falling-trend icon) when negative; it MUST NOT show without a valuation.
- **FR-003**: Below the header, the card MUST show three sections in this order, separated by vertical dividers on wide screens: Total Cash Invested, Better Off By (Worse Off By when negative), Ownership Structure.
- **FR-004**: Total Cash Invested MUST show the chart's latest cumulative position with its sign reversed (money put in shows positive) as a large figure, with the note "Total contributed to date".
- **FR-005**: Better Off By MUST show valuation − cash invested − debt as a large figure with an explicit sign, green when zero or more and red (as Worse Off By) when negative, and a sentence stating the same amount as being ahead of (or behind) the total cash invested if sold today after repaying the loan.
- **FR-006**: Ownership Structure MUST show a horizontal bar split by debt ÷ valuation (blue) and the remainder (green), each capped to 0–100%; beneath it, on the left, Debt with its whole percentage and amount; on the right, Your Equity with its whole percentage and amount (valuation − debt). The two percentages MUST add to 100%. No debt MUST give all equity and otherwise debt at or above the valuation MUST give all debt, in that order, so a $0 valuation never divides by zero.
- **FR-007**: Debt MUST show as a positive amount in Ownership Structure; its value is the existing debt figure (058 FR-014) with its sign reversed.
- **FR-008**: Below the sections, after a horizontal divider, the card MUST show a heading row "Cash Invested Over Time" with, on the right, "Total As At <Month Year>:" and the latest cash invested as a positive amount; the row's total MUST be omitted when there are no months.
- **FR-009**: The chart MUST keep its current data, month order (newest left), 12-month view and horizontal scroll, and its axis that always includes zero, and MUST be restyled to the screenshot: points on the line, a shaded area between the line and zero, and faint guides.
- **FR-010**: The chart's popup MUST show the month, then Cash Invested (the point's position with its sign reversed), Income and Expense.
- **FR-011**: The word "Outlay" MUST NOT appear anywhere on the card, its popup, its screen-reader text or its tooltips; "Cash Invested" replaces it.
- **FR-012**: Each of the four section headings MUST have an information icon whose tooltip, reachable by hover and keyboard focus, explains its figure: Total Cash Invested (expenses less income on the asset's accounts, to date), Better Off By (valuation less debt less total cash invested), Ownership Structure (debt and equity as shares of the latest valuation), Cash Invested Over Time (the running total by month).
- **FR-013**: The card's amounts (section figures, Ownership amounts, chart total and the Better Off By sentence) MUST show in the asset's currency rounded to whole units, as in the screenshot; the chart popup keeps its full precision.
- **FR-014**: The four figure tiles (Valuation, Outlay, Debt, Net Position) MUST be replaced by this layout; the latest valuation amount and date no longer show on the card.
- **FR-015**: The card MUST work in both themes, by keyboard, with screen readers (each figure, percentage and badge available as text) and on narrow screens, stacking sections vertically.

### Key Entities *(include if feature involves data)*

- **Cash Invested**: The asset's latest cumulative position (058) with its sign reversed: what the user has put in, net of income.
- **Better Off By**: Latest valuation − cash invested − debt (the existing Net Position, 058 FR-012).
- **Equity**: Latest valuation − debt.
- **Debt Share / Equity Share**: Debt ÷ valuation and its remainder, as whole percentages adding to 100%.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [ ] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: For every asset card, Better Off By, Equity and both percentages equal the figures worked out by hand from the valuation, debt and cash invested, to the whole unit.
- **SC-002**: A user can tell whether they are better or worse off from the badge alone, without reading a number.
- **SC-003**: The card matches the screenshot's layout on a desktop-width screen, apart from the recorded clarifications (equity amount, month order, popup rows, wording).
- **SC-004**: The word "Outlay" appears 0 times on the Dashboard.
- **SC-005**: Every figure, tooltip and chart point is reachable and readable by keyboard and screen reader, in both themes.

## Out Of Scope

- None

## Assumptions

- The card applies to every asset that has a net position chart (058 FR-001), whatever kind of asset it is; the house icon is used for all of them.
- The header reads "As at <last day of month>", as in the screenshot; the other Dashboard cards keep "As of".
- The Dashboard data response already carries everything needed (latest valuation, debt, monthly position, income and expense; 058 FR-011): no server or endpoint change.
- Which assets get a card, how positions, income, expense and debt are calculated, and card order are unchanged (058).
- Labels and headings are in Title Case (WEB-001), so the screenshot's "You are better off" and "Total as at" become "You Are Better Off" and "Total As At"; notes and explanatory sentences stay in sentence case.
- Colours, the badge, the bar and the shaded area use the existing theme tokens (chart blue for debt and the line, green and red for better and worse off); tooltips use the existing tooltip primitive.
- Whole-unit rounding of headline figures follows the screenshot; the popup keeps cents so it still explains each month exactly.
