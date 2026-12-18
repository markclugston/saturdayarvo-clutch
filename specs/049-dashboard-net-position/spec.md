# Feature Specification: Dashboard Net Position Card

**Feature Branch**: `049-dashboard-net-position`

**Created**: 2026-12-05

**Status**: Draft

**Input**: User description: "on the dashboard create a new group that sits above the cash at bank.  this card is \"Net Position\".  It is to show the Total Assets value, the Total Liabilities value and the Net with is total assets minus total liabilities.  just like with the other groups it is as at months end and follows the same rules around what data to use.

you will notice the card for assets is green if it goes higher, liabilities is red if it goes higher and net is green if it goes higher.  use the same colours as the other cards on the dashboard.  the cards are also tracking the movement from last month."

The attached image shows a "Net Position" card with the subtitle "A summary of your financial position at the end of the selected month." and "As at Nov 2026" at its top right. Below are three boxes side by side, each with an icon, a label with an information icon, an amount, "vs Oct 2026", and a badge holding an arrow and the signed change with the percentage change beneath it: Total Assets (blue-tinted box, bank icon, $842,317.56, green "↑ +$48,221.39", "+6.1%"), Total Liabilities (red-tinted box, card icon, $613,102.18, red "↑ +$12,438.77", "+2.1%") and Net Position (green-tinted box, bar-chart icon, $229,215.38, green "↑ +$35,782.62", "+18.5%").

## Clarifications

### Session 2026-12-05

- Change (after implementation): The user asked for "As at" to be removed and the month shown under each amount, as on the Cash at Bank month boxes. This replaces "As at" wherever the scenarios and the image mention it.
- Change (after implementation): The user asked for the subtitle to be removed, and for the boxes to be laid out like the Cash at Bank month boxes (left aligned, content width, not justified).
- Change (after implementation): The user asked for the information icons to be removed from the three boxes. The icons in the image and the mortgage note on Total Liabilities are no longer wanted.
- Q (implementation): The card cannot fit at 1920×1080 without shrinking the charts below their smallest height. What gives? → A: Allow scrolling; card and chart sizes stay.
- Q: What makes up Total Assets? → A: The total from the Assets screen, plus all account values above zero. Where an account's negative balance plus its available balance comes out above zero, that amount above zero counts as an asset.
- Q: What makes up Total Liabilities? → A: The total of all accounts with a negative balance. Where such an account has an available balance, it is added to the balance, bringing it closer to zero, and that number is used.
- Q: Should a mortgage with no linked account count towards Total Liabilities? → A: No. Only account values count. A mortgage counts only through its linked account's balance, and the Total Liabilities information icon says so.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - See Net Position At Month End (Priority: P1)

A user opens Dashboard and, in a new top card, reads their Total Assets, Total Liabilities and Net Position at the end of the latest completed month.

**Why this priority**: It is the feature.

**Independent Test**: With Nov 2026 month-end assets of $842,317.56 and liabilities of $613,102.18, each box shows "Nov 2026", those two amounts, and a Net Position of $229,215.38.

**Acceptance Scenarios**:

1. **Given** month-end data, **When** Dashboard opens, **Then** the Net Position card is the first card, above the Cash at Bank (End of Month) card.
2. **Given** the latest completed month is Nov 2026, **When** Dashboard opens, **Then** each box shows "Nov 2026" and its three amounts are the Nov 2026 month-end values.
3. **Given** Total Assets and Total Liabilities, **When** the card is drawn, **Then** Net Position equals Total Assets less Total Liabilities, and is shown with a minus sign when liabilities exceed assets.

---

### User Story 2 - See Movement From Last Month (Priority: P2)

On each box the user sees how much, and by what percentage, the amount moved against the month before, coloured by whether the move is good or bad.

**Why this priority**: Movement gives the amounts meaning, but the amounts are useful alone.

**Independent Test**: With Oct 2026 assets $794,096.17 and liabilities $600,663.41, and the Nov 2026 values above, the boxes show green "↑ +$48,221.39 / +6.1%", red "↑ +$12,438.77 / +2.1%" and green "↑ +$35,782.62 / +18.5%", each with "vs Oct 2026".

**Acceptance Scenarios**:

1. **Given** Total Assets or Net Position rose, **When** Dashboard opens, **Then** its badge is green with an up arrow and "+" sign; if it fell, red with a down arrow and "−" sign.
2. **Given** Total Liabilities rose, **When** Dashboard opens, **Then** its badge is red with an up arrow and "+" sign; if it fell, green with a down arrow and "−" sign.
3. **Given** any amount is unchanged, **When** Dashboard opens, **Then** its badge is amber with a no-change indicator, an unsigned $0.00 and 0.0%.
4. **Given** a screen reader, **When** the user reads a box, **Then** the amount, the direction (increase, decrease or no change), the change, the percentage and the comparison month are announced.

### Edge Cases

- No month end of data → the card shows an empty state saying why, as the other cards do.
- No data for the month before the latest month → each box shows its amount but no badge, percentage or "vs" line.
- Previous month's amount is zero → the badge shows the change but no percentage.
- Previous Net Position negative → the percentage is the change divided by the size of the previous amount, so its sign follows the direction of the change.
- No liabilities → Total Liabilities shows $0.00 and Net Position equals Total Assets.
- Account balance −$500,000 with an available amount of $40,000 → it adds $460,000 to Total Liabilities.
- Account balance −$1,000 with an available amount of $1,500 → its value is $500, which adds $500 to Total Assets.
- Account balance −$200 with no available amount → it adds $200 to Total Liabilities.
- Account balance $3,000 → it adds $3,000 to Total Assets.
- Mortgage with no linked account → it adds nothing to Total Liabilities; a mortgage linked to an account counts once, through that account's value.
- No assets, or no valuation on or before the month end → Total Assets shows $0.00.
- Several currencies → one Net Position card per currency, in that currency; currencies are never added together.
- Large amounts or narrow screens → boxes wrap below each other and nothing is cut off; the badge wraps below its amount when space runs out.
- Loading or load failure → the Dashboard's existing progress, or error with retry.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Dashboard MUST show a card titled "Net Position", with no subtitle, above the Cash at Bank (End of Month) card.
- **FR-002**: Each box MUST show its month (e.g. "Nov 2026") under its amount, as the Cash at Bank month boxes do. That month MUST be the latest completed month, the same month as the Cash at Bank card's Latest Month box.
- **FR-003**: The card MUST hold three boxes, in order: Total Assets, Total Liabilities and Net Position, each with its icon, label, amount, badge, percentage and "vs" line as in the image. The boxes MUST be laid out as the Cash at Bank month boxes are: left aligned and only as wide as their content, not stretched across the card. The percentage and "vs" month share the line beneath the badge.
- **FR-004**: Each account's month-end value MUST be its balance at the month end, except that when the balance is below zero and the account has an available amount on or before the month end, the available amount is added to the balance and the result is used.
- **FR-005**: Total Assets MUST be the total the Assets screen shows for the card's currency, taken at the month end (the sum of each asset's latest valuation on or before the month end; an asset with no valuation by then adds nothing), plus every account value (FR-004) above zero.
- **FR-006**: Total Liabilities MUST be the total of every account value (FR-004) below zero, shown as a positive amount. An account value of zero adds to neither total. Nothing else adds to Total Liabilities: a mortgage counts only through its linked account's balance, and a mortgage with no linked account adds nothing.
- **FR-007**: Net Position MUST equal Total Assets less Total Liabilities.
- **FR-008**: Month-end values MUST follow the same data rules as the Cash at Bank cards: the latest data on or before the month end, carried forward through months without new data.
- **FR-009**: Each box's badge MUST show the change from the month before (this month's amount less last month's) with an arrow and sign, and beneath it the percentage change (the change divided by the size of last month's amount, to one decimal place).
- **FR-010**: Badge colours MUST be: Total Assets and Net Position green when up, red when down; Total Liabilities red when up, green when down; amber for no change on any box. They MUST be the success, danger and warning colours the other Dashboard badges use.
- **FR-011**: Box backgrounds and icons MUST be tinted as in the image (Total Assets blue, Total Liabilities red, Net Position green), using the app's existing theme colours, readable in light and dark themes.
- **FR-012**: Each box's "vs" line MUST name the month compared against (e.g. "vs Oct 2026"). When that month has no data, the box MUST show no badge, percentage or "vs" line.
- **FR-013**: Direction MUST NOT be conveyed by colour alone: the arrow or indicator, the sign and an accessible label carry it too.
- **FR-015**: Each currency MUST have its own Net Position card, above that currency's Cash at Bank cards.
- **FR-016**: The charts MUST give up height to the new card, keeping their smallest height, below which the page scrolls. In Chrome at 1920×1080 the page scrolls vertically; this replaces 046 FR-011's no-scroll requirement. A screen tall enough for the content is still filled without scrolling.
- **FR-017**: The Dashboard's data response MUST add only what the card displays: per currency and month, the three totals. It MUST NOT add per-account or per-asset identifiers, names or amounts (046 FR-013).

### Key Entities *(include if feature involves data)*

- **Month-End Net Position**: Month, currency, Total Assets, Total Liabilities and Net Position at that month end.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: Every amount, change and percentage equals the value worked out by hand from the month-end data, to the cent and to one decimal place.
- **SC-002**: For rises, falls and no change on each of the three boxes, 100% of badges show the colour, arrow or indicator and sign set out in FR-010.
- **SC-003**: In Chrome at 1920×1080 with one currency, the three boxes fit on one line.
- **SC-004**: A user can tell, within 2 seconds of the page loading, whether their Net Position went up, down or stayed flat last month.

## Out Of Scope

- None

## Assumptions

- "As at months end" means the latest completed month, as on the Cash at Bank card; Dashboard has no month selector, so No way to choose a month is added (ARC-001).
- Month-end balances, available amounts and carry-forward follow the existing calculation (`src/Clutch.API/Domain/Dashboard/CashAtBankDelta.cs`); the account value rule in FR-004 is separate from cash at bank's, which is unchanged.
- The Assets screen totals each currency's latest valuations (`src/clutch-web/src/features/assets/AssetsPage.tsx`); for a past month end the same total is taken over valuations dated on or before it (`src/Clutch.API/Domain/Assets/AssetValuation.cs`).
- An account with a balance of zero or above uses its balance, even if it also has an available amount; the available amount is added only to a negative balance, as the user described.
- Badge colours, arrows, signs and the amber no-change badge match the Cash at Bank month boxes (047); amounts are formatted as elsewhere on Dashboard.
- The icons are a bank (Total Assets), a card (Total Liabilities) and a bar chart (Net Position), from the app's existing icon set.
- The Cash at Bank cards and their charts are unchanged apart from giving up height (FR-016).
- Existing sign-in, ownership, error format and data fetching behaviour apply unchanged (`.specify/docs/code-index.md`).
