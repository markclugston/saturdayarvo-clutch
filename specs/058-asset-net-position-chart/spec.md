# Feature Specification: Asset Net Position Chart

**Feature Branch**: `058-asset-net-position-chart`

**Created**: 2026-12-07

**Status**: Draft

**Input**: User description: "for each asset that has both income and expenses configured, that means accounts for both and descriptions are mandatory for income if an account is selected.  Add a new dashboard chart for each asset matching this criteria.  The name of the dashboard must be the name of the asset.  It is to show a line chart showing month my month net position.  That is income less expense, accumulating over time.  so if last month showed a loss of $500 and this month had another loss of $500, the position on the chart for last month will be -$500 a this months position will be -$1000.  when you hover over a point just like with the other dashboard you will get a popup over the point.  in the popup it will show 3 values.  first is the over all position.  so the value of the point on the chart.  the other two are that months income value and expense value."

## Clarifications

### Session 2026-12-07

- Q: When a linked income or expense account uses a different currency from the asset, how should the chart treat that account's transactions? → A: Only accounts in the asset's currency count; others are left out, and a side counts as present only if it has at least one account in the asset's currency.
- Q: Which transactions count toward a month's income and expense? → A: Net movement, by the account's description rule (an expense account with no descriptions matches all its transactions). Refined for income accounts by the next answer.
- Q: If one account is linked to an asset as both income and expense, which side does a matching transaction count on? → A: An account may be both, as long as the expense entry has at least one description (without one it would claim every transaction, income included). A transaction matching the income entry's descriptions counts once, as income. Expense accounts are loan accounts, and a payment into one is an expense. With descriptions, direction decides: an income account counts matching deposits (positive amounts) as income only, and an expense account counts matching withdrawals (negative amounts) as expense only. An expense account with no descriptions is a loan account and counts every incoming transaction as expense (outgoing ones count nothing). (Revised after the first version refused the same account on both sides.)
- Q: Does the income-or-expense rule apply within one asset or across all assets? → A: Within one asset only. An expense account is a single-purpose loan account, such as a mortgage.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - See An Asset's Running Net Position (Priority: P1)

A user whose asset has income and expense accounts opens Dashboard and sees a card named after the asset, with a line chart of its net position at each month: income less expense, accumulated from month to month.

**Why this priority**: It is the feature.

**Independent Test**: With monthly income less expense of -$500 then -$500, the line has points at -$500 and -$1,000.

**Acceptance Scenarios**:

1. **Given** an asset with income and expense accounts, **When** Dashboard opens, **Then** a card titled with the asset's name shows a line chart of its net position.
2. **Given** months netting -$500 and -$500, **When** the line is drawn, **Then** the first month's point is -$500 and the second's is -$1,000.
3. **Given** a month with income $2,000 and expense $800 after a position of -$500, **When** the line is drawn, **Then** that month's point is $700.
4. **Given** a month with no income or expense, **When** the line is drawn, **Then** its point carries the previous month's position.
5. **Given** two qualifying assets, **When** Dashboard opens, **Then** each has its own card and line, and neither includes the other's amounts.

---

### User Story 2 - Read A Month's Position, Income And Expense (Priority: P1)

A user hovers or keyboard-focuses a point and sees a panel over it with three values: the overall position (the point's value), that month's income and that month's expense.

**Why this priority**: The breakdown explains each movement of the line.

**Independent Test**: Hover the point for a month with income $2,000 and expense $800 after -$500: the panel shows $700, $2,000 and $800.

**Acceptance Scenarios**:

1. **Given** a point, **When** the user hovers or focuses it, **Then** a panel opens over the point showing the month, the overall position, that month's income and that month's expense.
2. **Given** the panel is open, **When** the user moves off or leaves the point, **Then** it closes.
3. **Given** a month with no income or no expense, **When** its panel opens, **Then** that value shows as zero.

---

### User Story 3 - Only Fully Configured Assets Get A Chart (Priority: P1)

An asset gets a card only when it has at least one income account and at least one expense account, an income account can only be saved with at least one description, and no account can be both an income and an expense account on the same asset.

**Why this priority**: The chart needs both sides defined to mean anything.

**Independent Test**: Assets with only income accounts, only expense accounts, and neither show no card; an asset with both shows one.

**Acceptance Scenarios**:

1. **Given** an asset with income accounts but no expense accounts, or the reverse, or neither, **When** Dashboard opens, **Then** it has no card.
2. **Given** an asset with both, **When** an income account is linked with no descriptions and the user saves, **Then** the save is rejected with a message on that account.
3. **Given** an income account with at least one description, **When** the user saves, **Then** the asset saves.
4. **Given** an expense account with no descriptions, **When** the user saves, **Then** it saves, as today.
5. **Given** an asset that stops having both sides, **When** Dashboard opens, **Then** its card is gone.
6. **Given** an account already linked as an income account, **When** the user also links it as an expense account on the same asset and saves, **Then** the save is rejected with a message on that expense account.

---

### User Story 4 - See The Asset's Valuation, Outlay, Debt And Net Position (Priority: P2)

Above each asset's chart, on the same card, the user sees four figures: the latest valuation with its date, the outlay (the chart's latest cumulative position), the debt, and the net position.

**Why this priority**: It puts the asset's worth next to its cash result.

**Independent Test**: With valuations of $400,000 on 1 Jun and $420,000 on 1 Sep, an outlay of -$136,356.48 and a debt of -$200,000, the card shows Valuation $420,000 (1 Sep), Outlay -$136,356.48, Debt -$200,000.00 and Net Position $83,643.52.

**Acceptance Scenarios**:

1. **Given** an asset with a chart and valuations, **When** Dashboard opens, **Then** the asset's card shows, above the chart, the valuation with the latest date and that date.
2. **Given** two valuations on different dates, **When** the card shows, **Then** it shows the one with the later date, whatever order they were added in.
3. **Given** an asset with a chart but no valuation, **When** the card shows, **Then** it says there is no valuation yet instead of an amount, and shows no Net Position.
5. **Given** a chart whose latest month's position is -$136,356.48, **When** the card shows, **Then** Outlay is -$136,356.48.
6. **Given** expense accounts without descriptions whose latest balances are -$200,000 and +$5,000, **When** the card shows, **Then** Debt is -$200,000.00 (a positive balance counts as $0).
7. **Given** valuation $1,594,000, outlay -$136,356.48 and debt $0, **When** the card shows, **Then** Net Position is $1,457,643.52, green; when the result is negative it is red.
4. **Given** a new valuation is added on Edit Asset, **When** the user returns to Dashboard, **Then** the card shows it.

### Edge Cases

- Income account with no descriptions on an asset saved before this change → the asset has no card until the user adds one; nothing stored is changed or deleted.
- Account linked as both income and expense with no expense descriptions (saved before this change) → the asset has no card until the user adds an expense description or removes a link; nothing stored is changed or deleted.
- Asset with both sides but no matching income or expense in any month → an empty state saying why.
- Months before the first month with income or expense → not shown.
- Account deleted, unlinking it from the asset → the card follows the remaining accounts, or disappears if a side is empty.
- Linked account in a different currency from the asset → left out; if that leaves a side with no account in the asset's currency, the asset has no card.
- Zero or negative position → plotted at or below zero, with its sign shown.
- One month to chart → a single point, still hoverable.
- Loading or load failure → the Dashboard's existing progress, or error with retry.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Dashboard MUST show one card per asset that has at least one income account and at least one expense account in the asset's currency, titled with the asset's name exactly. Linked accounts in another currency are left out of the qualifying test and of every amount. An asset with an account linked as both income and expense whose expense entry has no descriptions (possible only in data saved before FR-013) has no card.
- **FR-002**: Dashboard MUST NOT show a card for an asset missing either side.
- **FR-003**: On Edit Asset, an income account MUST have at least one description to save; the server MUST reject a save without one, naming the account's field, and the UI MUST show the same message. Expense accounts keep their optional descriptions.
- **FR-013**: On Edit Asset, an account MAY be linked to the same asset as both an income account and an expense account only when the expense entry has at least one description. The server MUST reject a save that links it with none, naming the expense entry's descriptions field, and the UI MUST show the same message there. A transaction that matches both entries counts once, as income. The rule applies within one asset only; other assets' links are not checked.
- **FR-004**: The card MUST contain a line chart with one point per month. A month's income is the matching incoming transactions on the asset's income accounts. A month's expense is the matching outgoing transactions on its expense accounts that have descriptions; an expense account with no descriptions (a loan account) instead adds all its incoming transactions and ignores its outgoing ones. Outgoing transactions on income accounts and incoming ones on described expense accounts count nothing. A transaction an income entry matches on the same account counts once, as income. A transaction matches by its account's description rule; an expense account with no descriptions matches all its transactions. A point's value is the sum of (income less expense) for that month and every earlier month.
- **FR-005**: A month with no income or expense MUST carry the previous position forward.
- **FR-006**: The chart MUST run from the first month with income or expense through the most recent completed month, none skipped. Months MUST run left to right from newest to oldest, with 12 in view on opening and older months reached by horizontal scroll, as on the Cash at Bank card.
- **FR-007**: Hovering or keyboard-focusing a point MUST show a panel over that point with the month, the overall position, that month's income and that month's expense, in that order. It follows the Cash at Bank line chart's hover panel in look and behaviour.
- **FR-008**: The position axis MUST always include zero, extending below it for negative positions, as on the Cash at Bank card.
- **FR-009**: Amounts MUST show in the asset's currency, and assets are never added together.
- **FR-010**: Each point's value MUST be available to a screen reader as text with the month, and the chart MUST stay usable by keyboard, in both themes and on narrow screens.
- **FR-011**: The Dashboard's data response MUST contain only what the page displays for these cards: asset name, currency, latest valuation value and date, debt, and, per month, the month, position, income and expense, and nothing for another user's assets.

- **FR-012**: Each asset's card MUST show, above its chart, four tiles in this order: Valuation (the amount of the asset's valuation with the latest date, in the asset's currency, and that date; "No valuation yet." when none), Outlay (the chart's most recent month's cumulative position, or 0 with no months), Debt (the asset's debt) and Net Position (valuation + outlay + debt; shown only with a valuation; green when zero or more, red when negative). Valuation, Outlay and Debt are blue. Only assets with a net position chart get a card, and the chart and tiles share one card titled with the asset's name.
- **FR-014**: Debt MUST be the sum, over the asset's linked expense accounts that have no descriptions, of the smaller of each account's latest recorded balance (on or before the as-of date) and zero. Outlay and Debt are negative amounts, so Net Position adds them to the valuation.

### Key Entities *(include if feature involves data)*

- **Latest Valuation**: The asset's valuation with the latest date: its value and date.
- **Debt**: What the asset's expense accounts without descriptions owe: the sum, over those accounts, of the latest recorded balance when negative (a positive balance counts as zero). Zero or less.
- **Asset Net Position Month**: For one asset and month: that month's income, that month's expense, and the accumulated position (the sum of income less expense from the first month to this one).

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: Every point, income and expense equals the figure worked out by hand from the asset's transactions, to the currency's smallest unit.
- **SC-002**: The latest 12 months are readable on opening without scrolling, on a desktop-width screen.
- **SC-003**: A user reads a month's position, income and expense with one hover.
- **SC-004**: 100% of assets with both sides and a described income account show a card; none missing a side do.
- **SC-005**: Each asset card shows the value and date of the asset's latest valuation, or the empty message when there is none, and a Net Position equal to valuation + outlay + debt.

## Out Of Scope

- None

## Assumptions

- Income is what the asset's income rules select: transactions on its income accounts matching one of that account's descriptions. Expense is what its expense rules select: all transactions on an expense account, or only matching ones if it has descriptions (057 FR-009). Expense accounts are loan accounts: a payment into one is an expense and money out of one reduces expense. On an income account, matching money in is income and matching money out is expense (FR-004). Matching is the existing "description contains any entry, ignoring letter case" (`MATCHING_HELP` in `src/clutch-web/src/features/assets/CashFlowRules.tsx`). Matching is not implemented today, so this feature supplies it for these cards only.
- "Descriptions are mandatory for income" is read as a new save rule (FR-003) as well as part of the qualifying test; existing stored data is not migrated, so an old asset with an undescribed income account has no card until fixed.
- Layout, 12-month window, scroll, axis and hover panel follow the Cash at Bank card (046; `src/clutch-web/src/features/dashboard/`); the new cards sit below the existing cards, ordered by asset name.
- Valuations are the existing asset valuations (`src/Clutch.API/Domain/Assets/AssetValuation.cs`); the tiles are read-only and show the latest by valuation date, not any history. They sit above the chart inside the asset's one card. "Outlay" is the label for the chart's cumulative position (the API field stays `position`).
- The Savings system asset follows the same test; with no linked accounts it has no card.
- Existing sign-in, account ownership, error format and data fetching behaviour apply unchanged (`.specify/docs/code-index.md`).
