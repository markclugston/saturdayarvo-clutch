# Feature Specification: Dashboard Cash At Bank Balance Chart

**Feature Branch**: `046-dashboard-cash-balance`

**Created**: 2026-12-03

**Status**: Draft

**Input**: User description: "on the dashboard add a second card to show \"Cash at Bank (End of Month)\"  this will be a line chart that will show the Cash at bank as calculated in the Delta chart.  but this isnt showing the delta but rather the full value.  show it with most recent value to the left and 12 months before scrolling.  for each month when hover on the point show the value."

## Clarifications

### Session 2026-12-03

- Q: Should the line chart include the first month of data, which the delta chart leaves out? → A: No. It shows the same months as the delta chart; with only one month end of data the card shows an empty state.

### Session 2026-12-04

- Q: How should a negative balance on an account with no available amount count? → A: As zero, in both charts. It indicates a mortgage or loan, which must not affect cash at bank; redraw is represented by the available amount.
- Q: Which page should open first? → A: Dashboard, not Accounts.
- Q: Should Dashboard fit without vertical scrolling? → A: Yes, in Chrome at 1920×1080, filling the height.
- Q: May Back from an Assets page return to Dashboard? → A: Yes.
- Q: Should the delta chart keep its hover panel? → A: No. Remove it.
- Q: Which card goes on top? → A: Cash at Bank, with the Last Month / Prior Month boxes; the delta card is below. This replaces the earlier "second card" order.
- Q: Should the line chart's amount axis always start from zero, as the delta chart's does? → A: Yes. The axis always includes zero, extending below it for negative totals.
- Q: "Remove un-needed API calls". → A: Taken as the data the Dashboard's one request returns that nothing displays: each chart's accounts and each month's per-account amounts (FR-013).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - See Cash At Bank Over Time (Priority: P1)

A user opens Dashboard and sees, in its top card, a line chart of their combined cash at bank at each month end, and reads any month's value from its point.

**Why this priority**: It is the feature.

**Independent Test**: With month-end totals of $80 (first month of data), $100 and then $150, the line has points for $100 and $150 only, not $80 or $50.

**Acceptance Scenarios**:

1. **Given** month-end totals of $80 (first month of data), $100 and then $150, **When** Dashboard opens, **Then** the latest month's point is at $150 and the first month has no point.
2. **Given** a month's point, **When** the user hovers or keyboard-focuses it, **Then** the month and its cash at bank are shown.
3. **Given** accounts with available amounts and transaction balances, **When** the line is drawn, **Then** each month's value equals the total the delta chart is calculated from.
4. **Given** a month with no new data, **When** the line is drawn, **Then** its point carries the previous month's value.

---

### User Story 2 - Scroll Back Through History (Priority: P2)

A user with more than a year of data sees the latest 12 months and scrolls to see older ones.

**Why this priority**: Recent months are useful without scrolling.

**Independent Test**: With 30 charted months, 12 are in view and the other 18 are reached by scrolling.

**Acceptance Scenarios**:

1. **Given** more than 12 months, **When** Dashboard opens, **Then** the latest 12 are in view, newest on the left, and scrolling right reaches older months.
2. **Given** 12 or fewer months, **When** Dashboard opens, **Then** all are in view with no scroll bar.

### Edge Cases

- No accounts, or no month to chart (including only one month end of data) → an empty state saying why, as on the delta card.
- Account with a negative balance and no available amount on or before a month end → it counts as zero at that month end.
- Zero or negative total → the point is plotted at or below zero and its value shows the sign.
- One month to chart → a single point, still hoverable.
- Loading or load failure → the Dashboard's existing progress, or error with retry.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Dashboard MUST show a card containing a line chart of cash at bank, above the delta chart's card. The Last Month / Prior Month boxes MUST be on this card, not the delta card.
- **FR-002**: The new card MUST be titled "Cash at Bank (End of Month)" and the existing delta card MUST be retitled "Cash at Bank Delta (End of Month)".
- **FR-003**: The line MUST have one point per month, valued at that month-end total as the delta chart calculates it, not the change.
- **FR-004**: The chart MUST cover the same months as the delta chart: from the month after the first month with data through the most recent completed month, none skipped.
- **FR-005**: Months MUST run left to right from newest to oldest, with 12 in view on opening and older months reached by horizontal scroll.
- **FR-006**: Hovering or keyboard-focusing a point MUST show its month and cash at bank.
- **FR-007**: Each currency MUST have its own line chart card, directly above that currency's delta card; currencies are never added together.
- **FR-008**: The line chart's amount axis MUST always include zero, extending below it for negative totals.

- **FR-009**: In both charts and the Last Month / Prior Month totals, an account with no available amount on or before a month end and a balance below zero MUST count as zero.
- **FR-010**: Dashboard MUST be the page shown when the user first opens the application or signs in. A URL naming another page still opens that page. Back from an Assets page to the root URL MUST return to Dashboard when Assets was opened from it.
- **FR-011**: With one currency, Dashboard's two cards MUST fill the full height of the content area without vertical scrolling in Chrome on a 1920×1080 screen. Where the screen is too short, the charts keep their smallest height and the page scrolls.

- **FR-012**: The delta chart MUST NOT show a panel on hover or focus. This replaces 045 FR-012; each bar keeps its month and signed amount as text and accessible name.
- **FR-013**: The Dashboard's data response MUST contain only what the page displays: each chart's currency and, per month, the month, total and delta. It MUST NOT contain account identifiers, descriptions or per-account amounts, and account descriptions MUST NOT be read. This replaces the account data of 045.

### Key Entities *(include if feature involves data)*

- **Month-End Total**: Month, currency and the combined cash at bank at that month end.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: Every point equals the month-end total worked out by hand, to the currency's smallest unit.
- **SC-002**: The latest 12 months are readable on opening without scrolling, on a desktop-width screen.
- **SC-003**: A user reads any visible month's value with one hover.

## Out Of Scope

- None

## Assumptions

- Month-end totals follow the existing calculation (`src/Clutch.API/Domain/Dashboard/CashAtBankDelta.cs`), including available amount precedence and carry-forward, changed only by FR-009; the dashboard already receives them. FR-013 removes data from the response without changing any total or delta.
- Apart from its title, FR-009 and the sizing for FR-011, the delta card is unchanged: its bars (its hover panel is removed, FR-012); the Last Month / Prior Month totals move to the line card (FR-001).
- The hover shows only month and value, with no per-account breakdown.
- On narrow screens fewer than 12 months may be in view.
- Existing sign-in, account ownership, error format and data fetching behaviour apply unchanged (`.specify/docs/code-index.md`).
