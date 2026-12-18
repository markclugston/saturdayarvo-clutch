# Feature Specification: Format Whole-Number Fields

**Feature Branch**: `036-format-import-limits`

**Created**: 2026-11-29

**Status**: Draft

**Input**: User description: "on the import limits screen the input fields do not format correctly.  when not being entered they must be formatted as the currencies, but adjust for no currency symbol and no decimal places.  

if there is nothing for this in the constitution then create it." Added during specify: "also make the screen left aligned just like all the other screens". Added after: "Do this task here: “Make Mortgage Duration follow whole-number rule”". Added after implementation: "Do this task here: “Fix 500 on bad JSON names in preference saves”" and "Fix the Tab behaviour" and "Fix both errors" (the balance date server error and the unnamed view save fields)

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Read And Edit Formatted Limits (Priority: P1)

An administrator sees each limit with digit grouping, edits it as plain digits, and sees it formatted again on leaving the field.

**Why this priority**: Large unformatted numbers, such as a file size in bytes, are hard to read and easy to get wrong.

**Independent Test**: Open Import Limits, change each field, leave it, save, and compare the displayed and saved values.

**Acceptance Scenarios**:

1. **Given** a saved file size of 10485760, **When** the screen opens, **Then** the field shows `10,485,760`.
2. **Given** a formatted field, **When** it receives focus, **Then** it shows `10485760`.
3. **Given** a field being edited, **When** `20000` is entered and focus leaves, **Then** it shows `20,000`.
4. **Given** a field being edited, **When** `$12,500` is pasted, **Then** only `12500` appears.
5. **Given** changed values, **When** they are saved, **Then** the entered numbers are stored and shown formatted.
6. **Given** a field that is empty or zero, **When** saving is attempted, **Then** that field shows an error and nothing is saved.

---

### User Story 2 - Left-Aligned Screen (Priority: P2)

An administrator sees the Import Limits screen start at the left of the content area, as the other screens do.

**Why this priority**: It is a consistency fix that does not affect reading or saving the limits.

**Independent Test**: On a wide window, compare the left edge of the Import Limits heading with that of the Your Accounts heading.

**Acceptance Scenarios**:

1. **Given** a wide window, **When** Import Limits opens, **Then** its button, heading, text and form start at the same left position as other screens' content.

---

### User Story 3 - Formatted Mortgage Duration (Priority: P3)

A user enters a mortgage's Duration as digits only and sees it formatted on leaving the field.

**Why this priority**: Durations are short numbers, so the gain is mainly consistency and preventing invalid entry.

**Independent Test**: Type and paste into Duration on a mortgage, leave the field, and save.

**Acceptance Scenarios**:

1. **Given** Duration being edited, **When** `1,300 weeks` is pasted, **Then** only `1300` appears.
2. **Given** that value, **When** focus leaves, **Then** the field shows `1,300`.
3. **Given** a formatted Duration, **When** it is saved, **Then** 1300 is stored.
4. **Given** an empty or zero Duration, **When** it is validated, **Then** the existing Duration error is shown.

### Edge Cases

- Letters, spaces, signs, separators, currency symbols or a decimal point, typed or pasted → never appear in the field.
- A pasted decimal such as `12.50` → `12`.
- Leading zeros such as `007` → shown as `7` after focus leaves.
- An emptied field → shows `0` after focus leaves and is invalid.
- An import limit above 2,147,483,647 → field error; nothing is saved.
- A request that bypasses the screen with an import limit that is too large, fractional, not a number or missing → the server rejects it, naming each failing field; nothing is saved.
- A Duration whose final repayment date is too late → the existing error is shown.
- A save rejected by the server → entered values stay and each field the server names shows its error.
- Tabbing into a field whose text changes on focus (such as `10,000` becoming `10000`) → the whole plain value is selected, so typing replaces it.
- A navigation or Amortization Schedule view save whose body has a property name, or a text value the save reads, that cannot be decoded as text → rejected as that save's invalid request; nothing is saved. A value the save ignores is not read.
- An available balance whose date cannot be decoded as text → the existing invalid date error; nothing is saved.
- An Amortization Schedule view save with a missing or invalid field → the error names that field. A body that cannot be read at all names all three.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: While not being edited, Maximum File Size (Bytes), Maximum Rows per Import and Maximum Attempts per User per Minute MUST each show their value with the digit grouping of currency fields, no currency symbol and no decimal places.
- **FR-002**: While being edited, each of those fields MUST show plain digits only.
- **FR-003**: Each field MUST accept typed and pasted input as digits only, never displaying any other character, and discarding the fraction of a pasted decimal.
- **FR-004**: Field values MUST remain right aligned, both idle and while being edited.
- **FR-005**: Formatting MUST NOT change the value that is saved.
- **FR-006**: Each import limit field MUST require a whole number from 1 to 2,147,483,647, show an error on the failing field, and block saving until it is corrected.
- **FR-007**: Import limit errors returned by the server MUST be shown on the fields they name.
- **FR-008**: The Import Limits screen's content MUST be left aligned in the content area, as on other screens, with the form keeping its current width.
- **FR-009**: The Mortgage Duration field MUST meet FR-001 to FR-005.
- **FR-010**: Mortgage Duration's validation rules, messages and effect on the repayment schedule MUST be unchanged.
- **FR-011**: The server MUST reject any import limit that is not a whole number from 1 to 2,147,483,647, including one too large to store, fractional, not a number or missing, with an error that names each failing field and discloses no implementation detail. Nothing is saved.
- **FR-012**: The navigation preference and Amortization Schedule view saves MUST answer a body with a property name, or a text value the save reads, that cannot be decoded as text with their existing invalid-request response (400, same title and detail) and record the existing `invalid` outcome, never a server error. Nothing is saved.
- **FR-013**: Moving into any currency, percentage or whole-number entry field with Tab or Shift+Tab MUST leave its whole plain value selected, so typing replaces it. Clicking into a field MUST NOT select the whole value.
- **FR-014**: An available balance date that cannot be decoded as text MUST be rejected as an invalid date, with the existing error naming that field, never a server error. Nothing is saved.
- **FR-015**: A rejected Amortization Schedule view save MUST name each failing field (view, client identifier, client sequence) and why it failed, keeping its existing title and detail and disclosing no implementation detail.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: All three limits and Duration are shown grouped, without symbol or decimals, on opening, after leaving a field and after saving.
- **SC-002**: No typed or pasted input leaves a character other than a digit in a field being edited.
- **SC-003**: 100% of invalid entries are reported on the field concerned and none is saved.
- **SC-004**: The Import Limits screen's left edge matches that of other screens at desktop and narrow widths.
- **SC-005**: Every invalid import limit sent directly to the server is rejected with an error naming that field, and none is saved.
- **SC-006**: No undecodable name or text value sent to either preference save produces a server error, and none that the save reads changes the stored preference.
- **SC-007**: Typing after tabbing into a formatted field leaves only what was typed.
- **SC-008**: No undecodable balance date produces a server error or a saved balance.
- **SC-009**: Every rejected Amortization Schedule view save names exactly the fields that failed.

## Out Of Scope

- None

## Assumptions

- Constitution 1.10.0 (WEB-001, amended with this feature) governs whole-number entry controls.
- "Formatted as the currencies" means the behaviour of the existing currency fields: formatted when idle, plain while editing, comma grouping (`src/clutch-web/src/features/mortgages/FormattedNumberField.tsx`).
- The fields that change are the three import limits and Mortgage Duration.
- Stored values, permissions, auditing and when Save Limits is enabled are unchanged (settled; see `.specify/docs/code-index.md`). Server validation of import limits changes only as FR-011 states; Mortgage Duration's server validation is unchanged.
- FR-011 closes a gap the plan found: a value too large to store failed request reading with an error naming no field (SEC-004). Fixing it here was the user's decision on 2026-11-29.
- FR-012 fixes the same fault in two other endpoints, found by this feature's security review. Adding it here was the user's decision on 2026-11-29 ("Do this task here").
- FR-013 changes the shared currency field behaviour that FR-001 to FR-003 copy, so it applies to currency and percentage fields too. Fixing it here was the user's decision on 2026-11-29 ("Fix the Tab behaviour").
- FR-014 and FR-015 close gaps raised while adding FR-012. Fixing them here was the user's decision on 2026-11-29 ("Fix both errors").
- The 2,147,483,647 upper bound is the largest value the system can already store.
- Frontend guidance, the code index, `assumptions.md` and the Copilot copies are updated with the code change.
