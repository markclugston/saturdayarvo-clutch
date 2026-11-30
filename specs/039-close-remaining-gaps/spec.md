# Feature Specification: Close Remaining Validation Gaps

**Feature Branch**: `039-close-remaining-gaps`

**Created**: 2026-11-30

**Status**: Draft

**Input**: User description: "Close the remaining SEC-004 data validation gaps recorded unticked in specs/vulnerability-roadmap.md (found by 038-close-validation-gaps), so every rule is enforced in the UI with the error on the field and on the server naming each failing field and why. 1) Import file: the browser checks the configured row limit (MaxRowsPerImport, readable by signed-in users) and every CSV content rule the server applies (CsvImportParser and ImportMappingValidator) before upload, showing the same failure with its row number; shared test samples hold the browser rules to the server rules; the server keeps all its checks. 2) Confirm import: a wrong-typed confirmPossibleDuplicates is answered with a 400 naming that field. 3) Query values of the wrong type (mortgage delete version, transaction list pageSize, import status reviewId) are answered with a 400 naming the value. 4) Sign-in: the email format rule used by registration, plus blank and length rules for email and password, are enforced in the UI on the field and on the server naming the field; wrong credentials, unknown email and lockout stay non-specific. 5) Category and group sibling names: names the database collation treats as equal are refused in the browser and by the service check as duplicates on the Name field; the database rule is unchanged. Out of scope: the registration response revealing that an address is already registered (stays on the roadmap)."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Import File Problems Found Before Upload (Priority: P1)

A user creating an import review is told, before the file is sent, when it has too many rows or holds content the server would refuse, with the same reason and row number.

**Why this priority**: These are the rules a user is most likely to break, and today each costs an upload and one of the limited import attempts.

**Independent Test**: For each content rule, choose a breaking file and request a review; confirm the failure is shown with its row and nothing is sent; send the same file straight to the server and confirm the same failure.

**Acceptance Scenarios**:

1. **Given** a row limit of 2, **When** a user requests a review of a 3-row file, **Then** the row-limit failure and row number are shown and nothing is sent.
2. **Given** a file whose third line has a date that does not match the selected format, **When** a review is requested, **Then** the date failure for row 3 is shown and nothing is sent.
3. **Given** a description that is blank, over 200 characters or holds an account or card number, **When** a review is requested, **Then** the description failure for its row is shown and nothing is sent.
4. **Given** a file that is malformed, not in a supported encoding, without a header row or without transaction rows, **When** a review is requested, **Then** that failure is shown and nothing is sent.
5. **Given** a file the server accepts, **When** a review is requested, **Then** the browser check passes and the review is created as today.

---

### User Story 2 - Sign-In Input Errors Shown On The Field (Priority: P2)

A person signing in is told on the Email or Password field when it is blank, too long or not a valid email address; wrong credentials still get the same non-specific message.

**Why this priority**: Every user meets sign-in, but today's browser check already stops most mistyped addresses.

**Independent Test**: Submit each invalid input and confirm the field error with no request; send each to the server and confirm it names the field; submit wrong credentials and confirm the unchanged message.

**Acceptance Scenarios**:

1. **Given** the sign-in form, **When** the email is blank or not a valid address, **Then** the Email field shows an error and nothing is sent.
2. **Given** the sign-in form, **When** the password is blank, **Then** the Password field shows an error and nothing is sent.
3. **Given** a direct sign-in request with an invalid email and no password, **When** the server rejects it, **Then** the response names `email` and `password`, each with its reason.
4. **Given** well-formed credentials that are unknown, wrong or locked out, **When** sign-in is attempted, **Then** the response is today's non-specific failure.

---

### User Story 3 - Sibling Names Differ Unless Only Letter Case Differs (Priority: P3)

A user adding or renaming a category is refused only for a name that matches a sibling's apart from letter case, the same in the browser, on the server and in storage.

**Why this priority**: Only unusual spellings are affected; today storage refuses some that the browser accepts.

**Independent Test**: With a sibling "Strasse", add "Straße" and confirm it is saved; add "STRASSE" and confirm the duplicate field error with no request.

**Acceptance Scenarios**:

1. **Given** a sibling "Strasse", **When** a user adds "Straße" under the same parent, **Then** it is saved.
2. **Given** a sibling "Food 🍕", **When** a user adds "Food 🍔", **Then** it is saved.
3. **Given** a sibling "Groceries", **When** a user adds "GROCERIES", **Then** the name field shows the duplicate error and nothing is sent.
4. **Given** existing categories, **When** the system is upgraded, **Then** every category keeps its name, parent and order.

---

### User Story 4 - Remaining Wrong-Typed Values Name Their Field (Priority: P3)

A caller sending a wrong-typed confirmation flag or query value gets a 400 naming it.

**Why this priority**: The UI never sends wrong types, so only direct callers are affected.

**Independent Test**: Send one wrong-typed value to each of the four operations and confirm a 400 naming it.

**Acceptance Scenarios**:

1. **Given** an import review, **When** it is confirmed with `"confirmPossibleDuplicates": "yes"`, **Then** the response is 400, names `confirmPossibleDuplicates`, and nothing is imported.
2. **Given** a mortgage deletion with `version=abc`, **When** it is sent, **Then** the response is 400, names `version`, and nothing is deleted.
3. **Given** a transaction list with `pageSize=abc`, or an import status with `reviewId=abc`, **When** it is sent, **Then** the response is 400 and names that value.

### Edge Cases

- Blank lines, quoted fields holding commas or line breaks, spaces around values, byte order marks, unpadded dates, group separators and currency codes → the browser accepts and refuses exactly what the server does.
- A file with several faults → the browser reports the same first failure the server would, except that a file with an encoding fault is reported as that fault.
- Import limits cannot be loaded → the browser skips the row-limit check, applies the content rules, and the server still enforces the limit.
- The browser check cannot read the file at all → the user is told the file could not be read and nothing is sent.
- The user chooses another file or changes the configuration after a failure → the earlier failure is cleared.
- Confirmation with no `confirmPossibleDuplicates` → treated as false, as today.
- Empty or absent query value → treated as absent, as today.
- Sign-in email of exactly 256 characters, otherwise valid → accepted on both sides.
- Sign-in with a wrong-typed email or password → 400 naming that field; a body that is not valid JSON → generic 400.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The current maximum rows per import MUST be readable by any signed-in user; the other administrator-only limits stay administrator-only.
- **FR-002**: Before sending an import file, the browser MUST refuse one with more transaction rows than that maximum, stating the same reason and row number as the server.
- **FR-003**: Before sending, the browser MUST apply every content rule the server applies when creating a review (encoding, CSV form, header, row shape, description, date, amount, number format, currency code, direction, balance, at least one row, and the mapping's fit to the file), reporting the same first failure and row number.
- **FR-004**: A file the server would accept MUST NOT be refused by the browser.
- **FR-005**: The server MUST keep every import check it applies today.
- **FR-014**: The header rules the browser applies today (at most 100 columns, each named, of at most 200 characters) MUST also be applied by the server, with the same reason on the file.
- **FR-006**: Shared samples MUST be run by both browser and server tests so the two sets of import rules cannot differ unnoticed.
- **FR-007**: The sign-in form MUST check, on the field and before sending, that the email satisfies the registration email rule and that the password is not blank and at most 256 characters.
- **FR-008**: The server MUST apply the same sign-in rules before looking for any account, answering 400 naming each failing field (`email`, `password`), including wrong-typed values, and those messages MUST show on the matching fields.
- **FR-009**: Unknown email, wrong password and lockout MUST keep today's non-specific failure.
- **FR-010**: The browser, the server check and the stored uniqueness rule MUST all treat sibling category names as duplicates exactly when they differ only in letter case, reported on the name field; existing categories are kept unchanged.
- **FR-011**: A wrong-typed `confirmPossibleDuplicates` MUST be answered with a 400 naming it, importing nothing.
- **FR-012**: A wrong-typed mortgage deletion `version`, transaction list `pageSize` or import status `reviewId` MUST be answered with a 400 naming it, changing nothing.
- **FR-013**: No new validation message MAY disclose implementation details or repeat sensitive file content.

### Key Entities

- **Import Limits**: existing settings; the maximum rows per import becomes visible to signed-in users.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [x] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: Every import content and header rule, the row limit, the sign-in rules and the sibling-name rule are each verified by at least one automated test on both sides.
- **SC-002**: 100% of the shared import samples give the same outcome, failure and row number in the browser and on the server.
- **SC-003**: 100% of the invalid inputs in the acceptance scenarios for stories 1 to 3 are refused in the UI with no request sent.
- **SC-004**: Every wrong-typed value in story 4 is named in the response in 100% of tested cases.
- **SC-005**: The user sees progress or a result within half a second of asking for a review.

## Out Of Scope

- The registration response revealing that an address is already registered (stays on the roadmap).

## Assumptions

- Error format, field keys and ProblemDetails handling follow the existing code (`src/Clutch.API/Api/ProblemDetails/`); settled.
- Wrong-typed body values follow `src/Clutch.API/Api/Endpoints/JsonBody.cs`; settled.
- Browser and server rules are held together by shared samples as in `tests/Clutch.API.Tests/ParitySamples.cs`; settled.
- Sign-in field errors reverse feature 038's choice that sign-in names no field, for input rules only; they depend only on what was typed, so they reveal nothing about accounts (chosen 2026-11-30, the recommended option offered to the user).
- All CSV content rules are checked in the browser, not only the row limit (chosen 2026-11-30, the recommended option offered to the user).
- The sibling-name rule replaces the description's "database rule is unchanged": the user chose "Ignore letter case only" on 2026-11-30 after being told storage also treats names differing only by emoji as equal.
- Mortgage and CSV file configuration name uniqueness are unchanged (separate roadmap items).
- Duplicate-transaction detection and account state are not file content rules; they stay with the server review.
- Limits are read when the import page loads; a limit changed while the page is open is still enforced by the server.
- Rate limits, lockout, body size limits and CSRF protection are unchanged.
