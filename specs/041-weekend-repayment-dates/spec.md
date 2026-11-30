# Feature Specification: Weekend Repayment Dates

**Feature Branch**: `041-weekend-repayment-dates`

**Created**: 2026-12-01

**Status**: Draft

**Input**: User description: "for the mortgage date as seen in the attached image, it must be either the date as currently calculated or the next business day (M to F) if it falls on a weekend. This means that the November payment will have happened on the 30th of November and given the current account transactions there will be no December balance. out of scope: adjustments for public holidays or bank holidays. just move the date if it falls on a weekend."

## Clarifications

### Session 2026-12-01

- Q: When the final repayment date falls on a weekend, should the allowed range for interest rate change effective dates end on the moved date or the calculated date? → A: The moved date (e.g. Monday 31 Jan 2050, not Saturday 29 Jan 2050), in both the loan form and the server.
- Q: When a monthly repayment day does not exist in a month (the 29th, 30th or 31st in a shorter month), what is the repayment date? → A: The 1st of the next month, even when the month's last day is a weekday (e.g. disbursed on the 31st: 30 Apr 2025 becomes Thursday 1 May 2025). This replaces month-end clamping for repayment dates.
- Q: Does the weekend move apply to a date rolled to the 1st? → A: Yes. Disbursed on the 29th, Feb 2025 rolls to Saturday 1 Mar 2025 and moves to Monday 3 Mar 2025. The next date is still calculated from the disbursal date (29 Mar 2025).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Repayment dates fall on business days (Priority: P1)

A mortgage owner views the amortization schedule. Each period's Date is the date as calculated today, unless that date is a Saturday or Sunday, in which case it is the following Monday. The Actual Balance for a period is read at the end of that (moved) date, so a repayment made on the Monday after a weekend counts in the period it belongs to.

**Why this priority**: Banks take repayments on business days; today a weekend date makes a Monday repayment land in the next period, showing a wrong balance for both periods.

**Independent Test**: Open the schedule for a monthly mortgage disbursed on the 29th of a month with a linked account whose latest transaction is on Monday 30 Nov 2026, and check the Date column and Actual Balance column.

**Acceptance Scenarios**:

1. **Given** a monthly mortgage whose calculated date for period 36 is Sunday 29 Nov 2026, **When** the schedule is shown, **Then** period 36's Date is 30 Nov 2026.
2. **Given** that mortgage linked to an account whose latest transaction is on 30 Nov 2026 with a balance of $341,841.51, **When** the schedule is shown, **Then** period 36's Actual Balance is $341,841.51 and period 37 (29 Dec 2026) has no Actual Balance.
3. **Given** a calculated date on a Saturday, **When** the schedule is shown, **Then** the Date is the following Monday (two days later).
4. **Given** a calculated date on a Monday to Friday, **When** the schedule is shown, **Then** the Date is unchanged.
5. **Given** period 36 moved from 29 Nov to 30 Nov 2026, **When** period 37 is calculated, **Then** its date is still 29 Dec 2026 (later dates stay anchored on the disbursal date, not on a moved date).
6. **Given** a monthly mortgage disbursed on 29 Nov 2023, **When** the schedule is shown, **Then** the February 2025 period's Date is Monday 3 Mar 2025 (no 29 Feb 2025, so 1 Mar, a Saturday, moved to Monday) and the next period's Date is 29 Mar 2025 (a Saturday, so Monday 31 Mar 2025).
7. **Given** a monthly mortgage disbursed on the 31st, **When** the schedule is shown, **Then** the April 2025 period's Date is Thursday 1 May 2025, not Wednesday 30 Apr 2025.

---

### User Story 2 - Every view of the schedule agrees (Priority: P2)

The Burndown chart, the Forecast Balance and any other view that places a value at a repayment date use the same moved dates as the schedule table.

**Why this priority**: The views share one set of balances; a different date in one of them would show conflicting figures.

**Independent Test**: For the mortgage in Story 1, check that the Burndown chart's November Actual Balance point is placed at 30 Nov 2026 with $341,841.51 and no December Actual point exists.

**Acceptance Scenarios**:

1. **Given** the mortgage in Story 1, **When** the Burndown chart is shown, **Then** its Actual Balance points match the schedule table's Actual Balance column, dated by the moved dates.

### Edge Cases

- Weekly or fortnightly mortgage disbursed on a Saturday or Sunday: every repayment date moves to the following Monday.
- Repayment day missing from the month (disbursed on the 29th, 30th or 31st): the date rolls to the 1st of the next month first, whatever weekday the month's last day is; the weekend move then applies to that 1st (e.g. disbursed on the 31st, February 2026 → Sunday 1 Mar 2026 → Monday 2 Mar 2026). A day that exists in the month is never rolled (e.g. disbursed on the 31st: Saturday 31 Jan 2026 → Monday 2 Feb 2026).
- A rolled date never passes 31 Dec 9999, because December always has 31 days.
- A moved date never passes 31 Dec 9999, because 31 Dec 9999 is a Friday; the existing "later than 31 Dec 9999" limits are unchanged.
- Final repayment date on a weekend (e.g. Saturday 29 Jan 2050): an interest rate change dated 30 or 31 Jan 2050 is accepted, and the range message ends on 31 Jan 2050.
- Public holidays and bank holidays are not considered (out of scope): a Monday holiday stays the repayment date.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Each repayment date MUST be its scheduled date (FR-008) when that is Monday to Friday, and the following Monday when it is a Saturday or Sunday.
- **FR-008**: A monthly repayment's scheduled date MUST be the disbursal day in that period's month, or the 1st of the next month when that day does not exist in the month (no month-end clamping). Weekly and fortnightly scheduled dates are as calculated today.
- **FR-002**: The move MUST apply to each repayment date on its own; the next date MUST still be calculated from the disbursal date as it is today.
- **FR-003**: The amortization schedule's Date column MUST show the moved date.
- **FR-004**: A period's Actual Balance MUST be the account balance at the end of the period's moved date, and a period MUST start the day after the previous period's moved date.
- **FR-005**: The Burndown chart and Forecast Balance MUST use the same moved dates as the schedule table.
- **FR-006**: The move MUST apply to all payment frequencies (Weekly, Fortnightly, Monthly).
- **FR-007**: The latest effective date accepted for an interest rate change, and the date shown in its "Choose a date from … to …" message, MUST be the moved final repayment date, in both the loan form and the server.

### Key Entities *(include if feature involves data)*

- **Repayment date**: the date of period k of a mortgage; now the scheduled date (a missing monthly day rolled to the 1st of the next month), moved to Monday if on a weekend. No stored data changes.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [ ] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: For the mortgage and account in Story 1, the schedule shows 30 Nov 2026 with $341,841.51 for period 36 and no Actual Balance for period 37.
- **SC-002**: No schedule row, for any frequency, shows a Saturday or Sunday date.
- **SC-003**: Every row whose calculated date is Monday to Friday and was not clamped to the month end shows the same date as before this change.
- **SC-005**: For a monthly mortgage disbursed on 29 Nov 2023, the February 2025 row shows 3 Mar 2025; no monthly row shows a month-end date the disbursal day does not fall on.
- **SC-004**: The schedule table and the Burndown chart show the same Actual Balance at the same date for every period.

## Out Of Scope

- Adjustments for public holidays or bank holidays: only weekend dates move.

## Assumptions

- "The mortgage date" is the repayment date of each schedule period (the Date column in the attached image), calculated today from the disbursal date in `src/Clutch.API/Domain/Mortgages/RepaymentDates.cs` and `src/clutch-web/src/features/mortgages/repaymentDates.ts`; the browser and server copies must keep giving the same date.
- Period-end balance lookup is otherwise settled (`src/Clutch.API/Domain/Mortgages/PeriodBalances.cs`): last transaction on or before the period end, no carry forward, trailing blanks dropped. That rule is what removes the December balance.
- The moved date is the repayment date everywhere the schedule uses one, including the period boundaries the Bank Schedule uses for interest rate changes; Bank Schedule amounts change only where a rate change falls in a period whose start or end date moved, or between a calculated date and its moved date; later balances follow.
- The "later than 31 Dec 9999" limit on the final repayment date is unchanged, and the monthly fallback view keeps its month-end clamping. The interest rate change date range ends on the moved final date (FR-007).
- The monthly fallback view (account selected, loan details incomplete) is not a mortgage schedule and is unchanged.
