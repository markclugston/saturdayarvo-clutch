# Feature Specification: Category Search Hierarchy

**Feature Branch**: `076-category-search-hierarchy`

**Created**: 2026-12-19

**Status**: Draft

**Input**: User description: "in the budget screen.  when i select the category dropdown.  i then enter a search.  it currently excludes the parent categories/groups if they dont also match the search criteria.  to make it easier for me to know what category i am selecting if a category is included in the search results, include its complete parent, hierarchy."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - See Where A Search Result Sits (Priority: P1)

When the user searches the category dropdown on the Budget screen, every matching category is shown beneath all of its parent categories and its group, so categories with similar names can be told apart before one is chosen.

**Why this priority**: It is the whole of the request.

**Independent Test**: Open the dropdown, search for a category nested under non-matching parents, and confirm the full chain from the group down to the match is listed.

**Acceptance Scenarios**:

1. **Given** Food > Groceries > Produce, **When** the user searches "Produce", **Then** Food, Groceries and Produce are listed in that order, each indented at its own level.
2. **Given** two matches under the same parent, **When** the user searches, **Then** the shared parents are listed once, above both matches.
3. **Given** matches under different groups, **When** the user searches, **Then** each match is listed under its own complete chain, in the usual category order.
4. **Given** a category whose name matches and whose subcategories do not, **When** the user searches, **Then** those subcategories are not listed.
5. **Given** a search whose only match is nested, **When** the user presses Enter without moving the highlight, **Then** the transactions move to the match, not to one of its parents.
6. **Given** a parent listed only because a subcategory matches, **When** the user selects it by click or arrow keys and Enter, **Then** the transactions move to that parent.
7. **Given** a filtered list, **When** the user clears the search, **Then** every category and Unallocated are listed as before.

### Edge Cases

- Nothing matches → "No categories match." is shown, with no categories.
- A parent and its subcategory both match → each is listed once.
- "Unallocated" matches the search → it is listed first, with no parent.
- The current category of the transactions is listed only as a parent of a match → it is still marked as current.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: For every category matching the search, the Budget screen category dropdown MUST also list all of its ancestors up to the top-level group, whether or not they match.
- **FR-002**: Filtered results MUST keep the unfiltered list's order and level indentation, with each category listed no more than once.
- **FR-003**: A category MUST NOT be listed solely because an ancestor of it matches.
- **FR-004**: Ancestors listed for context MUST remain selectable.
- **FR-005**: When the search text changes, the highlight MUST start on the first category that matches the search, not on an ancestor listed for context.
- **FR-006**: This behaviour MUST apply wherever the dropdown opens on the Budget screen: a transaction row and the selected-transactions bar.

### Constitution Scope

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [ ] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [ ] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: 100% of categories matching a search are shown with their complete parent chain.
- **SC-002**: A user can tell which of two same-named categories they are choosing from the search results alone, without clearing the search.

## Out Of Scope

- None

## Assumptions

- Matching is unchanged: the typed text, ignoring case and surrounding spaces, anywhere in a category's own name (`src/clutch-web/src/features/budget/CategoryPicker.tsx`).
- Parents shown for context look the same as they do in the unfiltered list; no new styling or match highlighting.
- Loading, moving transactions, errors and the current-category marking are unchanged.
