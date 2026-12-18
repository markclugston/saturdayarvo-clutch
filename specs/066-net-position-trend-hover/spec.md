# Feature Specification: Net Position Trend Hover Panel

**Feature Branch**: `066-net-position-trend-hover`

**Created**: 2026-12-10

**Status**: Draft

**Input**: User description: "on the Net Position Trend chart in the balance sheet.  when hovering over a point show the total assets, total liabilities and the net position for that point in time."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - See A Month's Totals On Hover (Priority: P1)

A user hovers a point on the Balance Sheet's Net Position Trend chart and a panel over that point shows the month, and that month end's Total Assets, Total Liabilities and Net Position, so they can see what made up the position at that time.

**Why this priority**: It is the whole feature: the chart shows only Net Position's direction, not what drove it.

**Independent Test**: With data for every month from Nov 2025 to Nov 2026, hovering the Nov 2026 point shows "Nov 2026" with Total Assets, Total Liabilities and Net Position equal to the three total boxes at the top of the page.

**Acceptance Scenarios**:

1. **Given** the Net Position Trend chart, **When** the user hovers a month's point, **Then** a panel over that point shows the month, Total Assets, Total Liabilities and Net Position for that month end, in the page's currency.
2. **Given** the latest month's point, **When** it is hovered, **Then** its three figures equal the Total Assets, Total Liabilities and Net Position boxes on the page.
3. **Given** an earlier month's point, **When** it is hovered, **Then** its figures are those the Balance Sheet would show with that month end as "As of", and Net Position equals Total Assets minus Total Liabilities.
4. **Given** keyboard focus on a month of the chart, **When** it is focused, **Then** the same panel shows for that month; Escape closes it.
5. **Given** a panel is shown, **When** the pointer leaves the chart or moves to another month's point, **Then** the panel closes or moves to that month, without flickering while the pointer stays on the hovered month or the panel.

---

### Edge Cases

- Month before the user's first data (no point) → no panel for that month.
- Month with no liabilities → Total Liabilities shows $0.00.
- Negative Net Position → shown with its minus sign as elsewhere on the page.
- Point at the chart's edge (newest month on the left, highest or lowest point) or chart scrolled sideways on a narrow screen → the panel stays inside the chart and covers the point.
- Empty, loading and load failure states → unchanged.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST show, when a point on the Net Position Trend chart is hovered or its month focused, a panel with the month and that month end's Total Assets, Total Liabilities and Net Position, in that order, in the page's currency.
- **FR-002**: System MUST calculate each month's Total Assets, Total Liabilities and Net Position by the same rules as the Balance Sheet's total boxes (064 FR-004 to FR-007), with that month end in place of the latest completed month.
- **FR-003**: The panel MUST be placed, shown, held and dismissed as the Dashboard line charts' hover panel is (048): centred over and covering the point, inside the chart, held while the pointer is on the month or panel, closed by Escape or leaving the chart.
- **FR-004**: System MUST show no panel for a month with no point (before the user's first data).
- **FR-005**: The screen-reader table repeating the chart's values MUST include Total Assets and Total Liabilities for each month alongside Net Position.
- **FR-006**: System MUST show only the signed-in user's own figures, and the chart MUST NOT allow any data to change.
- **FR-007**: The panel MUST follow the Clutch style guide, including both themes and the panel styling used by the Dashboard charts.

### Key Entities *(include if feature involves data)*

- **Trend month**: A month end on the chart with its Total Assets, Total Liabilities and Net Position (today it carries Net Position only), all empty for a month before the user's first data.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: For every month with a point, hovering or focusing it shows a panel with all three figures, and Total Assets minus Total Liabilities equals the Net Position shown, to the cent.
- **SC-002**: For the latest month, the panel's three figures match the page's three total boxes exactly.
- **SC-003**: For every month with a point, including those at the chart's edges, the point lies within its panel's area and the panel lies within the chart.
- **SC-004**: A user can read a past month's Total Assets and Total Liabilities with one hover, without leaving the Balance Sheet.

## Out Of Scope

- None

## Assumptions

- The hover panel's placement, open, hold and close behaviour, and styling are settled in `src/clutch-web/src/features/dashboard/ChartHoverPanel.tsx` (048) and reused unchanged.
- Month-end totals follow the settled Balance Sheet rules in `src/Clutch.API/Application/Dashboard/BalanceSheetService.cs` (064); only the trend's per-month content grows.
- Amounts are formatted as elsewhere on the Balance Sheet (currency symbol, two decimals, minus sign for negatives).
- The panel shows figures only; it does not show change against the prior month, and the total boxes, lists and Asset Allocation card are unchanged.
- Auth, ownership, data fetching, performance and observability follow the settled defaults in `.specify/docs/code-index.md`.
