# Feature Specification: Wider Asset Names

**Feature Branch**: `053-asset-name-width`

**Created**: 2026-12-06

**Status**: Draft

**Input**: User description: "even on full screen the display area for the name for the assets is too small." (with a screenshot of the Assets list cutting names such as "Employee Stock Purchase Plan …" while much of the row is empty)

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Read Asset Names In Full (Priority: P1)

A user viewing the Assets list on a large screen reads each asset's whole name, so assets whose names start the same way can be told apart without hovering.

**Why this priority**: It is the whole request; today two different assets can look identical.

**Independent Test**: On a full-screen desktop window, open the Assets list with two long names that differ only at the end and confirm both are readable.

**Acceptance Scenarios**:

1. **Given** a window 1920 pixels wide and an asset with a long name, **When** the user opens the Assets list, **Then** the whole name is shown on one line.
2. **Given** two assets whose names differ only after the point where they are cut today, **When** the list is shown with room available, **Then** the difference is visible.
3. **Given** a window too narrow for a whole name, **When** the list is shown, **Then** the name is cut with an ellipsis on one line and the full name is still available as it is today.

### Edge Cases

- A name of the maximum 100 characters, with no spaces or in unusually wide characters → one line, cut only if there is no room; valuation and row actions stay intact and reachable.
- A long name together with a long description (up to 500 characters) → the name takes what it needs until the description is down to its minimum width (12rem); the name never shows less than today.
- Spare width after the names fit → it goes to the description column, not the name column.
- The system Savings row → its "System" label stays beside the name and is not cut or wrapped.
- Narrow or mobile windows → names show no less than they do today; the list may scroll sideways as it does now.
- Only short names → the list stays readable, with no horizontal scrolling on a desktop window.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The Assets list MUST give the name column as much width as the longest name needs, and no more, until the description would fall below its minimum width (12rem); names are not cut at today's fixed width while room remains.
- **FR-002**: At a window 1920 pixels wide, a name of 100 characters of ordinary mixed-case text MUST be shown in full.
- **FR-003**: A name that still does not fit MUST stay on one line, be cut with an ellipsis and keep the full name available as today.
- **FR-004**: At any window width, a name MUST show at least as much as it does today.
- **FR-005**: Valuations MUST stay right aligned and unwrapped, and Edit and Delete MUST stay on one line in the last column.
- **FR-006**: Everything else about the list (columns, order, totals, scrolling, states and actions) MUST be unchanged.

### Constitution Scope

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [ ] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [ ] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: On a 1920-pixel-wide window, 100% of asset names of ordinary text are readable without hovering.
- **SC-002**: No asset name shows fewer characters than before at any window width.
- **SC-003**: Valuations and row actions remain fully visible on desktop window widths.

## Out Of Scope

- None

## Assumptions

- Only the Assets list changes; other lists, and names shown elsewhere, are unaffected.
- The Assets list is the list standard's reference (`clutch-ui-style` §12), which says cell widths follow it. This request is taken as asking for a wider name on this list; guidance that states the rule is updated if the change affects it.
- The maximum name length stays 100 characters (`src/clutch-web/src/features/assets/assetDraft.ts`).
- The full text of a cut name stays available as implemented in `src/clutch-web/src/features/assets/AssetsPage.tsx`.
- "Full screen" means a maximised desktop browser window, as in the screenshot.
