# Feature Specification: Named Import Settings

**Feature Branch**: `claude/csv-import-settings-945f4f`

**Created**: 2026-11-29

**Status**: Draft

**Input**: User description: "Replace per-account saved CSV import settings with named settings, unique to the signed-in user, chosen from a drop-down at import, remembered per account, and reusable across all of the user's accounts; seed an undeletable 'Bankwest' setting available to all users; let the user see the selected settings before importing." Added during specification: "for new accounts the settings drop down should be empty and required before an import can happen."

Replaces the one-set-per-account behaviour of `specs/002-save-import-settings`.

## Clarifications

### Session 2026-11-29

- Q: What happens to settings already saved against accounts? → A: They are discarded.
- Q: What can users do with settings? → A: Default system settings (e.g. Bankwest) are differentiated from user-entered settings. User-entered settings can be deleted; an account using a deleted setting has its remembered setting blanked, as for a new account.
- Q: When the user chooses to enter new settings while a saved setting is selected, should the form start filled in with that setting's values? → A: Yes. It is filled in with them and the name is blank; the selected setting is unchanged. With no setting selected, the form starts blank.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Import with a saved setting (Priority: P1)

The user starts a CSV import, picks a saved setting by name and imports; the account offers the same setting next time.

**Why this priority**: Choosing and remembering a named setting is the core change.

**Independent Test**: Import into a new account with "Bankwest", start another import and confirm "Bankwest" is already selected.

**Acceptance Scenarios**:

1. **Given** a new account, **When** the user starts an import, **Then** the settings drop-down is empty and the import cannot proceed.
2. **Given** an account that had saved settings before this feature, **When** the user first starts an import, **Then** the drop-down is empty.
3. **Given** an empty drop-down, **When** the user tries to proceed, **Then** a message says a setting is required.
4. **Given** the drop-down is open, **When** the user views it, **Then** it lists the system settings and the user's own settings by name, tells the two apart, and shows no other user's settings.
5. **Given** an import into an account succeeds, **When** the user next starts an import into it, in any session or device, **Then** the setting used is already selected.
6. **Given** a preselected setting, **When** the user selects another and the import succeeds, **Then** the account preselects the new one next time.
7. **Given** a changed selection, **When** the import is cancelled, abandoned or fails, **Then** the account's remembered setting is unchanged.

---

### User Story 2 - Create and name new settings (Priority: P1)

The user enters new import settings for a file, names them, and can then select them on any of their accounts.

**Why this priority**: Without it the user is limited to the system settings.

**Independent Test**: Import into one account with new named settings, then select that name when importing into another account.

**Acceptance Scenarios**:

1. **Given** no setting is selected, **When** the user chooses to enter new settings, **Then** a blank settings entry form is offered with a name field.
2. **Given** a system or user setting is selected, **When** the user chooses to enter new settings, **Then** the form is filled in with its values and the name field is blank.
3. **Given** a form filled in from a selected setting, **When** the user changes values and the import succeeds under a new name, **Then** the selected setting is unchanged.
4. **Given** new settings with a unique name, **When** the import succeeds, **Then** they are saved, remembered for that account, and listed for all of the user's accounts.
5. **Given** a name that is blank or already used by a setting the user can see, **When** the user tries to proceed, **Then** the name field shows why and nothing is saved.
6. **Given** two users, **When** each saves settings with the same name, **Then** both succeed and neither sees the other's.
7. **Given** new settings, **When** the import is cancelled, abandoned or fails, **Then** they are not saved.

---

### User Story 3 - Check the selected settings (Priority: P2)

Before importing, the user views what the selected setting contains to confirm it is the right one.

**Why this priority**: A wrong choice can misread a file.

**Independent Test**: Select "Bankwest" and verify every value it holds is shown before the import proceeds.

**Acceptance Scenarios**:

1. **Given** a setting is selected, **When** the user asks to view it, **Then** all of its values are shown in readable form, with whether it is a system or user setting, without changing it.
2. **Given** a CSV file is chosen, **When** the user views the selected setting, **Then** each mapped column shows its number and the file's column name.
3. **Given** no file is chosen, **When** the user views the selected setting, **Then** mapped columns are shown by number.
4. **Given** the details are shown, **When** the user selects another setting, **Then** the details show the new selection.

---

### User Story 4 - Delete a user setting (Priority: P2)

The user removes a setting they created and no longer want.

**Why this priority**: It lets the user clear wrong or outdated settings.

**Independent Test**: Delete a setting remembered by two accounts and verify it is gone and both accounts start with an empty drop-down.

**Acceptance Scenarios**:

1. **Given** a user setting, **When** the user chooses to delete it, **Then** a confirmation names it and states that accounts using it will need a new selection.
2. **Given** the confirmation, **When** the user confirms, **Then** the setting is removed from the drop-down for all their accounts.
3. **Given** accounts remembering the deleted setting, **When** the user next imports into one, **Then** its drop-down is empty and a selection is required.
4. **Given** accounts remembering other settings, **When** a setting is deleted, **Then** their selections are unchanged.
5. **Given** the confirmation, **When** the user cancels, **Then** nothing changes.
6. **Given** a system setting, **When** it is selected, **Then** no delete action is available.

### Edge Cases

- Selected setting names a column the file does not have, or fails validation against the file → message says so; the user selects another or enters new settings; nothing is imported.
- Selected setting's number format is not supported by the account's currency → treated the same as a setting that does not fit the file.
- Name differs from an existing one only by letter case or surrounding spaces → rejected as a duplicate.
- Name matches a system setting (e.g. "Bankwest") → rejected as a duplicate.
- Name is taken between review and confirmation → import is not saved; the user is told the name is taken.
- A deleted setting's name is entered again → accepted.
- The selected setting is deleted → the drop-down becomes empty.
- A setting selected on screen has since been deleted elsewhere → proceeding says it no longer exists; the user selects another or enters new settings.
- A setting is deleted after an import using it reaches review → the import can still be confirmed with the reviewed values; the account remembers no setting.
- Deletion fails → accessible message; the setting and all remembered selections are unchanged.
- Saved settings cannot be retrieved → accessible message; no setting is shown as selected; the user can retry or enter new settings.
- A remembered setting cannot be read → accessible message; the user selects another or enters new settings.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST store import settings as named settings, not as one set of values held against each account; each is either a system setting available to all users or a user setting owned by one user.
- **FR-002**: A setting name MUST be required and unique among the settings the signed-in user can see, ignoring letter case and surrounding spaces; different users MAY use the same name.
- **FR-003**: The import screen MUST offer a drop-down of the system settings and the signed-in user's own settings, identified by name.
- **FR-004**: System settings MUST be visibly differentiated from user settings, in the drop-down and when viewed, without relying on colour alone.
- **FR-005**: Users MUST be able to select any listed setting for an import into any of their accounts.
- **FR-006**: An import MUST NOT proceed until a saved setting is selected or complete new settings with a valid name are entered.
- **FR-007**: For a new account, and any account with no remembered setting, the drop-down MUST be empty; the system MUST NOT choose one for the user.
- **FR-008**: After a successful import, the system MUST remember the setting used for that account and preselect it next time; if imports to an account succeed concurrently, the last one committed wins.
- **FR-009**: Cancellation, abandonment, rejection or failure of an import MUST NOT create a setting or change an account's remembered setting.
- **FR-010**: Users MUST be able to enter new settings, covering everything the existing import settings entry supports, and save them under a name. The entry form MUST start filled in with the selected setting's values, or blank when none is selected; the name MUST start blank.
- **FR-011**: New settings MUST be saved together with the successful import that uses them, and then be listed for all of that user's accounts.
- **FR-012**: The system MUST provide a system setting named "Bankwest" to all users, present without any user action, with the values under Seed Data.
- **FR-013**: No user MUST be able to delete or change a system setting.
- **FR-014**: Users MUST be able to delete their own user settings, after confirming.
- **FR-015**: Deleting a setting MUST, in the same operation, blank the remembered setting of every account using it, leaving each as a new account (FR-007); imported transactions are unaffected.
- **FR-016**: Settings saved against accounts before this feature MUST be discarded; every existing account starts with no remembered setting.
- **FR-017**: Before proceeding, users MUST be able to view every value of the selected setting: date, description, amount and balance columns, date format, amount layout, direction or sign conventions and number format.
- **FR-018**: Users MUST NOT be able to list, view, use, delete or be remembered against another user's settings.
- **FR-019**: Setting names and values MUST be validated in the UI and on the server, with errors identifying each failing field.
- **FR-020**: Selecting a setting MUST NOT bypass file and transaction validation, import review, duplicate warnings, confirmation or import concurrency rules.
- **FR-021**: Saved settings MUST hold configuration and the name only, never imported rows, transaction values, file contents or account and card identifiers.

### Seed Data

Name: `Bankwest` (system setting)

```json
{"dateColumn":2,"descriptionColumn":3,"dateFormat":"dd/MM/yyyy","amountMode":"SeparateIncomingOutgoing","signedAmountColumn":null,"incomingAmountColumn":6,"outgoingAmountColumn":5,"amountColumn":null,"directionColumn":null,"incomingSign":null,"incomingDirectionValue":null,"outgoingDirectionValue":null,"numberFormat":"dot-decimal-comma-grouping","balanceColumn":7}
```

Column values count from zero: date is the file's 3rd column, description 4th, outgoing 6th, incoming 7th, balance 8th.

### Key Entities

- **Import setting**: A named configuration for reading a CSV; a system setting (available to all, permanent) or a user setting (owned by one user, deletable).
- **Account**: Belongs to a user; remembers at most one import setting, the one used by its last successful import.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [x] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [x] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: After one successful import, a repeat import into the same account needs no settings selection or entry.
- **SC-002**: A user can import a Bankwest file into a new account by selecting one setting, with no manual column mapping.
- **SC-003**: Settings entered once can be used on every one of the user's accounts without re-entry.
- **SC-004**: In acceptance tests, no user sees, uses or deletes another user's settings, and no duplicate name is accepted.
- **SC-005**: Every value of the selected setting can be checked from the import screen before proceeding.
- **SC-006**: In acceptance tests, after a deletion no account offers the deleted setting, and no system setting can be deleted.

## Out Of Scope

- None

## Assumptions

- Account ownership, sign-in, CSRF and error format follow the existing implementation (`.specify/docs/code-index.md`).
- Creating and deleting user settings is audited, as other user data changes are today.
- A successful import means confirmed and saved; as now, settings are saved in the same operation as the transactions, so both succeed or neither does.
- Because a setting is required for every import and is remembered afterwards, new settings must be named; there is no unnamed one-off import.
- Editing and renaming saved settings were not requested, so neither is specified; different values are saved as new settings.
- Deletion is offered on the import screen for the selected user setting; no separate management page was requested.
- Deletion takes effect once confirmed, whether or not an import follows.
- System setting names are reserved, so the drop-down never shows two identical names.
- Name length limit and drop-down ordering are decided at planning.
- Theme, accessibility and responsive behaviour follow the constitution and style guide.
