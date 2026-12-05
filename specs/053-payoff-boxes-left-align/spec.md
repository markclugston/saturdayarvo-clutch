# Feature Specification: Left-Aligned Payoff Boxes

**Feature Branch**: `053-payoff-boxes-left-align`

**Created**: 2026-12-06

**Status**: Draft

**Input**: User description: "on the mortgage screen, amortization schedule.  there are three cards above the chart.  make them left aligned just like on the dashboard."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Payoff boxes grouped at the left (Priority: P1)

A user viewing a mortgage's amortization schedule sees the three boxes above the chart (Forecast Payoff, Estimated Interest Saved, Forecast Assumptions) grouped from the left, like the boxes of the dashboard's Net Position card.

**Why this priority**: It is the whole request.

**Independent Test**: Open a mortgage on a wide screen and compare the box layout with the dashboard's Net Position card.

**Acceptance Scenarios**:

1. **Given** a screen wider than the three boxes need, **When** the schedule is shown, **Then** the first box starts at the left edge, the others follow at the same width with the dashboard's gap, and all spare space is to the right of the third.
2. **Given** a screen too narrow for all three in one row, **When** the schedule is shown, **Then** the boxes stack, starting at the left, at the same width.

### Edge Cases

- Values shown as a dash (no forecast): boxes stay grouped at the left.
- A box wider than the screen: its content wraps inside the box, with no horizontal page scroll.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The three boxes MUST be placed side by side from the left, in their current order, with no spare space spread between them.
- **FR-002**: The three boxes MUST share one width: in a row, that of the widest box's content; on narrower screens they stack at full width.
- **FR-003**: The gap between boxes MUST match the dashboard's Net Position boxes.
- **FR-004**: Box content, values, icons, colours and internal layout MUST NOT otherwise change.

### Constitution Scope

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [ ] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [ ] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: At any screen width, every row of boxes starts at the same left edge as the content below it.
- **SC-002**: Where the three boxes fit in one row, the space between neighbouring boxes equals that on the dashboard.

## Out Of Scope

- None

## Assumptions

- "Cards" means the three information boxes above the Burndown chart on the amortization schedule.
- "Like on the dashboard" means the Net Position card's boxes' left grouping and gap. During implementation the user asked to keep the boxes the same width.
- This replaces the current spread-across layout. Full-width stacking on narrow screens is kept.
