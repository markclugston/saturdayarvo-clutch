# Feature Specification: Dashboard Properties Tab

**Feature Branch**: `068-dashboard-properties-tab`

**Created**: 2026-12-11

**Status**: Draft

**Input**: User description: "on the dashboard > cash at bank screen.  move the Property groups out to their own dashboard tab called "Properties".  put the tab between Balance Sheet and Mortgages." Follow-up (2026-12-11): "Also remove the Net Position group from the cash at bank dashboard.  make sure to clean up all the underlying infra as it relates to the cash at bank dashboard." Follow-up (2026-12-11): "make sure that the cash at bank and the cash at bank delta groups are the only ones left on the cash at bank dashboard.  both of these groups are to fit on screen at my resolution without requiring a vertical scroll bar." Follow-up (2026-12-11, user decision at convergence): keep the Balance Sheet "As of" date shown in each of the three total boxes rather than once under the page, and keep the more compact asset card so two properties fit on screen without a vertical scroll bar.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - View Properties On Their Own Tab (Priority: P1)

A user opens Dashboard and finds a Properties tab between Balance Sheet and Mortgages; choosing it shows the property (asset) cards that used to sit at the bottom of Cash at Bank.

**Why this priority**: It is the main request: the property cards get their own place on the Dashboard.

**Independent Test**: Open Dashboard, check the tab strip reads Cash at Bank, Balance Sheet, Properties, Mortgages, choose Properties and check every asset card shows as it did on Cash at Bank.

**Acceptance Scenarios**:

1. **Given** a signed-in user on Dashboard, **When** the tab strip shows, **Then** it lists Cash at Bank, Balance Sheet, Properties and Mortgages, in that order.
2. **Given** a user with assets, **When** they choose Properties, **Then** each asset card shows with the same content, order and behaviour it had on Cash at Bank (header and badge, cash invested, better off by, ownership bar, chart, information icons), in a more compact layout.
3. **Given** the Properties tab, **When** it is loading or fails to load, **Then** it shows a loading message, or an error with Retry, as Cash at Bank does.
4. **Given** a user with no assets to chart, **When** they choose Properties, **Then** the tab shows "There are no properties to show yet."
5. **Given** any Dashboard tab, **When** the user uses only the keyboard, **Then** they can reach and open Properties like the other tabs.
6. **Given** a user with two assets, each with a chart, and the browser window at the user's resolution, **When** Properties shows, **Then** both asset cards fit fully in the window with no vertical scroll bar.

---

### User Story 2 - Cash at Bank Shows Only Cash at Bank (Priority: P1)

A user on Cash at Bank sees only the Cash at Bank and Cash at Bank Delta cards; the Net Position card and the property cards no longer appear there.

**Why this priority**: The user asked for both groups to leave this tab; Net Position stays available on Balance Sheet.

**Independent Test**: Open Cash at Bank for a user with accounts and assets and check only Cash at Bank and Cash at Bank Delta cards show, as before.

**Acceptance Scenarios**:

1. **Given** a user with accounts and assets, **When** Cash at Bank shows, **Then** it shows each currency's Cash at Bank and Cash at Bank Delta cards and no Net Position or asset cards.
2. **Given** a user with no accounts, **When** Cash at Bank shows, **Then** it shows the Cash at Bank and Cash at Bank Delta cards, each with the existing "There are no accounts to chart yet." message, and no Net Position card.
3. **Given** Cash at Bank, **When** its charts are sized to the screen, **Then** they share the screen's height among themselves only.
4. **Given** a user with one currency of accounts and the browser window at the user's resolution, **When** Cash at Bank shows, **Then** both the Cash at Bank and Cash at Bank Delta cards fit fully in the window with no vertical scroll bar.
5. **Given** the Balance Sheet tab, **When** it shows, **Then** its total boxes, net position figures and trend are unchanged, except that the "As of" date shows inside each of the three total boxes (Total Assets, Total Liabilities, Net Position) instead of once under the page.

---

### User Story 3 - Each Tab Loads Only What It Shows (Priority: P2)

Opening Cash at Bank fetches only cash at bank figures, and opening Properties fetches only property figures, so a problem with one tab's figures does not stop the other from showing, and no leftover parts remain for the removed Net Position card.

**Why this priority**: The user asked for the underlying parts behind Cash at Bank to be cleaned up, not just hidden.

**Independent Test**: Make the property figures fail to load and check Cash at Bank still shows; make the cash at bank figures fail and check Properties still shows; check nothing returned for Cash at Bank carries net position or property figures.

**Acceptance Scenarios**:

1. **Given** the property figures cannot be loaded, **When** the user opens Cash at Bank, **Then** Cash at Bank shows normally.
2. **Given** the cash at bank figures cannot be loaded, **When** the user opens Properties, **Then** Properties shows normally.
3. **Given** a signed-in user, **When** Cash at Bank's figures are read, **Then** they contain only cash at bank month-end totals and deltas.
4. **Given** a user who is not signed in, **When** the property figures are requested, **Then** they are refused, as other dashboard figures are.
5. **Given** another user's assets, **When** a user's property figures are read, **Then** only the user's own assets appear.

---

### Edge Cases

- Asset with too little history to chart → its card shows on Properties as it did on Cash at Bank.
- Properties charts → share the screen's height among the asset charts on that tab.
- More than two assets → the extra asset cards may scroll; the no-scroll rule covers two.
- An invalid "as of" date on the property figures → rejected with the same error rule as the other dashboard figures.
- Accounts in more than one currency → each currency adds its own pair of cards; those beyond the first pair may scroll.
- A window shorter than the user's resolution allows, where the charts would fall below their smallest readable height → the page scrolls rather than squashing the charts.
- Narrow screen → the four-tab strip scrolls within itself; the page never scrolls sideways.
- Choosing Dashboard in the left navigation → still opens on Cash at Bank.
- Unsaved mortgage edits, then choosing Properties → the existing unsaved-changes prompt appears.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The Dashboard tab strip MUST list Cash at Bank, Balance Sheet, Properties and Mortgages, in that order, with a decorative icon beside the Properties label as the other tabs have.
- **FR-002**: The Properties tab MUST show every asset card that Cash at Bank shows today, in the same order, with unchanged content and behaviour, in a more compact layout (smaller figures and icon, tighter padding and spacing, less room above and below the chart).
- **FR-003**: The Cash at Bank tab MUST show only the Cash at Bank and Cash at Bank Delta cards (with their existing month totals, empty and error states); it MUST NOT show the Net Position card or asset cards.
- **FR-004**: The Properties tab MUST show a loading message while loading, an error with Retry on failure, and "There are no properties to show yet." when there are no asset cards.
- **FR-005**: Charts on each of the Cash at Bank and Properties tabs MUST share that tab's available screen height only among the charts on that tab.
- **FR-006**: The Properties tab MUST behave like the other Dashboard tabs: marked current visibly and to assistive technology, keyboard operable, reached through the unsaved-changes check, with no page heading of its own.
- **FR-007**: The Cash at Bank figures MUST contain only cash at bank month-end totals and deltas; net position and property figures MUST NOT be calculated or returned with them.
- **FR-008**: The Properties tab MUST load its property figures on their own, signed-in and owner-scoped, with the same "as of" rule and error format as the other dashboard figures.
- **FR-009**: Parts that exist only to serve the removed Cash at Bank Net Position card, or only to carry net position and property figures with the Cash at Bank figures, MUST be removed, with their tests; parts the Balance Sheet still uses MUST remain unchanged.
- **FR-010**: The Balance Sheet tab's behaviour and figures MUST be unchanged, except that the "As of" date MUST show inside each of the three total boxes (Total Assets, Total Liabilities, Net Position) instead of once under the page.
- **FR-011**: For a user with one currency of accounts, the Cash at Bank and Cash at Bank Delta cards MUST both fit fully on screen, with no vertical scroll bar, in a maximised browser window at the user's resolution of 1920×1080 with browser zoom at 100%.
- **FR-012**: For a user with two assets, each with a chart, both asset cards MUST fit fully on the Properties tab, with no vertical scroll bar, in the window described in FR-011.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: The Dashboard tab strip shows exactly 4 tabs, with Properties third.
- **SC-002**: 100% of asset cards shown on Cash at Bank before the change show on Properties after it; Cash at Bank shows 0 asset cards and 0 Net Position cards.
- **SC-003**: A user reaches the property cards from any Dashboard tab in 1 selection.
- **SC-004**: A failure loading one of Cash at Bank or Properties leaves the other showing its content in 100% of cases.
- **SC-005**: No code, test or returned field remains whose only purpose was the Cash at Bank Net Position card or carrying net position and property figures with the Cash at Bank figures.
- **SC-006**: The tab strip and Properties tab pass the style guide's accessibility checks (WCAG 2.2 AA) in light and dark themes at 320 px and desktop widths.
- **SC-007**: At the resolution in FR-011, Cash at Bank for a one-currency user shows both cards with 0 pixels of vertical scroll.
- **SC-008**: At the resolution in FR-011, Properties for a user with two charted assets shows both cards with 0 pixels of vertical scroll.

## Out Of Scope

- None

## Assumptions

- "Property groups" means the per-asset cards (`AssetCard`) listed after the Cash at Bank cards in `src/clutch-web/src/features/dashboard/CashAtBankTab.tsx`; in this app properties are recorded as assets.
- "Net Position group" means the Net Position card (`NetPositionCard.tsx`) shown per currency on Cash at Bank.
- Cleanup inventory found at specify time, for plan to confirm. Used only by Cash at Bank's Net Position card or the combined response, so to be removed: `NetPositionCard.tsx` and its test; the `netPositions` and `assetNetPositions` fields of the Cash at Bank response (`CashDeltaResponse` and `NetPositionItem`/`NetPositionMonthItem` in `src/Clutch.API/Application/Dashboard/CashAtBankDeltaService.cs`, the response schema in `src/clutch-web/src/lib/api/schemas.ts`) and the net position and asset reads in that service and its log message; matching test data in `CashAtBankTab.test.tsx`, `testSupport.ts`, `schemas.test.ts`, `CashAtBankDeltaEndpointTests.cs` and the e2e mocks in `e2e/balance-sheet.spec.ts`, `navigation.spec.ts`, `style-guide.spec.ts`.
- Kept because the Balance Sheet uses them: `src/Clutch.API/Domain/Dashboard/NetPosition.cs` and `MonthEndSeries.cs`, `MonthEndData.cs`, `AsOfDate.cs`, `NetPositionSchema` and the `NetPosition` type in `schemas.ts`, `PositionBoxes.tsx` (gains the per-box "As of" date, FR-010), `netPositionChange.ts`, `ChangeBadge.tsx` (also used by `MonthTotals.tsx`). The asset calculation (`src/Clutch.API/Domain/Dashboard/AssetNetPosition.cs`) moves to serve Properties unchanged; the asset card UI moves with a more compact layout (FR-002, FR-012).
- Endpoint shape, auth, owner scoping, `asOf` parsing, error format, logging rules and metrics for the property figures follow the existing dashboard endpoint (`src/Clutch.API/Api/Endpoints/DashboardEndpoints.cs`, `Application/Dashboard/`) and the constitution (settled).
- The tab strip, its look, keyboard behaviour, unsaved-changes check, per-tab error boundary and absence of tab URLs are settled by 067 (`src/clutch-web/src/features/dashboard/DashboardTabs.tsx`, `DashboardPage.tsx`, `src/clutch-web/src/App.tsx`).
- Asset card figures are unchanged; no stored data changes.
- Screen-height sharing for charts is the existing one (`src/clutch-web/src/features/dashboard/usePlotHeight.ts`), applied per tab: it grows or shrinks plots to fill the content panel but never below a minimum plot height (`PLOT_HEIGHT` in `chartAxis.ts`), so the page scrolls only when that minimum cannot fit. FR-011 may need that minimum or the cards' fixed parts (month totals, titles, spacing) adjusted; plan decides.
- The no-scroll requirement covers one currency's pair of cards, since each extra currency adds a pair (Edge Cases).
- The chosen tab is not remembered; Dashboard opens on Cash at Bank as today.
- User decision (2026-12-11): the no-scroll check (FR-011, SC-007) uses a maximised browser window on a 1920×1080 screen at 100% browser zoom.
- User decision (2026-12-11, at convergence): keep the Balance Sheet "As of" date in each total box, and keep the compact asset card with a lower Properties plot floor so two properties fit the FR-011 window (FR-002, FR-010, FR-012, SC-008). Plan sets the floor.
