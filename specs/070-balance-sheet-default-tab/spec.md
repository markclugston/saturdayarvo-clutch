# Feature Specification: Balance Sheet As The First And Default Dashboard Tab

**Feature Branch**: `070-balance-sheet-default-tab`

**Created**: 2026-12-11

**Status**: Draft

**Input**: User description: "make the Balance Sheet the first (left most) tab and the default tab when the application first loads."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Land on the Balance Sheet (Priority: P1)

A user signs in and the application opens on Dashboard with Balance Sheet as the leftmost tab of the tab strip and the tab shown, so their overall position is the first thing they see.

**Why this priority**: It is the whole feature: the order of the tabs and the tab the application opens on.

**Independent Test**: Sign in, check the tab strip reads Balance Sheet, Cash at Bank, Properties, Mortgages from left to right, and that Balance Sheet is current and its page is shown.

**Acceptance Scenarios**:

1. **Given** a signed-in user, **When** the application first loads, **Then** Dashboard opens with Balance Sheet current and its page shown.
2. **Given** the Dashboard tab strip, **When** it is shown, **Then** its tabs are Balance Sheet, Cash at Bank, Properties and Mortgages, in that order, with Balance Sheet leftmost.
3. **Given** any Dashboard tab, **When** the user chooses Dashboard in the left navigation, **Then** Balance Sheet is shown.
4. **Given** Balance Sheet is shown, **When** the user chooses another tab, **Then** that tab is shown exactly as today.

### Edge Cases

- Signing out on any tab → the next sign-in opens Dashboard on Balance Sheet.
- Balance Sheet has no data, is loading or fails → its existing empty, loading and error states show; the application does not fall back to another tab.
- Narrow screen where the tab strip scrolls sideways → Balance Sheet is at the start of the strip and visible without scrolling.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The Dashboard tab strip MUST show its tabs in the order Balance Sheet, Cash at Bank, Properties, Mortgages, each keeping its current label and icon.
- **FR-002**: When the application first loads for a signed-in user, Dashboard MUST open with the Balance Sheet tab current and shown.
- **FR-003**: Every place that today returns the Dashboard to its default tab (choosing Dashboard in the left navigation, signing in again after signing out) MUST show Balance Sheet instead of Cash at Bank.
- **FR-004**: The content, states and behaviour of every tab, including the Balance Sheet page, MUST stay unchanged.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [ ] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [ ] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: In 100% of sign-ins, the first Dashboard content a user sees is the Balance Sheet, with no selection needed.
- **SC-002**: Balance Sheet is the leftmost tab in the Dashboard tab strip on every screen width.
- **SC-003**: Every other tab is still reached in at most 1 selection from Dashboard.

## Out Of Scope

- None

## Assumptions

- The Dashboard tab strip, its tabs and the resets to the default tab are settled behaviour from features 067 and 068 (`src/clutch-web/src/features/dashboard/DashboardTabs.tsx`, `src/clutch-web/src/App.tsx`); only the order and the default tab change.
- "Default tab" covers every reset to the default today: first load, choosing Dashboard in the left navigation, and signing in after signing out. Keeping Cash at Bank for the navigation reset would leave two different defaults. User decision (2026-12-11): confirmed, choosing Dashboard in the left navigation shows Balance Sheet.
- Cash at Bank, Properties and Mortgages keep their current relative order after Balance Sheet.
- The chosen tab is still not remembered across sign-ins or saved as a preference.
- No change to the left navigation, which stays Dashboard, Accounts, Assets, Categories, with Dashboard current on every tab.
