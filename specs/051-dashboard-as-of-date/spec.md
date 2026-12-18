# Feature Specification: Dashboard "As Of" Dates

**Feature Branch**: `051-dashboard-as-of-date`

**Created**: 2026-12-05

**Status**: Draft

**Input**: User description: "make the adjustments as seen on this image. the date used should be the last day of the corresponding month." Then: "dont use red, find a good colour for a sub heading/description"

The attached image marks up Dashboard: under the "Net Position" title, "As of 30 Nov 2026" is written; on "Cash at Bank (End of Month)" the words "(End of Month)" are crossed out and "As of 30 Nov 2026" is written beneath; on "Cash at Bank Delta (End of Month)" the words "(End of Month)" are crossed out and "As of 30 Nov 2026" is written beneath. The markup is in red; the user does not want red in the result.

## Clarifications

### Session 2026-12-05

- Change (during implementation): "on the net position group. each card has "Nov 2026". this can be removed." The month under each Net Position box amount is removed (replaces 049 FR-002's month line; the "vs" month stays). See FR-006.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - See The Date Each Card Is As Of (Priority: P1)

A user opens Dashboard and, under each card title, reads the exact date the card's figures are as of, so the titles no longer need "(End of Month)".

**Why this priority**: It is the feature.

**Independent Test**: With Nov 2026 as the latest month, the cards are titled "Net Position", "Cash at Bank" and "Cash at Bank Delta", each with "As of 30 Nov 2026" beneath.

**Acceptance Scenarios**:

1. **Given** the latest month is Nov 2026, **When** Dashboard opens, **Then** each of the three cards shows "As of 30 Nov 2026" directly under its title.
2. **Given** the latest month is Feb 2024, **When** Dashboard opens, **Then** the subtitle reads "As of 29 Feb 2024"; for Feb 2026 it reads "As of 28 Feb 2026".
3. **Given** the Cash at Bank cards, **When** Dashboard opens, **Then** they are titled "Cash at Bank" and "Cash at Bank Delta", without "(End of Month)".
4. **Given** the subtitle, **When** it is drawn, **Then** it uses the app's secondary (muted) text colour for descriptions, not red, readable in light and dark themes.

### Edge Cases

- Several currencies → titles keep their " (CODE)" suffix (e.g. "Cash at Bank (AUD)"), and each card's subtitle is the last day of that card's latest month.
- A card with no month-end data → it shows its existing empty state and no subtitle.
- Loading or load failure → the Dashboard's existing progress, or error with retry.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The Net Position, Cash at Bank and Cash at Bank Delta cards MUST each show the subtitle "As of <date>" directly under the title, where <date> is the last day of the card's latest month, formatted day, short month, four-digit year (e.g. "30 Nov 2026").
- **FR-002**: The card titled "Cash at Bank (End of Month)" MUST be retitled "Cash at Bank", and "Cash at Bank Delta (End of Month)" MUST be retitled "Cash at Bank Delta". With more than one currency the titles keep their " (CODE)" suffix.
- **FR-003**: The subtitle MUST use the style guide's secondary text colour for descriptions; it MUST NOT be red or any status colour, and MUST meet WCAG 2.2 AA contrast in light and dark themes.
- **FR-004**: A card with no month-end data MUST show no subtitle.
- **FR-005**: The subtitle MUST be text, read by screen readers after the card title.
- **FR-006**: The Net Position boxes MUST NOT show the month under their amounts; the card's subtitle dates them. The "vs <month>" line is unchanged. The boxes get a little more vertical padding ("increase the vertical padding a little bit").
- **FR-007**: The Total Assets box MUST use the same icon as the Assets item in the navigation menu ("use the same icon for total assets as has been used for the assets nav menu").

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [ ] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [ ] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: For every month of the year, including February in leap and non-leap years, the subtitle names that month's last day.
- **SC-002**: 100% of the three cards show the subtitle when they have data, and none show "(End of Month)" in the title.
- **SC-003**: The subtitle colour meets at least 4.5:1 contrast against its card in light and dark themes.

## Out Of Scope

- None

## Assumptions

- The card's latest month is the month already shown in its latest totals (e.g. "Nov 2026" in the Latest Month and Net Position boxes); no new data is needed from the server, and the server is unchanged.
- "As of" is the wording in the image, used as written.
- Card order, boxes, badges, charts and empty states are unchanged apart from the title and subtitle.
- Existing sign-in, data fetching and error behaviour apply unchanged (`.specify/docs/code-index.md`).
