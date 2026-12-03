# Feature Specification: Amortization Burndown Redesign

**Feature Branch**: `043-amortization-burndown-redesign`

**Created**: 2026-12-01

**Status**: Draft

**Input**: User description: "change the mortgage amortization schedule burndown to be like this. if the mortgage is behind schedule just show a dash (-) instead of currency values. remember to use Title case for titles. use this colour scheme, opacity and gradients. to be clear there are two charts and 3 information boxes. all are in scope." With a reference image: an "Amortization Schedule" card with three information boxes (Forecast Payoff, Estimated Interest Saved, Years Saved), a balance chart (Bank Schedule, Actual Balance, Forecast Balance with callouts and an interest-saved annotation) and a payoff timeline comparing Bank Schedule with Your Forecast. Follow-up: "the dash when behind is only for topics like interest saved or time saved. actual figures are as they are can show."

<!--
  Changes the Burndown view of the Loan Payoff Timeline card (LoanPayoffTimeline.tsx, BurnDownChart.tsx).
  Settled and unchanged: the Bank Schedule, Actual Balance (actualBalances.ts) and Forecast Balance
  (forecastBalances.ts, 042) values; the Burndown/Schedule switch and its saved preference; the hover label,
  keyboard reading, live announcements and text alternative of the chart; the Schedule (table) view.
-->

## Clarifications

### Session 2026-12-01

- Q: When the mortgage is behind schedule, which values become a dash? → A: Only savings figures (Estimated Interest Saved, months saved, the "earlier" text and the chart's interest-saved annotation). Actual figures such as payoff dates, balances and rates show as they are.
- Q: When the forecast does not reach $0 within the Bank Schedule's term, should it be extended to find a later payoff date? → A: No. Forecast Payoff shows a dash and the chart and timeline show no forecast payoff point; the forecast calculation is unchanged.
- Q: The reference image left-aligns the figures in the boxes and callouts, but WEB-001 requires right alignment. Which applies? → A: "Left, like the image" (answered during implementation). Constitution 1.12.0 then allowed displayed values to be left aligned.
- Q: Should the area under the Forecast Balance be fainter than under the Actual Balance? → A: No. "It should all seem like one area" (reported during implementation).
- Q: With one Actual Balance, is the green area drawn? → A: Yes, as the chart already does; the earlier edge case wording was wrong (answered during implementation).
- Q: When the latest Actual Balance is already $0 or less, what date should Forecast Payoff show? → A: The date of the first Actual Balance at or below $0. No Forecast Balance line is drawn, and savings are calculated from that date.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - See how far ahead my mortgage is (Priority: P1)

As a signed-in user viewing a mortgage's Burndown, I see three information boxes above the chart: Forecast Payoff (month and year, with how much earlier than the Bank Schedule), Estimated Interest Saved (against the Bank Schedule) and Forecast Assumptions (the forecast interest rate and repayment).

**Why this priority**: The boxes answer the main question, "how am I tracking?", at a glance.

**Independent Test**: With a linked account whose forecast pays off before the Bank Schedule, compare each box with hand-calculated values.

**Acceptance Scenarios**:

1. **Given** a forecast that reaches $0 before the Bank Schedule's final repayment date, **When** the Burndown is shown, **Then** Forecast Payoff shows the forecast's payoff month and year (e.g. "Aug 2032") and beneath it "N years earlier".
2. **Given** the same forecast, **When** the Burndown is shown, **Then** Estimated Interest Saved shows the Bank Schedule's total interest minus the estimated total interest of the Actual and Forecast Balances, as whole dollars, with "vs. Bank Schedule" beneath it.
3. **Given** the same forecast, **When** the Burndown is shown, **Then** Forecast Assumptions shows the annual interest rate of the first forecast period ("6.10% p.a.") with the forecast repayment ("$2,500.00 Repayment") beneath it at the same size.
4. **Given** the mortgage is behind schedule, **When** the Burndown is shown, **Then** Estimated Interest Saved, and the "earlier" text each show a dash (-), while Forecast Payoff and Forecast Assumptions still show when known.

---

### User Story 2 - Read the balance chart at a glance (Priority: P1)

As a signed-in user, the balance chart shows the Bank Schedule, Actual Balance and Forecast Balance in the reference image's colours, opacity and gradients, with callouts for the start, Today, Forecast Payoff and Bank Payoff, and the interest saved written in the gap between the lines.

**Why this priority**: The chart is the card's main content and the redesign's core.

**Independent Test**: Render the chart with a linked account in light and dark themes and compare its styling, callouts and annotation with the reference image.

**Acceptance Scenarios**:

1. **Given** a calculated schedule, **When** the chart is shown, **Then** the Bank Schedule is a solid slate-grey line over a grey-blue area that fades towards $0.
2. **Given** Actual Balances, **When** the chart is shown, **Then** the Actual Balance is a solid green line over a green area that fades towards $0, and the Forecast Balance continues from the last Actual Balance as a dashed blue line over the same green area, which reads as one area.
3. **Given** a calculated schedule, **When** the chart is shown, **Then** the Disbursal Date point is marked with a dot and a callout showing its date and the Opening Balance (e.g. "29 Nov 2023", "$650,000").
4. **Given** Actual Balances, **When** the chart is shown, **Then** the last Actual Balance is marked with a green dot and a "Today" callout showing that balance and the current interest rate (e.g. "$412,345", "(6.74% p.a.)").
5. **Given** a forecast that reaches $0, **When** the chart is shown, **Then** that point is marked with a blue dot and a "Forecast Payoff" callout with its month and year.
6. **Given** a calculated schedule, **When** the chart is shown, **Then** the Bank Schedule's final point is marked with a grey dot and a "Bank Payoff" callout with its month and year.
7. **Given** the mortgage is ahead of schedule, **When** the chart is shown, **Then** the Estimated Interest Saved amount and the words "Interest Saved" appear in green in the area between the Bank Schedule and the Actual and Forecast lines; when behind schedule the amount is a dash.
8. **Given** a calculated schedule, **When** the chart is shown, **Then** the X axis is titled "Year" and labelled in years, the Y axis is titled "Balance ($)", the guides are light dashed lines both ways, and the legend at the top right lists Bank Schedule, Actual Balance and Forecast Balance (dashed sample) as their series are present.

---

### User Story 3 - Compare payoff dates on a timeline (Priority: P2)

As a signed-in user, below the balance chart a payoff timeline shows a "Bank Schedule" bar ending at the Bank Payoff date and a "Your Forecast" bar ending at the Forecast Payoff date, with "N years earlier" between the two ends.

**Why this priority**: It restates the payoff comparison visually; the boxes already give the figures.

**Independent Test**: Render with an ahead-of-schedule forecast and check bar lengths, end dates and the difference text.

**Acceptance Scenarios**:

1. **Given** a calculated schedule, **When** the Burndown is shown, **Then** the Bank Schedule bar is a grey track from the Disbursal Date to the Bank Payoff date, ending in a grey dot labelled with that month and year.
2. **Given** a forecast that reaches $0, **When** the Burndown is shown, **Then** the Your Forecast bar is a green gradient bar on the same time scale ending in a green dot labelled with the Forecast Payoff month and year.
3. **Given** the mortgage is ahead of schedule, **When** the Burndown is shown, **Then** "N years earlier" is shown in green between the forecast end and the bank end, framed by thin lines; when behind schedule it shows a dash.

### Edge Cases

- Behind schedule (the forecast does not reach $0 before the Bank Schedule's final repayment date, including when it does not reach $0 within the schedule) → savings figures show a dash (FR-010); dates, balances and rates still show.
- Forecast does not reach $0 within the schedule → no Forecast Payoff date exists under the 042 forecast rules, which stay unchanged: Forecast Payoff shows a dash, the chart has no Forecast Payoff dot or callout, and the timeline's Your Forecast row shows a dash instead of a bar end date.
- Already paid off (an Actual Balance is at or below $0) → Forecast Payoff is the date of the first such Actual Balance (FR-015); no Forecast Balance line, dot or legend entry is drawn; the Forecast Payoff callout and the Your Forecast bar end at that date; savings use that date and the Actual Balances up to it.
- No Mortgage Account, or no Actual or Forecast Balances (loading, failed, none) → the boxes show a dash for every value they cannot calculate, the chart shows the Bank Schedule only with its start and Bank Payoff callouts, and the timeline shows the Bank Schedule bar only.
- Forecast pays off in the same month as the Bank Schedule → 0 months saved: the "earlier" text shows "0 years earlier".
- One Actual Balance only → it is still marked as Today; the line and area from the Disbursal Date to it are drawn (as today).
- Negative Actual Balances → the axis extends below $0 as today; callouts stay inside the chart.
- Callouts that would overlap each other, the legend or the chart edge → they are moved to stay readable and inside the chart.
- No schedule calculated → the existing empty frame and message, with no boxes or timeline values (dashes).
- New, unsaved mortgage without details → the existing enter-details prompt.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The Burndown view MUST show, in order, the card heading "Amortization Schedule" with the subtitle "Your Mortgage Balance Over Time", three information boxes, the balance chart, then the payoff timeline. The Burndown/Schedule switch stays at the heading's right.
- **FR-002**: Each information box MUST show a round tinted icon badge, a label, a large primary value and a smaller secondary line, matching the reference image: Forecast Payoff (green bar-chart icon; payoff month and year; "N years earlier" in green), Estimated Interest Saved (blue coins icon; whole-dollar amount; "vs. Bank Schedule"), Forecast Assumptions (blue line-graph icon; forecast interest rate and forecast repayment at one size, the amount followed by "Repayment"; a dash for each without a forecast or when paid off).
- **FR-003**: Estimated Interest Saved MUST equal the Bank Schedule's total interest minus the estimated interest over the Actual and Forecast Balances, where each period's estimated interest is charged on the previous period's balance by the Bank Schedule's rate method (as the 042 forecast does).
- **FR-004**: Months saved MUST be the whole calendar months from the Forecast Payoff date to the Bank Payoff date; years saved MUST be months saved divided by 12, rounded to the nearest whole year, with "year" singular for 1.
- **FR-005**: The balance chart MUST draw the Bank Schedule as a solid slate-grey line over a grey-blue gradient area, the Actual Balance as a solid green line and the Forecast Balance as a dashed blue line, both over one continuous green gradient area with no step where they meet, each area semi-transparent and fading towards $0, replacing the current hatched fills and colours, in light and dark themes.
- **FR-006**: The balance chart MUST show dots and callouts at the Disbursal Date (date and Opening Balance), Today (the last Actual Balance, its amount and the current interest rate "(N.NN% p.a.)"), Forecast Payoff (month and year) and Bank Payoff (month and year), each callout a small raised label joined to its dot by a short leader line, coloured as its series.
- **FR-007**: The balance chart MUST show the Estimated Interest Saved amount and "Interest Saved" in green within the area between the Bank Schedule and the Actual and Forecast lines.
- **FR-008**: The balance chart's X axis MUST be titled "Year" with year labels at equal steps from the Disbursal Date; the balance axis MUST run in equal round steps from $0 to the first step at or above the largest balance; solid axis lines MUST be drawn on the left and at $0; guides MUST be light dashed lines horizontally at each balance tick and vertically at each year label; the legend MUST show a dashed sample for Forecast Balance.
- **FR-009**: The payoff timeline MUST show labelled rows "Bank Schedule" (grey track, grey end dot, Bank Payoff month and year) and "Your Forecast" (green gradient bar, green end dot, Forecast Payoff month and year) on one time scale from the Disbursal Date, with the "N years earlier" text in green between the two ends.
- **FR-010**: When the mortgage is behind schedule, Estimated Interest Saved, months saved, every "N years earlier" text and the chart's interest-saved amount MUST each show a dash (-) instead of a value. Dates, balances and the interest rate MUST still show.
- **FR-011**: A box value that cannot be calculated (no account, no forecast, still loading or failed) MUST show a dash.
- **FR-012**: All headings, labels, legend entries, axis titles, callout labels and timeline row labels MUST use Title Case.
- **FR-013**: The three boxes and the timeline MUST expose their labels and values to assistive technology, and the chart's text alternative MUST include the payoff dates and savings (or that savings are not available).
- **FR-014**: The boxes MUST sit in one row on wide screens and stack on narrow screens; the chart and timeline MUST fill the card width.
- **FR-015**: When any Actual Balance is at or below $0, the Forecast Payoff date MUST be the date of the first such Actual Balance, no Forecast Balance MUST be drawn, and Estimated Interest Saved and months saved MUST be calculated from that date and the Actual Balances up to it. The 042 forecast calculation is unchanged.

### Key Entities *(include if feature involves data)*

- **Payoff Summary**: derived in the browser from the Bank Schedule, Actual and Forecast Balances: Forecast Payoff date (the first Actual Balance at or below $0 if there is one, otherwise the Forecast Balance's $0), Bank Payoff date, months and years saved, Estimated Interest Saved, and whether the mortgage is behind schedule. Nothing is stored.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [ ] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: A user can state their forecast payoff date, interest saved and time saved within 5 seconds of opening the Burndown.
- **SC-002**: Side by side with the reference image, a reviewer finds the same two charts, three boxes, callouts, colours, opacity and gradients, in both light and dark themes.
- **SC-003**: For a behind-schedule mortgage, 100% of savings figures show a dash and 100% of dates, balances and rates still show a value.
- **SC-004**: Box values match hand calculations to the dollar and month in every tested scenario.
- **SC-005**: The Burndown view passes the style guide's automated accessibility checks with no violations in either theme.

## Out Of Scope

- None

## Assumptions

- "Behind schedule" means the forecast does not reach $0 before the Bank Schedule's final repayment date; a forecast paying off in the same month is on schedule with zero savings.
- The boxes and timeline belong to the Burndown view only; the Schedule (table) view is unchanged.
- The card's existing "Amortization Schedule" heading and switch stay; the subtitle is added.
- Bank Schedule, Actual Balance and Forecast Balance values, the hover label, keyboard reading, announcements and text alternative pattern are settled (`BurnDownChart.tsx`, `actualBalances.ts`, `forecastBalances.ts`).
- "Today" is the last Actual Balance, and the rate is the Current Interest Rate already shown in the mortgage details (`CurrentInterestRate.tsx`).
- Colours come from theme tokens: the light theme matches the reference image, and the dark theme uses equivalents with the same relationships and contrast.
- Interest saved is an estimate, hence the "Estimated" label; amounts show as whole dollars.
