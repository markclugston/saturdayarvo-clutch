# Feature Specification: Close Validation Gaps

**Feature Branch**: `038-close-validation-gaps`

**Created**: 2026-11-30

**Status**: Draft

**Input**: User description: "Close SEC-004 data validation gaps so every rule is enforced in the UI (errors shown on the field) and on the server (errors naming each failing field and why). 1) Account description, on both the Add an Account form (AccountsPage) and the Account Details form: validate in the UI that it is not blank after trimming, is at most 200 characters, and contains no account or card numbers (the same rule as AccountDescriptionValidator, reusing the browser copy already in csvFileConfigurationValidation.ts); show errors on the Description field; do not clear what the user typed when the server rejects it; the server must return a distinct message for blank, too long and contains an identifier. Account currency must also be validated in the UI with a field error. 2) Categories add and rename: validate in the UI that the name is not blank after trimming, at most 100 characters, and not already used by a sibling (case-insensitive); show errors on the name field, including server name errors. 3) Registration: validate the email and the password rules (at least 12 characters, an uppercase letter, a lowercase letter, a number and a symbol, at most 256 characters) in the UI with field errors; the server registration rejection must name each failing field and the rule that failed, without revealing whether an email is already registered. Sign-in stays deliberately non-specific. 4) Import file: check the selected file against the current maximum file size in the UI before upload, which requires the limit to be readable by signed-in users. 5) Endpoints that bind typed JSON bodies (mortgages, assets, available balances, accounts, categories, registration, sign-in) must answer a value of the wrong JSON type with a 400 that names the field, as the admin import limits and preference endpoints already do, while malformed JSON stays a generic 400."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Account Description Errors Shown On The Field (Priority: P1)

A user adding an account, or changing an account's description, is told on the Description field, before anything is sent, when the description is blank, too long or holds an account or card number. The Currency field says when no currency is chosen. If the server still rejects the description, its specific reason shows on the field and the typed text stays.

**Why this priority**: The account description is the only rule that keeps financial identifiers out of stored data, and it is the gap a user meets most often.

**Independent Test**: Enter each invalid description on both forms and confirm the field error, no request sent, and the typed text kept; send each invalid description straight to the server and confirm its distinct per-field message.

**Acceptance Scenarios**:

1. **Given** the Add an Account form, **When** the user submits a description of only spaces, **Then** the Description field shows the blank-description error and no account is created.
2. **Given** either form, **When** the description holds a card number (e.g. a 16-digit Visa number) or a labelled account number, **Then** the Description field shows the identifier error and nothing is sent.
3. **Given** the Add an Account form, **When** the user submits with no currency chosen, **Then** the Currency field shows an error.
4. **Given** a description the server rejects, **When** the response arrives, **Then** the server's message for that field shows on the Description field and the typed text is unchanged.
5. **Given** a direct request with a blank, a 201-character, or an identifier-holding description, **When** the server validates it, **Then** each gets its own message naming the `description` field.

---

### User Story 2 - Category Name Errors Shown On The Field (Priority: P1)

A user adding or renaming a category is told on the name field, before anything is sent, when the name is blank, too long, or already used by another category under the same parent. Server name errors also show on the field.

**Why this priority**: Categories are entered often, and today a blank-looking name only fails after a round trip with a form-level message.

**Independent Test**: Add and rename with blank, over-long and sibling-duplicate names; confirm field errors and no request; force a server name error and confirm it shows on the field.

**Acceptance Scenarios**:

1. **Given** the add form, **When** the name is only spaces, **Then** the name field shows an error and nothing is sent.
2. **Given** a parent with a child "Groceries", **When** the user adds "groceries" under the same parent, **Then** the name field shows the duplicate error and nothing is sent.
3. **Given** a category being renamed, **When** its own current name is kept with different letter case, **Then** no duplicate error is shown.
4. **Given** a server name error (e.g. a duplicate created elsewhere meanwhile), **When** the response arrives, **Then** it shows on the name field.

---

### User Story 3 - Registration Rules Checked Before Sending (Priority: P2)

A person creating an account is told on the Email and Password fields which rule fails before anything is sent. A rejection from the server names each failing field and rule, without revealing whether the email is already registered.

**Why this priority**: Registration is a one-off step per user, but today a failed password gives no reason at all.

**Independent Test**: Enter an invalid email and each password rule violation; confirm field errors and no request; send invalid registrations straight to the server and confirm per-field errors; register an existing email and confirm the response does not differ from other failures in a way that reveals the email exists.

**Acceptance Scenarios**:

1. **Given** the registration form, **When** the password lacks a symbol, **Then** the Password field names the missing rule and nothing is sent.
2. **Given** the registration form, **When** the email is not a valid address, **Then** the Email field shows an error.
3. **Given** a direct registration request with an 8-character password, **When** the server rejects it, **Then** the response names `password` and each rule it fails.
4. **Given** an email that is already registered and a valid password, **When** registration is attempted, **Then** the response does not state or imply that the email exists.
5. **Given** the sign-in form, **When** sign-in fails for any reason, **Then** the message stays as non-specific as today.

---

### User Story 4 - Oversized Import File Caught Before Upload (Priority: P2)

A user choosing a CSV file larger than the current maximum file size is told on the file field straight away, instead of after the upload.

**Why this priority**: It saves a wasted upload, but the server already refuses the file.

**Independent Test**: Set a small limit, choose a larger file as a non-administrator, confirm the file error and that no upload is sent.

**Acceptance Scenarios**:

1. **Given** a limit of 1,000 bytes, **When** a signed-in user chooses a 2,000-byte file, **Then** the file field shows the size error, giving the limit, and the review cannot be created.
2. **Given** an administrator changes the limit, **When** a user next opens the import page, **Then** the browser check uses the new limit.

---

### User Story 5 - Wrong-Typed Values Name Their Field (Priority: P3)

A caller sending a well-formed request whose value has the wrong type (e.g. text where a number belongs) gets a 400 that names that field, on every endpoint that takes a typed body.

**Why this priority**: The UI never sends wrong types, so only direct callers are affected.

**Independent Test**: For each listed endpoint, send one wrong-typed value and confirm a 400 naming that field; send malformed JSON and confirm a generic 400.

**Acceptance Scenarios**:

1. **Given** a mortgage request with `"openingBalance": "abc"`, **When** it is sent, **Then** the response is 400 and names `openingBalance`.
2. **Given** an asset request whose second valuation has `"value": true`, **When** it is sent, **Then** the response names `valuations[1].value`.
3. **Given** a body that is not valid JSON, **When** it is sent, **Then** the response is a generic 400 naming no field.

### Edge Cases

- Description with leading or trailing spaces around valid text → accepted, as the server trims or accepts it today.
- Description of exactly 200 characters, category name of exactly 100 → accepted on both sides.
- Description holding a number that is not a recognised card or labelled account number → accepted on both sides.
- Browser and server identifier rules must agree for the same text; a disagreement is a defect.
- Rename where the sibling-duplicate list is stale → the server's 409 name error shows on the field.
- Import limits cannot be loaded → the browser skips the size check and the server still enforces it; the page does not block import.
- Number too large for its field (e.g. `1e400`) → treated as a wrong-typed value naming the field.
- Several wrong-typed values in one request → each is named.
- Sign-in with a wrong-typed value → still the non-specific sign-in failure (no field disclosed beyond today's behaviour).

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The Add an Account and Account Details forms MUST reject, on the Description field and before sending, a description that is blank after trimming, longer than 200 characters, or holding an account or card number, using the same rule as the server.
- **FR-002**: The Add an Account form MUST show an error on the Currency field when no currency is chosen.
- **FR-003**: When the server rejects an account description or currency, its message MUST show on that field and the entered values MUST be kept.
- **FR-004**: The server MUST return a distinct message for a blank, too-long, and identifier-holding account description, keyed to `description`, on create and update.
- **FR-005**: The category add and rename forms MUST reject, on the name field and before sending, a name blank after trimming, longer than 100 characters, or matching a sibling's name ignoring letter case (excluding the category being renamed).
- **FR-006**: Server category name errors (invalid and duplicate) MUST show on the name field.
- **FR-007**: The registration form MUST check, on the field and before sending, that the email is a valid address of at most 256 characters and that the password has at least 12 and at most 256 characters, an uppercase letter, a lowercase letter, a number and a symbol, naming each failing rule.
- **FR-008**: A rejected registration MUST name each failing field (`email`, `password`) and the rules it fails, MUST NOT reveal whether the email is already registered, and server error messages MUST show on the matching fields.
- **FR-009**: Sign-in failures MUST remain non-specific.
- **FR-010**: The current maximum import file size MUST be readable by any signed-in user; other import limits stay administrator-only.
- **FR-011**: The import page MUST reject, on the file field and before upload, a file larger than the current maximum file size, stating the limit.
- **FR-012**: The mortgage, asset, available balance, account, category, registration and sign-in endpoints MUST answer a well-formed body with a wrong-typed or unrepresentable value with a 400 naming each such field, except sign-in, which keeps its non-specific failure.
- **FR-013**: Malformed JSON on those endpoints MUST remain a generic 400.
- **FR-014**: No new validation message MAY disclose implementation details (types, framework, paths, stack traces).

### Key Entities

- **Import Limits**: existing settings; the maximum file size becomes visible to signed-in users.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: Every rule the server applies to account descriptions, account currency, category names, registration email and password, and import file size is also applied in the UI, with the error on the field (verified by one automated test per rule on each side).
- **SC-002**: 100% of the invalid inputs listed in the acceptance scenarios are refused in the UI with no request sent.
- **SC-003**: Every server rejection of these inputs names each failing field and why; wrong-typed values on the listed endpoints name their field in 100% of tested cases.
- **SC-004**: A failed server save never clears what the user typed.
- **SC-005**: Registration responses for an existing email cannot be told apart from those for a new email with the same password failure.

## Out Of Scope

- None

## Assumptions

- Error format, field keys and ProblemDetails handling follow the existing code (`src/Clutch.API/Api/ProblemDetails/`); settled.
- The wrong-type approach mirrors the admin import limits and preference endpoints, which read the body and name failing fields (`src/Clutch.API/Api/Endpoints/AdminImportLimitEndpoints.cs`); settled.
- The browser identifier check reuses the existing copy in `src/clutch-web/src/features/imports/csvFileConfigurationValidation.ts`.
- Field errors use the established field error presentation of the Account Details and Import Limits forms.
- Messages already used by the server for these fields are reused where they exist; new distinct messages follow the existing wording style (e.g. "Enter a description of up to 200 characters").
- Registration with an existing email and a valid password keeps today's generic account-could-not-be-created result.
- The file-size limit is read when the import page loads; a limit changed while the page is open is still enforced by the server.
- The browser cannot check the row limit or file content without reading the whole file; the server remains the only check for those; this gap is recorded in `specs/vulnerability-roadmap.md` and is outside this feature.
