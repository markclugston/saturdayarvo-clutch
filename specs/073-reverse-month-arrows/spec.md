# Feature Specification: Budget Month Arrows, Heading And Breadcrumb

**Feature Branch**: `073-reverse-month-arrows`

**Created**: 2026-12-13

**Status**: Draft

**Input**: User description: "on the budget screen, you can move months by using the arrows on the top right.  currently they go left to go back in time and right to go forward.  reverse this.  it needs to be right to go back in time and left to go forward."

**Added**: "also dont change the budget screen heading when on a category.  it must always show the word Budget when on the Budget screen."

**Added**: "the bread crumbs have too much of a gap between them and the heading.  look at the accounts screen description for where the bread crumbs must be placed"

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Step back in time with the right arrow (Priority: P1)

On the Budget screen the user moves to earlier months with the right-hand arrow and to later months with the left-hand arrow, either side of the month's name in the top right.

**Why this priority**: It is the whole of the requested change.

**Independent Test**: Open the Budget screen, press each arrow, and check which month is shown.

**Acceptance Scenarios**:

1. **Given** the Budget screen shows November 2026, **When** the user presses the right-hand arrow, **Then** it shows October 2026 and all its figures are October 2026's.
2. **Given** the Budget screen shows October 2026 and the last complete month is November 2026, **When** the user presses the left-hand arrow, **Then** it shows November 2026 and all its figures are November 2026's.
3. **Given** the Budget screen shows January 2026, **When** the user presses the right-hand arrow, **Then** it shows December 2025.

---

### User Story 2 - The heading always reads "Budget" (Priority: P2)

The Budget screen's page heading reads "Budget" whether the user is on the category overview, a category, a subcategory or Unallocated.

**Why this priority**: The user asked for it alongside the arrow change; it is independent of it.

**Independent Test**: Open a category and Unallocated on the Budget screen and check the page heading.

**Acceptance Scenarios**:

1. **Given** the Budget screen's category overview, **When** the user opens a category, **Then** the page heading still reads "Budget".
2. **Given** a category is open, **When** the user opens one of its subcategories, **Then** the page heading still reads "Budget".
3. **Given** the category overview, **When** the user opens Unallocated, **Then** the page heading still reads "Budget".
4. **Given** a category is open, **When** the user changes month, **Then** the page heading still reads "Budget".

---

### User Story 3 - Breadcrumb sits just under the heading (Priority: P3)

When a category, subcategory or Unallocated is open, its breadcrumb (for example, Budget › Groceries) sits directly under the "Budget" heading, where the Accounts screen puts its description ("Each account keeps its own transactions.") under "Your Accounts", at the same gap.

**Why this priority**: The user asked for it alongside the other changes; it is layout polish and independent of them.

**Independent Test**: Open a category on the Budget screen and compare the gap between heading and breadcrumb with the gap between heading and description on the Accounts screen.

**Acceptance Scenarios**:

1. **Given** a category is open on the Budget screen, **When** the user looks at the top of the screen, **Then** the breadcrumb is the first line under the "Budget" heading, the same distance below it as the Accounts screen's description is below "Your Accounts".
2. **Given** a subcategory or Unallocated is open, **When** the user looks at the top of the screen, **Then** the breadcrumb has the same placement as in scenario 1.
3. **Given** a category is open, **When** the user looks at the content below the breadcrumb, **Then** the category's cards start below the breadcrumb at the screen's usual gap between blocks.

### Edge Cases

- Showing the last complete month → the left-hand arrow (later) is disabled; the right-hand arrow stays enabled.
- Showing the earliest month allowed → the right-hand arrow (earlier) is disabled; the left-hand arrow stays enabled.
- Category overview open → there is no breadcrumb, and nothing takes its place under the heading.
- Wide screen, with the month arrows beside the heading → the breadcrumb sits under the heading text at the FR-006 gap; the arrows' height does not add to it.
- Screen reader or keyboard user → each arrow's accessible name states what it does: the left-hand arrow is "Next Month" and the right-hand arrow is "Previous Month"; keyboard focus order stays left to right.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: On the Budget screen, the arrow to the right of the month's name MUST move to the previous (earlier) month.
- **FR-002**: On the Budget screen, the arrow to the left of the month's name MUST move to the next (later) month.
- **FR-003**: Each arrow's disabled state and accessible name MUST follow its new direction (later arrow disabled at the last complete month; earlier arrow disabled at the earliest month allowed).
- **FR-004**: Changing month MUST continue to refresh every figure on the Budget screen to the newly shown month, as today.
- **FR-005**: The Budget screen's page heading MUST always read "Budget", whatever category, subcategory or Unallocated is open; it MUST NOT change to the open category's name.
- **FR-006**: When a category, subcategory or Unallocated is open, its breadcrumb MUST sit directly under the Budget screen's heading, with the same gap from the heading as the Accounts screen's description has from its heading.
- **FR-007**: The breadcrumb's links MUST stay as easy to press as they are today; tightening the gap MUST NOT shrink their pressable area.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [ ] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [ ] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: In 100% of presses, the right-hand arrow shows the month before the one shown, and the left-hand arrow the month after (when allowed).
- **SC-002**: The arrow that cannot move further is disabled at both limits, and the other remains usable.
- **SC-003**: A screen reader announces each arrow by the direction it now moves.
- **SC-004**: On every view of the Budget screen (overview, any category, any subcategory, Unallocated), the page heading reads "Budget".
- **SC-005**: With a category open, the visible gap between the "Budget" heading and the breadcrumb text matches the gap between "Your Accounts" and its description on the Accounts screen.

## Out Of Scope

- None

## Assumptions

- The change applies to the Budget screen's month arrows only, as the description names; month arrows elsewhere are not part of this request.
- Each arrow keeps its position and its arrow icon; only the direction it moves swaps.
- The month range and its limits are unchanged: back to the earliest month allowed, forward to the last complete month (feature 071, `src/clutch-web/src/features/budget/MonthSelector.tsx`).
- Data fetching on month change is settled and unchanged (feature 071).
- The open category stays visible through the existing breadcrumb in the category view, which is unchanged (`src/clutch-web/src/features/budget/CategoryDetail.tsx`); only the page heading stops showing the category's name.
- The reference placement is the Accounts screen's heading and description (`src/clutch-web/src/features/accounts/AccountsPage.tsx`). The breadcrumb's content, links and behaviour are unchanged; only its placement moves.
- The gap is measured to the visible breadcrumb text, so the links' pressable area (FR-007) does not count towards it.
