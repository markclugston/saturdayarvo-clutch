# Feature Specification: Dashboard Cash At Bank Delta

**Feature Branch**: `045-dashboard-cash-delta`

**Created**: 2026-12-03

**Status**: Draft

**Input**: User description: "create a new tab above the accounts tab.  Called "Dashboard".  In this dashboard there will be a chart.  Called "Cash at Bank Delta" which will show at the end of each month the difference from the prior month balance.  if i had $100 in the bank last month and i now have $150.  the graph will be a bar chart showing $50 for this month.  This chart is to show all the data available fitting in 12 months of data before needing a scroll bar to see the rest.  This is to look at all accounts and sum up the values.  it should also look at available amount if provided as this may be the redraw on a loan.  if there is no data for the exact last day of the month, go back to the nearest transaction or available amount, even if its from a prior month.  if available amount is provided it takes precedence over balances."

## Clarifications

### Session 2026-12-03

- Q: Once an account has an available amount, should a newer transaction balance replace it in later months? → A: No. From the date of its first available amount only available amounts are used, carried forward; earlier month ends use transaction balances.
- Q: In the month an account changes from transaction balances to available amounts, should that jump show? → A: Yes, the bar includes the full change. Hovering a bar shows the available balance and the balance, with "-" where there is no available balance.
- Q: Whose available balance and balance should the hover show? → A: One line per account with its available balance and balance at that month end, each "-" if it has none.
- Q: Which side holds the most recent month? → A: The left. Months run newest to oldest, and scrolling right shows older months.
- Q: What else does the card show? → A: The cash at bank (sum of all accounts) for two months (see below).
- Q: Should the current month show? → A: No, it has not ended. The chart and the card start at the most recent completed month; the card also shows the month before it.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - See Monthly Change In Cash At Bank (Priority: P1)

A user opens Dashboard and sees a bar chart, "Cash At Bank Delta", showing for each month how much their combined month-end cash rose or fell against the previous month end.

**Why this priority**: It is the feature.

**Independent Test**: With month-end balances of $100 and then $150, the later month shows a $50 bar.

**Acceptance Scenarios**:

1. **Given** a signed-in user, **When** they view the navigation, **Then** "Dashboard" appears directly above "Accounts".
2. **Given** a combined balance of $100 at last month end and $150 this month, **When** Dashboard opens, **Then** this month's bar shows $50.
3. **Given** the combined balance fell from $150 to $120, **When** Dashboard opens, **Then** that month's bar shows −$30, below zero.
4. **Given** two accounts that rose by $50 and fell by $20 in a month, **When** Dashboard opens, **Then** that month shows $30.
5. **Given** no transaction or available amount on the last day of a month, **When** the month-end value is worked out, **Then** the latest earlier one is used, even from a prior month.

---

### User Story 2 - Use Available Amount Over Balance (Priority: P2)

Once an account has an available amount (such as loan redraw), the chart counts available amounts instead of transaction balances.

**Why this priority**: Without it, redraw accounts misstate the cash the user can use.

**Independent Test**: Give an account both values and confirm the chart follows the available amount.

**Acceptance Scenarios**:

1. **Given** an account with an available amount and a balance on or before a month end, **When** the chart is drawn, **Then** only the available amount is counted.
2. **Given** an available amount dated 15 March and a balance dated 28 April, **When** April's value is worked out, **Then** the 15 March available amount is counted.
3. **Given** an account with no available amount, **When** the chart is drawn, **Then** its transaction balance is counted.
4. **Given** two accounts, one without an available amount, **When** the user hovers a month's bar, **Then** each account has a line with its available balance and balance, and the missing one shows "-".

---

### User Story 3 - Scroll Back Through History (Priority: P3)

A user with more than a year of data sees 12 months at once and scrolls to see the rest.

**Why this priority**: Recent months are useful without scrolling.

**Independent Test**: With 30 months of data, 12 are in view and the other 18 are reached by scrolling.

**Acceptance Scenarios**:

1. **Given** more than 12 months of bars, **When** Dashboard opens, **Then** the latest 12 are in view, newest on the left, and scrolling right reaches the earlier ones.
2. **Given** 12 or fewer months of bars, **When** Dashboard opens, **Then** all are in view with no scroll bar.

### Edge Cases

- No accounts, or fewer than two month ends with data → the chart card shows an empty state saying why.
- A month with no new data → its value carries forward and the delta is zero.
- Account with no balance and no available amount → it counts as zero.
- Account first recorded with $10,000 in a month → counts as zero before it, so that month rises by $10,000.
- Account changes from transaction balance to available amount → the full difference shows in that month.
- Transaction without a balance → ignored; balances are never calculated from amounts.
- Several balance-bearing transactions on one day → the last of that day counts.
- Current month → not shown, as it has not ended.
- Loading or load failure → progress shown, or an error with a retry.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST show a "Dashboard" navigation item directly above "Accounts" that opens the Dashboard page.
- **FR-002**: Dashboard MUST show a bar chart titled "Cash at Bank (End of Month)" with one bar per month: that month-end total minus the prior month-end total.
- **FR-003**: A month-end total MUST be the sum of one value from each of the user's own accounts.
- **FR-004**: An account's month-end value MUST be its latest available amount dated on or before the month end, looking back as far as needed, whatever newer transaction balances exist.
- **FR-005**: Only where an account has no available amount dated on or before the month end MUST its latest transaction balance dated on or before it be used, looking back as far as needed.
- **FR-006**: An account with no value dated on or before a month end MUST count as zero at that month end, so its first value shows as a change in that month.
- **FR-007**: The chart MUST run from the first month that has a prior month end to compare with, through the most recent completed month, with no months skipped.
- **FR-008**: The chart MUST fit 12 months in view, scroll horizontally for more, and open at the latest months. Months MUST run left to right from newest to oldest, starting at the left of the plot.
- **FR-013**: Each chart's card MUST show the cash at bank (the month-end total of FR-003) for the most recent completed month and for the month before it. The current month MUST NOT be shown. Superseded in part: 046 FR-001 puts these on the line chart card only.
- **FR-009**: Increases and decreases MUST be distinguishable without relying on colour, and each month's amount MUST be available as text.
- **FR-010**: Amounts in different currencies MUST NOT be added together; each currency gets its own labelled chart.
- **FR-011**: The month in which an account changes from its transaction balance to an available amount MUST include the full difference in that month's bar.
- **FR-012**: Hovering a month's bar MUST show one line per account in that chart, with its latest available balance and latest transaction balance on or before the month end, each shown as "-" if it has none. Superseded: 046 FR-012 removes the panel.

### Key Entities *(include if feature involves data)*

- **Account**: The user's account, with one currency.
- **Transaction Balance**: The balance recorded on a transaction, on its date; optional.
- **Available Amount**: A dated amount the user recorded for an account; one per date.
- **Monthly Delta**: Month, currency and the change in combined value from the prior month end.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: A user reaches the chart in one click from any page.
- **SC-002**: Every bar equals the difference of the two month-end totals worked out by hand, to the currency's smallest unit.
- **SC-003**: The latest 12 months are readable on opening without scrolling, on a desktop-width screen.
- **SC-004**: Opening Dashboard shows the chart or visible progress within 500ms.

## Out Of Scope

- None

## Assumptions

- Dashboard holds only this chart. The page shown after sign-in stays Accounts.
- Balances and available amounts are summed with the sign they are stored with; a negative balance reduces the total. Superseded for transaction balances by `specs/046-dashboard-cash-balance/spec.md` FR-009; "the page shown after sign-in stays Accounts" is superseded by its FR-010.
- Currency conversion does not exist, hence FR-010; with one currency there is one chart.
- On narrow screens fewer than 12 months may be in view, with the rest reached by scrolling.
- Existing sign-in, account ownership, error format and data fetching behaviour apply unchanged (`.specify/docs/code-index.md`).
