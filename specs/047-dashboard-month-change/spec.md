# Feature Specification: Dashboard Month Change Badges

**Feature Branch**: `047-dashboard-month-change`

**Created**: 2026-12-04

**Status**: Draft

**Input**: User description: "adjust the cards in the dashboard as show in the attached image.  have them left aligned rather than taking the full width.  cover the increase, decrease and amber for no change."

The attached image shows each month box on the Cash at Bank (End of Month) card with, to the right of its amount, a coloured badge holding an arrow and the signed change (green up for an increase, red down for a decrease), and below the badge "vs" and the month before.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - See Each Month's Change At A Glance (Priority: P1)

A user opens Dashboard and, on each month box, sees how much cash at bank went up or down against the month before, coloured by direction.

**Why this priority**: It is the feature.

**Independent Test**: With month-end totals of $100 (Sep), $105 (Oct) and $133 (Nov), the Latest Month box shows a green "↑ +$28.00" badge with "vs Oct 2026" and the Prior Month box shows a green "↑ +$5.00" badge with "vs Sep 2026".

**Acceptance Scenarios**:

1. **Given** a month's total is higher than the month before, **When** Dashboard opens, **Then** its box shows a green badge with an up arrow, the change with a "+" sign, and "vs" the month before.
2. **Given** a month's total is lower than the month before, **When** Dashboard opens, **Then** its box shows a red badge with a down arrow and the change with a "−" sign.
3. **Given** a month's total equals the month before, **When** Dashboard opens, **Then** its box shows an amber badge with a no-change indicator and $0.00, unsigned.
4. **Given** a screen reader, **When** the user reads a box, **Then** the direction (increase, decrease or no change), the amount and the comparison month are announced.

---

### User Story 2 - Compact, Left-Aligned Month Boxes (Priority: P2)

The Latest Month and Prior Month boxes sit side by side from the left of the card, each only as wide as its content, instead of stretching across the full width.

**Why this priority**: Layout polish around the badges.

**Independent Test**: On a 1920-wide screen the two boxes start at the card's left edge, leave empty space to their right, and do not grow when the card widens.

**Acceptance Scenarios**:

1. **Given** a wide screen, **When** Dashboard opens, **Then** both boxes are content-width, left aligned, side by side.
2. **Given** a screen too narrow for both side by side, **When** Dashboard opens, **Then** the Prior Month box wraps below the Latest Month box, still left aligned, with nothing cut off.

### Edge Cases

- Only one charted month (the prior month is the first month of data) → the Latest Month box shows its badge; the Prior Month box shows no badge, since there is no earlier month to compare.
- Change of exactly zero → amber no-change badge, never green or red.
- Very large amounts → the badge and total stay on screen; the badge wraps below the amount rather than being cut off.
- Several currencies → each currency's card shows its own boxes and badges, in that currency.
- No accounts or no month to chart, loading, load failure → unchanged from today.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Each month box on the Cash at Bank (End of Month) card MUST show a badge with that month's change: its month-end total less the previous month-end total, in the card's currency.
- **FR-002**: An increase MUST show a green badge, an up arrow and a "+" sign; a decrease a red badge, a down arrow and a "−" sign; no change an amber badge, a no-change indicator and an unsigned zero.
- **FR-003**: Below each badge the box MUST show "vs" and the month compared against (e.g. "vs Oct 2026").
- **FR-004**: The badge MUST sit to the right of the box's amount, as in the image, and wrap below it when space runs out.
- **FR-005**: Direction MUST NOT be conveyed by colour alone: the arrow or indicator, the sign and an accessible label (increase, decrease, no change) carry it too.
- **FR-006**: The month boxes MUST be sized to their content and left aligned, side by side, wrapping onto the next line on narrow screens.
- **FR-007**: When the month before a box's month has no data, that box MUST show no badge and no "vs" line.
- **FR-008**: Badge colours MUST be readable in both light and dark themes.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [ ] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: For increase, decrease and no-change months, 100% of badges show the colour, arrow or indicator, sign and amount set out in FR-002.
- **SC-002**: Each badge's amount equals the difference between the two month-end totals it compares, to the cent.
- **SC-003**: In Chrome at 1920×1080, both month boxes fit on one line, left aligned, and Dashboard still fits without vertical scrolling.
- **SC-004**: A user can tell, within 2 seconds of the page loading, whether the latest month went up, down or stayed flat.

## Out Of Scope

- None

## Assumptions

- The change shown is the month-end change the Dashboard already returns (`src/Clutch.API/Domain/Dashboard/CashAtBankDelta.cs`); no new data or request is needed (settled decision).
- The Latest Month box keeps its label "Latest Month" (renamed in commit 4f73175); the image's "Last Month" is taken as the earlier wording.
- "Cards" means the Latest Month and Prior Month boxes on the Cash at Bank (End of Month) card; the cards' titles and the charts are unchanged.
- Green, red and amber use the app's existing success, danger and warning colours, so both themes are covered.
- The icon, total and month text in each box stay as they are today.
- Amounts are formatted as elsewhere on Dashboard, with the minus as shown in the image.
