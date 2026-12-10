# Feature Specification: Dashboard Tab Strip

**Feature Branch**: `067-dashboard-tab-strip`

**Created**: 2026-12-10

**Status**: Draft

**Input**: User description: "under the dashboard tab.  create a horizontal tab strip under the dashboard heading.  in that horizontal tab strip create pages for "Cash at Bank" which will show the current dashboard content. "Balance Sheet" which will move the current "Balance Sheet" tab to here, removing it from the left navigation pain. "Mortgages" which will move the mortgages tab from the navigation pain.  Once done there will only be Dashboard, Accounts, Assets and Categories on the left navigation pain."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Switch Between Dashboard Pages (Priority: P1)

A user opens Dashboard and sees, at the top of the page, a horizontal tab strip with Cash at Bank, Balance Sheet and Mortgages; Cash at Bank is shown first with today's dashboard content, and choosing another tab shows that page under the same strip.

**Why this priority**: It is the new home for all three pages; without it Balance Sheet and Mortgages cannot leave the navigation.

**Independent Test**: Open Dashboard, check Cash at Bank is current and shows the Net Position, Cash at Bank and asset cards, then choose Balance Sheet and Mortgages in turn and check each shows its full page under the tab strip.

**Acceptance Scenarios**:

1. **Given** a signed-in user, **When** they choose Dashboard in the left navigation, **Then** the page opens with a tab strip of Cash at Bank, Balance Sheet and Mortgages, in that order, with no Dashboard heading above it, and Cash at Bank is current.
2. **Given** the Cash at Bank tab, **When** it is shown, **Then** it shows everything the Dashboard shows today (Net Position, Cash at Bank, Cash at Bank Delta and asset cards), with the same loading, empty and error states.
3. **Given** the Dashboard, **When** the user chooses Balance Sheet, **Then** the Balance Sheet page shows as it does today (total boxes, lines, trend, allocation, row links), and Balance Sheet is marked current in the strip.
4. **Given** the Dashboard, **When** the user chooses Mortgages, **Then** the Mortgages page shows as it does today, including its own mortgage tab strip, Add, editing, save and delete.
5. **Given** any Dashboard tab, **When** the user uses only the keyboard, **Then** they can reach each tab, see which is focused and current, and open it.

---

### User Story 2 - Shorter Left Navigation (Priority: P1)

A user sees only Dashboard, Accounts, Assets and Categories in the left navigation, in that order, because Balance Sheet and Mortgages now live under Dashboard.

**Why this priority**: The user asked for exactly this end state.

**Independent Test**: Sign in and check the navigation (collapsed and expanded) lists exactly Dashboard, Accounts, Assets, Categories.

**Acceptance Scenarios**:

1. **Given** a signed-in user, **When** the navigation shows, collapsed or expanded, **Then** it holds only Dashboard, Accounts, Assets and Categories.
2. **Given** the Balance Sheet or Mortgages tab is shown, **When** the user looks at the navigation, **Then** Dashboard is marked current.

---

### User Story 3 - Leaving And Returning Keeps The Right Tab (Priority: P2)

A user who leaves a Dashboard tab for another page, through a Balance Sheet row link or unsaved-changes prompt, comes back to where they expect.

**Why this priority**: Keeps today's Balance Sheet row links and mortgage edit protection working in their new place.

**Independent Test**: From the Balance Sheet tab open an asset row, press Back, and check the Balance Sheet tab shows again; edit a mortgage, choose Cash at Bank, and check the unsaved-changes prompt appears.

**Acceptance Scenarios**:

1. **Given** the Balance Sheet tab, **When** the user opens an asset row and then goes Back, **Then** Dashboard shows with the Balance Sheet tab current (as 065 returns to Balance Sheet today).
2. **Given** the Balance Sheet tab, **When** the user opens an account row, **Then** that account's details open as today.
3. **Given** unsaved mortgage edits, **When** the user chooses another Dashboard tab or a navigation item, **Then** the existing unsaved-changes prompt appears, and the tab changes only if they discard the edits.
4. **Given** any Dashboard tab, **When** the user chooses Dashboard in the navigation, **Then** Cash at Bank is shown.

---

### Edge Cases

- Narrow screen → the Dashboard tab strip scrolls within itself; the page never scrolls sideways.
- Mortgages tab → its own mortgage tab strip sits below the Dashboard tab strip; the two stay visually distinct and separately labelled for screen readers.
- Signing out on any tab → next sign-in opens Dashboard on Cash at Bank.
- A load error on one tab → only that tab's content shows the error; choosing another tab clears it.
- The Add Category panel and Import Limits page → unchanged.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST show a horizontal tab strip at the top of the Dashboard page with the tabs Cash at Bank, Balance Sheet and Mortgages, in that order, each with a decorative icon beside its label.
- **FR-002**: The Cash at Bank tab MUST show the Dashboard's current content and states unchanged.
- **FR-003**: The Balance Sheet tab MUST show the current Balance Sheet page content and behaviour unchanged, including its row links (065) and trend hover panel (066).
- **FR-004**: The Mortgages tab MUST show the current Mortgages page content and behaviour unchanged, including its mortgage tab strip, editing, and unsaved-changes protection.
- **FR-005**: The left navigation MUST list only Dashboard, Accounts, Assets and Categories, in that order.
- **FR-006**: Choosing Dashboard in the left navigation MUST show the Cash at Bank tab; Dashboard MUST be marked current in the navigation whichever tab is shown.
- **FR-007**: The tab strip MUST mark the shown tab as current, visibly and to assistive technology, and MUST be fully keyboard operable.
- **FR-008**: Changing tab MUST go through the existing unsaved-changes check, as changing page does today.
- **FR-009**: Returning by Back from an asset opened from the Balance Sheet tab MUST show Dashboard with the Balance Sheet tab current.
- **FR-010**: The Dashboard page MUST have no page-level heading: the tab strip leads the page, and a tab's content MUST NOT show its own page heading.
- **FR-011**: The tab strip MUST follow the Clutch style guide's tab-strip rules (as the mortgage tab strip does), in both themes and at every supported width.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [ ] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: The left navigation shows exactly 4 items: Dashboard, Accounts, Assets, Categories.
- **SC-002**: From Dashboard, a user reaches Cash at Bank, Balance Sheet or Mortgages in at most 1 selection.
- **SC-003**: Every behaviour of the three pages that worked before the move still works in its tab (existing checks for those pages pass unchanged apart from how the page is reached).
- **SC-004**: The tab strip passes the style guide's accessibility checks (WCAG 2.2 AA) in light and dark themes at 320 px and desktop widths.

## Out Of Scope

- None

## Assumptions

- Tabs are a `nav` list of buttons with `aria-current`, not ARIA tabs, per the style guide's tab-strip rule (`clutch-ui-style` forms-components; reference `src/clutch-web/src/features/mortgages/MortgageTabs.tsx`).
- Only Assets pages have URLs (`src/clutch-web/src/App.tsx`); Dashboard tabs stay plain state at the root URL and get no URLs of their own.
- The chosen tab is not remembered across sign-ins or saved as a preference; Dashboard opens on Cash at Bank.
- The Balance Sheet page's own "Balance Sheet" heading is replaced by the tab label (FR-010); the Mortgages page has no page heading today.
- User decision (2026-12-10, convergence): the Dashboard heading is removed entirely, not just hidden; the page is a region labelled "Dashboard". Focus is not moved onto a tab when it opens, so no focus ring shows until the keyboard is used (user decision, same day).
- User decision (2026-12-10, convergence): each tab shows a decorative icon (`$` Cash at Bank, scale Balance Sheet, landmark Mortgages), as the old navigation items had; the label is the accessible name.
- Unsaved-changes protection, page error boundaries and sign-out reset are the existing ones in `src/clutch-web/src/App.tsx` (settled).
- Data shown on each tab is unchanged and owner-scoped as today; no endpoint changes.
