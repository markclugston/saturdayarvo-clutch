# Feature Specification: Editable CSV File Configurations

**Feature Branch**: `035-editable-import-settings`

**Created**: 2026-11-29

**Status**: Draft

**Input**: User description: "In the account import transactions screen: 1. Don't have a view settings button; always have them showing; if no settings have been selected show blank values. 2. Where it currently says 'System Settings' in the view settings section, show the name of the settings being used (e.g. Bankwest), as an editable text box so the settings can be saved under a new name; the name is unique per user. 3. The view screen must double as the enter new settings screen, so the values are the drop-downs etc. used on the entry screen. 4. If settings or the name have been changed, the 'Review Import' button changes to 'Save Settings & Review Import'; if clicked the new settings are saved; selecting another pre-saved setting discards any changes, with no warning. 5. The 'Import Settings' and view settings inputs are disabled until a CSV has been selected. 6. Rename 'CSV File' to 'Step 1: Select A CSV File To Import'. 7. Add a heading above the import settings drop-down: 'Step 2: Select The Configuration of The CSV File'. 8. 'Review Import' is disabled unless Step 1 and Step 2 are both complete. 9. All business rules must be validated on the server before Review Import can succeed."

Changes the import screen of `specs/033-named-import-settings`: its separate view (User Story 3) and entry (User Story 2) of settings become one always-visible, editable configuration panel, and user configurations become editable. The concept 033 calls an "import setting" is renamed "CSV file configuration" everywhere (FR-019).

## Clarifications

### Session 2026-11-29

- Q: When a selected configuration's values or name are changed and saved, is it updated in place or saved as a new configuration? → A: A system configuration is read only, so its changes are always saved as a new user configuration. A user configuration is updated in place.
- Q: What is the "Import Setting" drop-down called? → A: "CSV File Configuration", and the concept is renamed to match everywhere: UI text, API, entities and database. The button requested as "Save Settings & Review Import" therefore reads "Save Configuration & Review Import".

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Guided two-step import screen (Priority: P1)

The user sees two numbered steps: choose a CSV file, then choose its configuration. Configuration controls stay disabled until a file is chosen, and the review button stays disabled until both steps are complete.

**Why this priority**: The step order and enablement rules shape every import.

**Independent Test**: Open the import screen, confirm the headings and disabled controls, choose a file and a configuration, and confirm the review button becomes enabled.

**Acceptance Scenarios**:

1. **Given** the import screen, **When** it opens, **Then** the file section is headed "Step 1: Select A CSV File To Import" and the configuration section "Step 2: Select The Configuration of The CSV File", above the "CSV File Configuration" drop-down.
2. **Given** no CSV file is chosen, **When** the user views the screen, **Then** the "CSV File Configuration" drop-down, the name and every configuration value are disabled, and "Review Import" is disabled.
3. **Given** an account with a remembered configuration and no file chosen, **When** the screen opens, **Then** the remembered configuration's name and values are shown, disabled.
4. **Given** a file is chosen, **When** the header row has been read, **Then** the drop-down, name and values become enabled.
5. **Given** a file is chosen but Step 2 is incomplete, **When** the user views the screen, **Then** "Review Import" is disabled.
6. **Given** a file is chosen and Step 2 is complete, **When** the user views the screen, **Then** "Review Import" is enabled.
7. **Given** the chosen file is removed or cannot be read, **When** the screen updates, **Then** Step 1 is incomplete and the configuration inputs and "Review Import" are disabled again.

---

### User Story 2 - Always-visible, editable configuration (Priority: P1)

The configuration is always shown as the entry controls, filled from the selected configuration or blank, with its name in an editable text box, so the user can check and adjust it in one place.

**Why this priority**: It replaces both the separate view and the separate entry of settings.

**Independent Test**: Select "Bankwest" and confirm its name and every value are shown in editable controls without pressing any view button; clear the selection and confirm every control is blank.

**Acceptance Scenarios**:

1. **Given** the import screen, **When** it opens, **Then** there is no button to view, hide or enter a configuration; the configuration panel is always shown.
2. **Given** no configuration is selected, **When** the user views the panel, **Then** the name and every value are blank.
3. **Given** a configuration is selected, **When** the user views the panel, **Then** the name box holds its name (e.g. "Bankwest") and each value is shown in the same control the entry form uses.
4. **Given** a file is chosen, **When** the user views the column controls, **Then** each offers the file's columns by number and name.
5. **Given** a configuration is selected, **When** the user views the panel, **Then** it shows whether it is a system or user configuration, without relying on colour alone.
6. **Given** the panel, **When** the user changes a value, **Then** the controls that apply to the chosen amount layout are shown, as on the existing entry form.

---

### User Story 3 - Save a changed configuration while starting a review (Priority: P1)

When the user changes the name or any value, the review button becomes "Save Configuration & Review Import"; clicking it saves the configuration and creates the review.

**Why this priority**: It is how new configurations are created once the separate entry screen is gone.

**Independent Test**: Select "Bankwest", rename it to "Bankwest Credit", change the date format, click "Save Configuration & Review Import", and confirm the review appears and "Bankwest Credit" is listed in the drop-down for another account.

**Acceptance Scenarios**:

1. **Given** a selected configuration with nothing changed, **When** the user views the button, **Then** it reads "Review Import" and reviewing uses the selected configuration unchanged.
2. **Given** the user changes the name or any value, **When** the user views the button, **Then** it reads "Save Configuration & Review Import".
3. **Given** the user changes values back to the selected configuration's exact name and values, **When** the user views the button, **Then** it reads "Review Import" again.
4. **Given** no configuration is selected and the user enters a name and complete values, **When** the user views the button, **Then** it reads "Save Configuration & Review Import" and is enabled.
5. **Given** a changed configuration that passes server validation together with the file, **When** the user clicks "Save Configuration & Review Import", **Then** it is saved under the entered name, the drop-down lists and selects it, and the review is shown.
6. **Given** a changed configuration, **When** server validation of the name, values or file fails, **Then** nothing is saved, no review is created, and each failing field or row is identified.
7. **Given** a changed configuration, **When** the user selects a different saved configuration, **Then** the changes are discarded without warning and the panel shows the newly selected one.
8. **Given** a changed configuration, **When** the user clears the drop-down selection, **Then** the changes are discarded without warning and the panel is blank.
9. **Given** a system configuration is selected and its values changed, **When** the user saves under a new unique name, **Then** a new user configuration is created and the system configuration is unchanged.
10. **Given** a system configuration is selected and its values changed, **When** the user saves without changing its name, **Then** the name field says the name is taken and nothing is saved.
11. **Given** a user configuration is selected, **When** the user changes its values or name and saves, **Then** that configuration is updated in place and no new one is created.
12. **Given** a user configuration remembered by other accounts is updated, **When** the user next imports into one of them, **Then** it offers the configuration with its new name and values.

---

### User Story 4 - Server-validated review (Priority: P2)

Whatever the browser checks, the server checks every business rule before a review is created.

**Why this priority**: UI checks can be bypassed; imports and saved configurations must stay correct.

**Independent Test**: Submit a review request that bypasses the UI with a duplicate name, invalid values and a mismatched file, and confirm each is rejected with the failing field identified.

**Acceptance Scenarios**:

1. **Given** a request with no file or an unreadable file, **When** it reaches the server, **Then** it is rejected and no review or configuration is created.
2. **Given** a request with no selected configuration and no complete new configuration, **When** it reaches the server, **Then** it is rejected, identifying the missing configuration.
3. **Given** a new name that is blank or already used by a configuration the user can see, **When** it reaches the server, **Then** it is rejected, identifying the name field.
4. **Given** values that are invalid or do not fit the file or the account's currency, **When** they reach the server, **Then** they are rejected, identifying each failing field or row.
5. **Given** a selected configuration that has been deleted or belongs to another user, **When** it reaches the server, **Then** it is rejected and nothing is saved.

### Edge Cases

- The selected configuration does not fit the chosen file → the mismatch message is shown and the user adjusts the values (which makes it a changed configuration) or selects another.
- Name changed only, values unchanged → counts as changed; the button reads "Save Configuration & Review Import".
- Name differs from an existing one only by letter case or surrounding spaces → rejected as a duplicate, unless it is the selected user configuration's own name.
- A system configuration's values are changed but its name is kept → the name is rejected as a duplicate; system names are reserved.
- A user configuration is renamed to another configuration's name → rejected as a duplicate; nothing is saved.
- A user configuration is deleted, or updated elsewhere, after it was selected and before saving → nothing is saved; the user is told it has changed or no longer exists and the panel reloads from the drop-down.
- A user configuration is updated after an import using it reached review → that review keeps the values it was created with.
- A new file is chosen after changing the configuration → the changes are kept and checked against the new file.
- The selected user configuration is deleted → the drop-down and panel become blank.
- The name is taken between the user's last change and the server check → nothing is saved; the name field says the name is taken.
- Saved configurations cannot be retrieved → the panel starts blank and the user can still enter a new configuration.
- Saving succeeds but the review is then cancelled → see the Assumptions on when configurations are saved.
- Audit rows written before the rename → keep their original event codes (AUD-001).

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The import screen MUST NOT offer a "View Setting"/"Hide Setting" button or a separate "Enter New Settings"/"Use Saved Setting" mode; the configuration panel MUST always be shown while a review is not in progress.
- **FR-002**: The configuration panel MUST show every value in the same entry controls (drop-downs, text boxes and options) the existing entry form uses, filled from the selected configuration, or blank when none is selected.
- **FR-003**: The panel MUST show the selected configuration's name in an editable text box in place of the "System Setting"/"Your Setting" label; it MUST be blank when none is selected.
- **FR-004**: The panel MUST still show whether the selected configuration is a system or user configuration, without relying on colour alone.
- **FR-005**: The file section label "CSV File" MUST read "Step 1: Select A CSV File To Import".
- **FR-006**: A heading "Step 2: Select The Configuration of The CSV File" MUST appear above the "CSV File Configuration" drop-down.
- **FR-007**: The "CSV File Configuration" drop-down, the name box and every configuration value MUST be disabled until a CSV file has been chosen and its header row read.
- **FR-008**: Step 1 is complete when a CSV file is chosen and its header row read; Step 2 is complete when the panel holds a non-blank name and every value required by the chosen amount layout.
- **FR-009**: The review button MUST be disabled unless Step 1 and Step 2 are both complete and an import can start.
- **FR-010**: The review button MUST read "Save Configuration & Review Import" when the panel's name or any value differs from the selected configuration, or when none is selected; otherwise it MUST read "Review Import".
- **FR-011**: Clicking "Save Configuration & Review Import" MUST save the panel's configuration under its name and create the review, provided every business rule passes on the server; the saved configuration MUST then be listed for all the user's accounts and selected in the drop-down.
- **FR-012**: Selecting a different saved configuration, or clearing the selection, MUST discard unsaved changes in the panel without a warning.
- **FR-013**: A configuration name MUST remain unique per user among the configurations the user can see, ignoring letter case and surrounding spaces; system configuration names are reserved. A user configuration keeping its own name is not a duplicate.
- **FR-014**: System configurations are read only and MUST NOT be changed; saving changes made from a system configuration, or with none selected, MUST create a new user configuration under the entered name.
- **FR-014a**: Saving changes made from a selected user configuration MUST update it in place (name and values), keeping its identity, so every account remembering it offers the updated configuration; no new one is created.
- **FR-014b**: Updating a user configuration MUST NOT change transactions already imported or reviews already created with it.
- **FR-015**: Before a review is created, the server MUST validate every business rule: a file is present and readable; a saved configuration is selected or a complete new configuration with a valid name is supplied; the selected configuration exists and is the user's or a system configuration; the name is unique; every value is valid and fits the file and the account currency; and import availability. Failures MUST identify each failing field or row, and MUST NOT save a configuration or create a review.
- **FR-016**: The UI MUST also validate the name and values, showing errors on the failing controls (SEC-004).
- **FR-017**: Deleting the selected user configuration MUST remain available on the import screen, disabled with the other configuration inputs until a file is chosen.
- **FR-018**: Selection memory per account, deletion, the "Bankwest" system configuration and review, duplicate and confirmation rules from `specs/033-named-import-settings` MUST be unchanged except as stated here.
- **FR-019**: The concept 033 calls an "import setting" MUST be named "CSV file configuration" everywhere: visible text (the drop-down label reads "CSV File Configuration"), API paths, fields and error codes, domain entities, services, database tables, columns and constraints, audit event codes, metrics, frontend modules and tests. Stored configurations, account selections and review references MUST survive the rename unchanged.

### Key Entities

- **CSV file configuration**: Called "import setting" in `specs/033-named-import-settings`. A named configuration for reading a CSV, either a read-only system configuration or a user configuration owned by one user; user configurations can now be updated in place.
- **Configuration panel state**: The name and values on screen, compared with the selected configuration to decide whether they have changed.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [x] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [x] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: A user can check every value of the selected configuration with no extra click after choosing a file.
- **SC-002**: A user can derive and save a new configuration from an existing one and start its review in a single click after editing.
- **SC-003**: In acceptance tests, the review button is never enabled while Step 1 or Step 2 is incomplete, and the configuration inputs are never enabled before a file is chosen.
- **SC-004**: In acceptance tests, every business rule rejected by the UI is also rejected when sent directly to the server, with the failing field identified.
- **SC-005**: In acceptance tests, the button label matches whether the panel differs from the selected configuration in 100% of cases.
- **SC-006**: After the rename, no visible text, API contract, entity, table, column or constraint uses the "import setting" name, and every configuration, account selection and review reference that existed before still resolves.

## Out Of Scope

- Rewriting audit rows recorded before the rename (AUD-001 forbids it).
- Renaming the feature folder and branch `035-editable-import-settings`, or the historical `specs/033-named-import-settings` documents.

## Assumptions

- Account ownership, sign-in, CSRF, error format, audit of configuration creation and deletion, and import concurrency follow the existing implementation (`.specify/docs/code-index.md`).
- Updating a user configuration is audited, as creating and deleting are.
- Concurrent updates to the same user configuration use the existing version check (`src/Clutch.API/Application/Mortgages/MortgageService.cs`); no edit leases.
- A configuration is saved in the same server operation that creates the review, so a rule failure saves nothing; once the review exists, the saved configuration stays even if the import is later cancelled, abandoned or fails. This replaces 033's rule that new settings are saved only on confirmation, as item 4.1 ("if clicked the new settings will be saved") asks.
- The account still remembers a configuration only after a successful import, as in 033.
- Comparison of changed name and values ignores surrounding spaces in the name.
- Entry controls that do not apply to the chosen amount layout are hidden, as on the existing entry form.
- Without a file, column values are shown by number, as the existing view does.
- The existing client-side check that a selected configuration fits the file stays, and its message now points the user to edit the values or select another configuration.
- Choosing a different file does not reset the panel.
- The rename is a breaking API change; the web client and API deploy together, as they do today.
- Title Case labels and headings follow WEB-001; the requested heading texts are used as given.
- Theme, accessibility and responsive behaviour follow the constitution and style guide.
