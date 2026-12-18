# Feature Specification: Balance Sheet Tab

**Feature Branch**: `064-balance-sheet`

**Created**: 2026-12-10

**Status**: Draft

**Input**: User description: "Create a \"Balance Sheet\" tab directly below dashboard. on this tab we are to show assets and liabilities as seen on this screen shot. the liabilities are the accounts that have a negative balance. if an account has an available balance that when added to the negative balance is positive show the liability, however it should show the positive balance."

## Clarifications

### Session 2026-12-10

- Q: How should the Assets list show an asset that has no valuation on or before the "As of" month end? → A: Leave it off the Assets list and out of the Asset Allocation ring.
- Q: When there are more assets than the Asset Allocation ring can show in distinct colours, what should the ring and its legend do? → A: Show the 5 largest assets, and group the rest into one "Other" slice and legend row (applied above 6 assets, so the ring never exceeds 6 segments and never has an "Other" of one asset).

### Post-review changes 2026-12-10 (requested by the user)

- The Assets and Liabilities lists show at most 6 lines: above 6, the 5 largest and one "Other" line adding up the rest, so neither list scrolls.
- The Net Position Trend covers every month end from the user's first data to the latest completed month, never fewer than 13, with the newest month on the left.
- Asset and liability names are shown in full, never cut off or wrapped.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Open The Balance Sheet And See Assets And Liabilities (Priority: P1)

A user clicks a new "Balance Sheet" item in the left navigation, directly below Dashboard, and sees their assets and liabilities at the end of the latest completed month, each with its amount, its share of its own total, and a share bar, with the Assets and Liabilities totals above them.

![Balance Sheet mockup](references/balance-sheet-mockup.webp)

**Why this priority**: It is the feature.

**Independent Test**: With a Property asset valued $2,574,842.80 and a Superannuation asset valued $654,280.55, the Assets list shows both with their amounts, and with a −$872,416.32 account the Liabilities list shows it as $872,416.32.

**Acceptance Scenarios**:

1. **Given** a signed-in user, **When** they look at the left navigation, **Then** "Balance Sheet" appears directly below "Dashboard" and above "Accounts".
2. **Given** the user selects "Balance Sheet", **When** the page opens, **Then** the title "Balance Sheet" is shown with "As of" and the last day of the latest completed month beneath it.
3. **Given** assets exist, **When** the page opens, **Then** the Assets card lists one line per asset, largest first, each with an icon, name, month-end amount, percentage of Total Assets and a bar of that percentage, and its header shows the Total; above 6 assets it lists the 5 largest, then one "Other" line holding the rest's combined amount and share.
4. **Given** accounts with negative values exist, **When** the page opens, **Then** the Liabilities card lists one line per such account, largest first, each with an icon, the account's description, its amount shown as a positive number, percentage of Total Liabilities and a bar, and its header shows the Total; above 6 liabilities it lists the 5 largest, then one "Other" line holding the rest.
5. **Given** the user has no assets or no liabilities, **When** the page opens, **Then** that card shows its Total as $0.00 and a short empty message in place of lines.

---

### User Story 2 - See Totals And Change Since Last Month (Priority: P1)

Above the lists, three boxes show Total Assets, Total Liabilities and Net Position (assets minus liabilities), each with its change and percentage change against the month before.

**Why this priority**: It is the headline figure the lists add up to.

**Independent Test**: With Nov 2026 totals of $3,774,354.94 assets and $1,257,499.19 liabilities, and Oct 2026 assets of $3,779,617.61, the boxes show those totals, a Net Position of $2,516,855.75, and Total Assets "−$5,262.67, −0.1% vs Oct 2026".

**Acceptance Scenarios**:

1. **Given** month-end data, **When** the page opens, **Then** the boxes show Total Assets, Total Liabilities and Net Position for the latest completed month and each box's change in amount and percentage "vs" the prior month, as on the Dashboard Net Position card.
2. **Given** no data exists for the prior month, **When** the page opens, **Then** the boxes show their totals and no change.
3. **Given** the totals, **When** compared with the Assets and Liabilities cards, **Then** each box equals the Total in the matching card.

---

### User Story 3 - A Negative Account Offset By Its Available Balance (Priority: P1)

An account whose negative balance is brought above zero by its available balance is not a liability. It counts as an asset at that positive amount; only an account still negative after adding its available balance is a liability.

**Why this priority**: It decides what is owed and what is owned; a wrong rule misstates both totals.

**Independent Test**: With −$1,000 and $1,500 available, the account is not listed as a liability and contributes $500 to assets. With −$1,000 and $400 available, it is listed as a liability at $600.00.

**Acceptance Scenarios**:

1. **Given** an account with balance −$1,000 and available $400, **When** the page opens, **Then** the Liabilities card lists it at $600.00.
2. **Given** an account with balance −$1,000 and available $1,500, **When** the page opens, **Then** it is not in Liabilities and $500.00 is counted in Assets.
3. **Given** an account with a negative balance and no available amount, **When** the page opens, **Then** it is listed in Liabilities at the balance as a positive number.
4. **Given** an account with a positive balance, **When** the page opens, **Then** it is not in Liabilities and its balance counts in Assets.

---

### User Story 4 - See Net Position Over Time (Priority: P2)

A "Net Position Trend" card plots Net Position at each month end from the user's first data, and at least the last 13 month ends, so the user can see its direction.

**Why this priority**: It shows direction but not what the position is.

**Independent Test**: With data for every month from Nov 2025 to Nov 2026, the chart plots 13 points, one per month end, ending at the Net Position in the boxes.

**Acceptance Scenarios**:

1. **Given** month-end data, **When** the page opens, **Then** the chart shows one point per month end from the user's first data (or 12 months before the latest completed month, whichever is earlier) to the latest, newest on the left, with a month axis and a currency axis including $0.
2. **Given** a month before the user's first data, **When** the chart is drawn, **Then** that month has no point.

---

### User Story 5 - See How Assets Are Allocated (Priority: P2)

An "Asset Allocation" card shows a ring split by asset with Total Assets in the centre, and a legend listing each asset with its percentage.

**Why this priority**: It repeats the Assets card's percentages visually.

**Independent Test**: With assets of 68%, 17%, 9%, 3%, 1% and 1%, the ring has six segments, the legend lists them largest first with those percentages, and the centre shows the Total Assets.

**Acceptance Scenarios**:

1. **Given** assets with value, **When** the page opens, **Then** the ring has one segment per asset sized by its share, each in the colour shown beside it in the legend.
2. **Given** more than 6 assets with value, **When** the page opens, **Then** the ring and legend show the 5 largest, then one "Other" segment and legend row holding the rest's combined amount and share.
3. **Given** no assets with value, **When** the page opens, **Then** the card shows an empty message instead of a ring.

---

### Edge Cases

- Accounts and assets in different currencies are never combined: the page shows one set of boxes, lists and charts per currency, ordered by currency code (settled, 049).
- A liability percentage is of Total Liabilities and an asset percentage is of Total Assets; percentages are whole numbers, and a share under 1% shows as "<1%" with a visible bar.
- No accounts and no assets: the page shows zero totals and empty messages, not an error.
- Asset and liability names are shown in full, never cut off or wrapped.
- An asset valued at zero is listed at $0.00 and 0%, with no ring segment.
- An asset with no valuation on or before the month end is not listed and has no ring segment; it adds nothing to Total Assets.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST add a "Balance Sheet" item to the left navigation directly below "Dashboard", with an icon in the style of the other items, highlighted when its page is open.
- **FR-002**: System MUST show the page as in the referenced image: title, "As of" date, three total boxes, Assets and Liabilities cards side by side, then Net Position Trend and Asset Allocation cards side by side.
- **FR-003**: System MUST base every figure on the end of the latest completed month, the same month the Dashboard Net Position card uses, and show that month's last day after "As of".
- **FR-004**: System MUST list in Assets each asset with its latest valuation on or before that month end, including the Savings system asset, and show its share of Total Assets. An asset with no valuation by that month end is not listed.
- **FR-005**: System MUST value each account as its balance, plus its available amount only where the balance is negative (the existing account value rule), and treat an account as a liability only where that value is below zero.
- **FR-006**: System MUST list in Liabilities one line per liability account, showing the account value as a positive amount and its share of Total Liabilities.
- **FR-007**: System MUST show Total Assets, Total Liabilities and Net Position (Total Assets minus Total Liabilities) equal to the figures on the Dashboard Net Position card for the same month and currency.
- **FR-008**: System MUST show each total box's change in amount and in percentage against the prior month end, coloured as on the Dashboard Net Position card (assets and net green when higher, liabilities red when higher).
- **FR-009**: System MUST order the Assets and Liabilities lines largest first and, above 6 lines, show the 5 largest then one "Other" line holding the rest's combined amount and share, so neither list scrolls.
- **FR-010**: System MUST plot Net Position in the Net Position Trend card at each month end from the user's first data to the latest completed month, never fewer than 13 (from 12 months before the latest), with the newest month on the left.
- **FR-011**: System MUST show in Asset Allocation a ring with one segment per asset with value, and, above 6 assets, the 5 largest then one "Other" segment for the rest, Total Assets in its centre, and a legend of each segment's percentage in the same order. The Assets card groups its lines the same way (FR-009).
- **FR-012**: System MUST show only the signed-in user's own accounts and assets, and MUST NOT allow this page to change any data.
- **FR-013**: System MUST follow the Clutch style guide, including themes, accessible names for charts and bars, and keyboard access to the navigation item.

### Key Entities *(include if feature involves data)*

- **Balance Sheet**: A per-currency view at a month end: Total Assets, Total Liabilities, Net Position and each against the prior month.
- **Asset line**: An asset's name, month-end amount and share of Total Assets (read from existing asset valuations and the Savings system asset).
- **Liability line**: A negative-value account's description, its amount as a positive number and share of Total Liabilities (read from existing account balances and available balances).

### Constitution Scope

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: A user reaches the Balance Sheet from the navigation in one click, and sees all figures within the time the Dashboard takes to show its own.
- **SC-002**: For every currency and month, the Balance Sheet's Total Assets, Total Liabilities and Net Position match the Dashboard Net Position card to the cent.
- **SC-003**: The Assets and Liabilities lines each add up to their card's Total, to the cent, in 100% of tested data sets.
- **SC-004**: In every tested negative-balance case (no available amount, available that leaves it negative, available that brings it above zero), the account appears on the correct side at the correct amount.
- **SC-005**: A user can tell from the page alone, without other screens, what they own, what they owe and whether the net figure rose or fell since last month.

## Out Of Scope

- None

## Assumptions

- The account value rule already in the code settles the user's sentence on available balances: the available amount is added only to a negative balance, a result above zero counts as an asset at that positive amount (as Savings does), and a result below zero is a liability shown as a positive number (`src/Clutch.API/Domain/Assets/Savings.cs`, `Domain/Dashboard/NetPosition.cs`).
- Mortgages count as liabilities only through their linked account's balance, as on the Dashboard (049).
- The "As of" date, month-end figures and prior-month comparison follow the Dashboard Net Position card (`src/Clutch.API/Domain/Dashboard/`, `monthText.ts`).
- Icons, colours and share-bar colours follow the style guide and the image's intent; the image's sample names and amounts are illustrative.
- Percentages are of the card's own total, rounded to whole numbers.
- Sign-in, ownership, error format and the other settled behaviours in `.specify/docs/code-index.md` apply unchanged.

## References

- [references/balance-sheet-mockup.webp](references/balance-sheet-mockup.webp): the intended Balance Sheet page: navigation position, total boxes with change, Assets and Liabilities lists with shares and bars, Net Position Trend line chart and Asset Allocation ring.
