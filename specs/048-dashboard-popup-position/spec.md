# Feature Specification: Dashboard Popup Covers Hovered Point

**Feature Branch**: `048-dashboard-popup-position`

**Created**: 2026-12-04

**Status**: Draft

**Input**: User description: "when a user hovers over a point on the cash at bank dashboard.  the popup must be positioned to cover the point you hover over."

The attached image shows the Cash at Bank (End of Month) line chart with the Nov 2026 point hovered: its popup ("Nov 2026", "$126,877.84") sits to the right of and below the point, away from it.

## Clarifications

### Session 2026-12-04

- Q: When the pointer is over the part of the popup that sits above a neighbouring month, which month's popup should show? → A: The popup shows and hides exactly as it does today; only its position changes. The popup holds while the pointer is over it, and a neighbouring month is hovered by moving onto it outside the popup.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Popup Over The Hovered Point (Priority: P1)

A user hovers a point on the Cash at Bank (End of Month) line chart and its popup appears over that point, so the month and value are read where the eye already is.

**Why this priority**: It is the feature.

**Independent Test**: Hovering the Nov 2026 point shows its popup with the point inside the popup's area, hidden beneath it.

**Acceptance Scenarios**:

1. **Given** the line chart, **When** the user hovers a point, **Then** its popup is centred over that point and covers it.
2. **Given** a point near an edge of the chart (the newest month on the left, the top or bottom of the plot), **When** the user hovers it, **Then** the popup stays fully inside the chart and still covers the point.
3. **Given** a popup is shown, **When** the user moves the pointer onto another month outside the popup, **Then** that month's popup is shown over its point.
4. **Given** a popup is shown, **When** the pointer stays on the hovered month, including over the popup itself, **Then** the popup stays without flickering.
5. **Given** keyboard focus on a month, **When** its popup shows, **Then** it is positioned the same way as on hover.

### Edge Cases

- Point at the top or bottom of the plot → the popup is moved just enough to stay inside the chart and still covers the point.
- Newest month at the chart's left edge, or the last visible month at the right edge → same: moved inward, still covering the point.
- Chart scrolled to older months → the popup covers the hovered point at its scrolled position.
- Long amounts → the popup grows to fit; it still covers the point and stays inside the chart.
- Popup overlapping a neighbouring month → while the pointer is over the popup, the popup holds, as today; the neighbour shows its popup once the pointer reaches it outside the popup.
- Empty state, loading, load failure, Escape, leaving the chart → unchanged from today.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The popup of a point on the Cash at Bank (End of Month) line chart MUST be centred over that point, covering it, instead of beside it.
- **FR-002**: When centring would put part of the popup outside the chart, the popup MUST be moved inward only as far as needed, and MUST still cover the point.
- **FR-003**: What shows, holds and hides the popup MUST stay as today: it holds without flickering while the pointer is over the hovered month or the popup, and another month shows its popup when the pointer reaches that month outside the popup or the month is focused.
- **FR-004**: A popup opened by keyboard focus MUST be positioned as in FR-001 and FR-002.
- **FR-005**: The popup's content, look, and how it opens and closes MUST stay as today.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [ ] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [ ] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: For every month on the chart, including the first and last visible and the highest and lowest points, the hovered point lies within its popup's area.
- **SC-002**: 100% of popups lie fully inside the chart.
- **SC-003**: A user can move the pointer across all 12 visible months in turn and see each one's popup, with none flickering.

## Out Of Scope

- None

## Assumptions

- "The cash at bank dashboard" means the Cash at Bank (End of Month) line chart on Dashboard (`src/clutch-web/src/features/dashboard/CashAtBankBalanceChart.tsx`); the Cash at Bank delta chart has no popup (removed by 046) and gains none.
- "Cover the point" is taken literally: the point is hidden beneath the popup while it shows.
- The popup's text, styling, and its open and close behaviour (hover, focus, Escape, scroll, leaving the chart) are settled in the same file and stay unchanged.
