# Feature Specification: Account Available Balances

**Feature Branch**: `033-account-available-balance`

**Created**: 2026-11-29

**Status**: Draft

## Clarifications

### Session 2026-11-29

- Q: Should a second available balance for the same date be rejected, replace the existing one, or be kept alongside it? → A: Rejected (FR-011).
- Change request (user, after the first build): "1. join the description and the available balance in to the same group box. put description at the top, then underneath put available balance date and value on the next line. 2. to the right of the available balance value, put a Save button. 3. the save button will save the description and available balance details. 4. make the available balance list take 1/3 of the available space on screen." → FR-003, FR-004, FR-006, SC-004 and the list difference below replace the separate Available Balance group box and the content-sized list.

**Input**: User description: "on the account screen provide: 1. a list next to the transactions list that allows a user to enter an available balance. 2. this is optional and will require if entered the available balance amount in the currency of the account and a date. 3. on screen you enter the details in a new group box to the right of the description group box with its own save button. 4. the available balance group box is to only take up as much space on screen as it requires to show the input fields. 5. the list of available balances is only to take as much space as required to comfortably show its data. 6. when saved it will show in a list to the right of the transactions list displaying both the date, available balance, delete trash can."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Record An Available Balance (Priority: P1)

On the Account Details screen, the user enters a date and an available balance amount on the line beneath the Account Description, in the same group box, and selects Save. The entry appears in an Available Balances list to the right of the transactions list.

**Why this priority**: Recording the bank's available balance is the purpose of the feature.

**Independent Test**: Open an account, enter a date and amount, save; confirm the entry appears in the list with that date and amount, and remains after reloading the screen.

**Acceptance Scenarios**:

1. **Given** an account with no available balances, **When** the user enters a date and an amount and selects "Save", **Then** the entry is saved and shown in the Available Balances list with its date and amount in the account's currency, and the inputs are cleared.
2. **Given** the group box, **When** the user tries to save with only one of the date and the amount entered, **Then** nothing is saved and the missing field is identified in the UI.
3. **Given** an account, **When** the user never enters an available balance, **Then** the account works exactly as it does today and the list shows its empty state.
4. **Given** a changed description and an entered date and amount, **When** the user selects "Save", **Then** both are saved.
5. **Given** a changed description and empty date and amount, **When** the user selects "Save", **Then** only the description is saved.

---

### User Story 2 - Delete An Available Balance (Priority: P2)

Each entry in the Available Balances list has a trash can button. The user confirms the deletion and the entry is removed.

**Why this priority**: Mistaken entries must be removable, but recording comes first.

**Independent Test**: Save an entry, delete it through the trash can and confirm; confirm it is gone after reloading.

**Acceptance Scenarios**:

1. **Given** a saved entry, **When** the user selects its trash can and confirms, **Then** the entry is removed from the list and a toast names it.
2. **Given** the delete confirmation, **When** the user cancels, **Then** the entry remains.

### Edge Cases

- Amount of zero or a negative amount (for example, an overdrawn account) → accepted.
- Date in the future → rejected with a field error.
- Amount with more decimal places than the account's currency allows, or a non-numeric amount → the entry field cannot show it; the server rejects it with a field error if sent.
- A second entry for a date that already has one → rejected with a date field error; the user deletes the existing entry first.
- The entry was already deleted elsewhere when the user confirms delete → the dialog says it is gone and offers "Close" (list standard).
- Many entries → the list scrolls with the page under the list standard; the newest date is shown first.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: An account MAY have zero or more available balances; none is required.
- **FR-002**: Each available balance MUST have a date and an amount, both required, with the amount in the account's currency.
- **FR-003**: The Account Details screen MUST show one group box with the Account Description at the top and, on the line beneath, an "Available Balance Date" input, an "Available Balance" amount input and a "Save" button to the right of the amount.
- **FR-004**: "Save" MUST save the description when it has changed and the available balance when either of its fields has been entered; with both fields empty no available balance is saved (FR-001).
- **FR-005**: The Account Details screen MUST show an Available Balances list to the right of the transactions list, with columns Date, Available Balance and a delete (trash can) action per row.
- **FR-006**: Where the lists sit side by side, the Available Balances list MUST take one third of the width and the transactions list the rest.
- **FR-007**: Saving MUST add the entry to the list without leaving the screen; deleting MUST remove it after confirmation.
- **FR-008**: The date and amount MUST be validated in the UI and on the server: both required, the date not in the future, the amount a valid amount for the account's currency.
- **FR-009**: The list MUST order entries by date, newest first.
- **FR-011**: An account MUST have at most one available balance per date; saving a second for the same date MUST be rejected with a date field error, in the UI and on the server.
- **FR-010**: The system MUST allow only the account's owner to view, add or delete its available balances.

### Key Entities *(include if feature involves data)*

- **Available Balance**: the bank-reported available balance of one account on one date; attributes: account, date, amount (account currency).

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [x] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [x] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: A user can record an available balance in under 30 seconds from opening the account.
- **SC-002**: 100% of saved entries appear in the list with the date and amount entered, and persist after reload.
- **SC-003**: 100% of invalid entries (missing date or amount, future date, invalid amount) are rejected with the failing field identified.
- **SC-004**: Where the lists sit side by side, the Available Balances list takes one third of the width and the transactions list two thirds.

## Out Of Scope

- None

## Assumptions

- Editing an entry is not requested; the list offers delete only (list standard: show only requested actions).
- List differences asked for in the description and change request, and so approved by the user's own words: entries are added through the fields beneath the description, saved by that box's single Save button, not an "Add" button in the heading row; the list card is one third of the lists row. All other list behaviour follows the list standard (`clutch-ui-style` §12; reference `src/clutch-web/src/features/assets/AssetsPage.tsx`), including the delete confirmation dialog, empty, loading and failure states, and pinned scrolling.
- Amount entry and display reuse the currency entry field and amount formatting (`src/clutch-web/src/features/mortgages/FormattedNumberField.tsx`, `src/clutch-web/src/lib/formatCurrencyAmount.ts`).
- Saving and deleting an available balance write audit records as other saved data does (`src/Clutch.API/Application/Transactions/TransactionService.cs`).
- "Not in the future" uses the settled latest-date rule (UTC+14, so a valid local date is never rejected) and message (`src/Clutch.API/Domain/Assets/AssetValidator.cs`).
- Ownership, authorization, error format and validation responses are settled (`src/Clutch.API/Domain/Accounts/`, `src/Clutch.API/Api/ProblemDetails/`).
- The entry does not change transactions, the account's balance figures or any calculation; it is recorded and listed only.
- On screens too narrow for the lists side by side, they stack in reading order (transactions, then available balances); the date, amount and Save wrap onto further lines when the box is too narrow for one.
- The description and the available balance are saved by separate requests: if one is rejected the other still saves, and each failure shows on its own fields.
