# Feature Specification: Interest-Aware Forecast Balance

**Feature Branch**: `042-interest-aware-forecast`

**Created**: 2026-12-01

**Status**: Draft

**Input**: User description: "Do a spec kit on taking interest drop in to account. The balance drop currently shows the overall effect but you can check the linked account to see what payments where made, calculate the trailing 12 month median of the payments then use that number for payments going forward. Calculate balance including the reducing interest as described." Context: the Forecast Balance (027) subtracts the median Actual Balance reduction every period, which ignores that interest falls as the balance falls. On a real account a $28k payment on 30 Nov 2026 moved the forecast payoff only from Oct 2033 to May 2033.

<!--
  Changes 027-forecast-balance: its FR-002 to FR-005 (median balance reduction) and FR-008a (browser only, no
  additional request) are replaced by this feature's FR-001 to FR-008. Everything else in 027 stands: the column,
  its blank and zero rules, the chart series, colours, legend, labels and text alternative. Period windows and
  dates are those of 020 and 041 (weekend dates moved to Monday).
-->

## Clarifications

### Session 2026-12-01

- Q: When working out each period's payment from the linked mortgage account, should redraws be subtracted, or should only money paid in count? → A: Only money paid in counts; redraws, interest and fees are not netted off.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Forecast with falling interest (Priority: P1)

As a signed-in user with a Mortgage Account linked, the Forecast Balance projects my balance forward by charging each period's interest on the projected balance and subtracting my typical recent payment, so the forecast shows interest falling as the loan shrinks and credits extra repayments properly.

**Why this priority**: It is the whole feature; the straight-line forecast overstates the payoff date.

**Independent Test**: Link an account with known transactions and rates, and confirm each Forecast Balance cell equals the hand-calculated value, ending at the first zero.

**Acceptance Scenarios**:

1. **Given** a monthly mortgage with 13 consecutive Actual Balances, **When** the schedule is shown, **Then** the forecast payment is the median of the last 12 periods' payment totals from the linked account.
2. **Given** a forecast payment, **When** the first forecast row is shown, **Then** it equals the last Actual Balance plus that row's interest on it, minus the forecast payment.
3. **Given** a forecast row, **When** the next row is shown, **Then** it equals the previous Forecast Balance plus the row's interest on it, minus the same forecast payment, so the interest is smaller each period as the balance falls.
4. **Given** an interest rate change that takes effect after the last Actual Balance, **When** the schedule is shown, **Then** forecast rows from that date use the new rate, blended by days in the period that contains the change, as the Bank Schedule does.
5. **Given** an extra payment in the window that does not change the median payment, **When** the schedule is shown, **Then** the forecast starts from the lower balance and reaches zero no later than it did before the payment.
6. **Given** the 027 rules for zero, blanks, the last schedule row and the chart, **When** the forecast is shown, **Then** they apply unchanged to the new values.
7. **Given** transactions are imported or deleted, or the Mortgage Account, Details or interest rate changes change, **When** the schedule updates, **Then** the forecast is recalculated without a page reload.

### Edge Cases

- A period with no payment (for example a Weekly schedule with monthly repayments) → its total is zero and counts towards the median; when more than half the window is zero, the median is zero and the column is blank.
- The most recent period may be unfinished → it counts if it has an Actual Balance, as in 027.
- Fewer than 12 months of periods → the median of all periods available; with none, no forecast.
- Forecast payment no more than the first forecast row's interest (the balance would not fall) → the column is blank and nothing is plotted.
- No interest rate applies to the first forecast row (no rate effective on or before it) → the column is blank.
- Last Actual Balance zero or negative → the next row shows zero and later rows are blank (027).
- An interest rate of zero → interest is zero and the forecast falls by the payment each period.
- Balances or payments loading or failed, or monthly fallback → Forecast Balance cells are blank; the chart keeps its existing behaviour and messages.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: A period's payment total MUST be the sum of the amounts of the linked account's debt-reducing transactions dated in that period's window (the same window that gives its Actual Balance). Debt-reducing means Incoming when `PeriodBalances.Orient` inverts the account's balances (debt stored as negative) and Outgoing otherwise. Transactions in the other direction (redraws, interest, fees) MUST NOT be netted off.
- **FR-002**: Payment totals MUST be taken only for rows whose Actual Balance and previous row's Actual Balance are both non-blank, the rows 027 took reductions from.
- **FR-003**: The forecast payment MUST be the median of the last 12 (Monthly), 26 (Fortnightly) or 52 (Weekly) of those payment totals ending at the last row with an Actual Balance, or of all of them when fewer exist; an even count takes the mean of the two middle values, rounded half up to the currency's minor unit.
- **FR-004**: A forecast row's interest MUST be calculated on the previous row's balance (the last Actual Balance for the first forecast row) with the Bank Schedule's interest method: the annual rate divided by the periods in a year, blended by days across a rate change inside the period, rounded to the currency's minor unit.
- **FR-005**: The rate for a forecast row MUST come from the mortgage's interest rate changes: the latest change effective on or before the period's start, with later changes applied from their effective date.
- **FR-006**: Each Forecast Balance MUST equal the previous balance plus the row's interest minus the forecast payment, starting on the row after the last non-blank Actual Balance.
- **FR-007**: The forecast MUST be blank when the forecast payment is zero or less, when it is no more than the first forecast row's interest, or when no rate applies to the first forecast row.
- **FR-008**: Payment totals MAY be read from the server; the median, interest and Forecast Balances MUST be calculated in the browser. This replaces 027 FR-008a.

### Key Entities *(include if feature involves data)*

- **Payment total**: Derived, not stored: the sum of a period's debt-reducing transactions on the linked account (FR-001).
- **Forecast payment**: Derived, not stored: the median recent payment total per period.
- **Forecast Balance**: Derived, not stored, as in 027, now including each period's interest.

### Constitution Scope

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004): payment totals per period may be added to the owned-account period balance read
- [x] Handles personal, payment or financial data (SEC-003): derives figures from the user's own transactions; nothing new is stored
- [x] Changes UI in clutch-web (WEB-001, style guide): Forecast Balance values change; the column and chart look the same

## Success Criteria *(mandatory)*

- **SC-001**: In 100% of checks, every Forecast Balance cell equals the value hand-calculated from the payment totals, Actual Balances and interest rate changes, with exactly one zero and blanks after it when the forecast reaches zero.
- **SC-002**: In 100% of checks, adding a payment to a period in the window never moves the forecast's zero row later.
- **SC-003**: For a loan whose payments equal the Bank Schedule repayment, the forecast reaches zero within one period of the Bank Schedule's final row when started from a Bank Schedule balance.
- **SC-004**: Forecast values and the chart series appear within 500 milliseconds of the Actual Balance values, for schedules up to 1,560 periods (027 SC-003).
- **SC-005**: Mortgages without a linked account look and behave exactly as before.

## Out Of Scope

- None

## Assumptions

- On the linked mortgage account, a payment is a transaction that reduces the debt, in the direction FR-001 gives: Incoming adds to the stored balance (`src/Clutch.API/Domain/Imports/ImportOrdering.cs`), so it reduces a debt stored as negative and increases one stored as positive. Repayments and extra repayments count; interest, fees and redraws are not payments and are not netted off.
- The median keeps one-off extra repayments from changing the forecast payment much; their effect comes through the lower starting balance and the smaller interest that follows.
- Interest uses the Bank Schedule's existing method and rounding (`src/clutch-web/src/features/mortgages/scheduleCalculation.ts`) so the two projections are comparable; the bank's exact daily-interest posting is not reproduced.
- The last Actual Balance already includes any interest charged up to its date.
- Period windows, dates and the Actual Balance values are unchanged (020, 041); ownership and error handling follow the existing period balance read (`src/Clutch.API/Application/Mortgages/PeriodBalanceService.cs`).
- Acceptance is verified through automated checks, not manual testing.
