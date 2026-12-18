# Feature Specification: Delete Account

**Feature Branch**: `044-delete-account`

**Created**: 2026-12-03

**Status**: Draft

**Input**: User description: "on the account details screen.  provide the ability to delete the account.  make it a red trash can button with the words "Delete Account" on the far right in line with the save button.  It must have a confirmation notifying you that it will delete all transactions and is unreversible.  If this account is linked to a mortgage, clear the link on the mortgage."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Delete an Account (Priority: P1)

On Account Details, the owner chooses Delete Account, reads the warning, confirms, and is returned to the accounts list without that account.

**Why this priority**: It is the feature.

**Independent Test**: Delete an account that has transactions and available balances, then check that it and its data are gone.

**Acceptance Scenarios**:

1. **Given** Account Details, **When** the screen is shown, **Then** a red button with a trash can icon and the words "Delete Account" is at the far right, in line with Save.
2. **Given** Account Details, **When** Delete Account is chosen, **Then** a confirmation says that the account and all of its transactions will be deleted and that this cannot be undone, and nothing is deleted yet.
3. **Given** the confirmation, **When** it is cancelled or dismissed, **Then** nothing changes and focus returns to Delete Account.
4. **Given** the confirmation, **When** deletion is confirmed, **Then** the account and its data are permanently deleted and the accounts list is shown without it.

---

### User Story 2 - Unlink Mortgages (Priority: P2)

A mortgage linked to the deleted account stays, with its account link cleared.

**Why this priority**: Without it, deleting an account would damage or be blocked by mortgage records.

**Independent Test**: Delete an account linked to a mortgage, then open the mortgage.

**Acceptance Scenarios**:

1. **Given** a mortgage linked to the account, **When** the account is deleted, **Then** the mortgage has no linked account and its other details are unchanged.
2. **Given** several mortgages linked to the account, **When** it is deleted, **Then** every one of their links is cleared.

### Edge Cases

- Account with no transactions or mortgage link → same button, same confirmation, deletes normally.
- Unsaved description or available balance entries → discarded when deletion is confirmed.
- Import review open but not being processed → discarded with the account.
- Import being processed → deletion is refused with a message saying why; nothing changes.
- Account already deleted, or not owned by the user → reported as not found; nothing changes.
- Deletion fails → nothing is deleted or unlinked, and the failure is shown with the account still available.
- Narrow screen where the line wraps → Delete Account stays right aligned and fully usable.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Account Details MUST show a destructive (red) button with a trash can icon and the text "Delete Account", at the far right of the line that holds Save.
- **FR-002**: System MUST require confirmation before deleting, stating that all of the account's transactions will be deleted and that the action cannot be undone.
- **FR-003**: Cancelling or dismissing the confirmation MUST change nothing.
- **FR-004**: On confirmation, System MUST permanently delete the account together with its transactions, available balances and import reviews.
- **FR-005**: System MUST clear the account link on every mortgage linked to the account and keep those mortgages.
- **FR-006**: Deletion and unlinking MUST succeed or fail as one operation.
- **FR-007**: Only the account's owner MUST be able to delete it.
- **FR-008**: System MUST refuse to delete an account while one of its imports is being processed.
- **FR-009**: After deletion, System MUST show the accounts list, and the account MUST no longer appear anywhere it could be viewed or chosen.
- **FR-010**: System MUST show progress while deleting, prevent a second submission, and show any failure.
- **FR-011**: System MUST record an audit entry for the deletion.

### Key Entities *(include if feature involves data)*

- **Account**: The record being deleted; owns transactions, available balances and import reviews.
- **Mortgage**: May link to one account; survives deletion with the link cleared.
- **Audit entry**: Record of the deletion; existing entries are kept unchanged.

### Constitution Scope

- [x] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [x] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: A user can delete an account from Account Details in two actions (Delete Account, then confirm).
- **SC-002**: No account is ever deleted without confirmation.
- **SC-003**: After deletion, none of the account's transactions, available balances or import reviews remain, and no mortgage refers to it.
- **SC-004**: A failed or refused deletion leaves all data exactly as it was.

## Out Of Scope

- None

## Assumptions

- Ownership, authentication, request protection, error format, audit storage, telemetry and data fetching follow the existing behaviour (see `.specify/docs/code-index.md`).
- The confirmation is the existing shared delete confirmation.
- Deletion is permanent: no archive or restore.
- Deleting available balances and import reviews is implied by deleting the account, as they have no meaning without it.
- CSV file configurations and existing audit entries are not deleted.
- Refusing deletion during import processing (FR-008) protects the one-operation rule; the description was silent.
