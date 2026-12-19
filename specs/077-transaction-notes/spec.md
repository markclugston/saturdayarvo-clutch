# Feature Specification: Transaction Notes

**Feature Branch**: `077-transaction-notes`

**Created**: 2026-12-19

**Status**: Draft

**Input**: User description: "Add the ability to put a note on a transaction in the budget screen. this can be used to explain what a description might mean.  e.g. "SHRI DURGA ENTERPR ALTONA NORTH" is the Liberty Service Station where we sometimes get end of week treats.  this note is to be visible and editable on every transaction that matches by stage 1 and 2 of the classification process."

## Clarifications

### Session 2026-12-19

- Q: What does "matches by stage 1 and 2" mean? → A: Transactions that share the same exact description or have the same merchant (the same merchant key only, not merchant families) (FR-002, FR-004).
- Q: Should a note always cover every location of a merchant? → A: No. When creating a note the user chooses whether it covers this exact description, location included, or every transaction of the merchant. "SHRI DURGA ENTERPR ALTONA NORTH" is where the treats are bought, not other Liberty locations (FR-002, FR-003).
- Q: Should removing a This Merchant note ask for confirmation, since it disappears from every transaction of that merchant? → A: No confirmation for any note; the coverage shown when the note is opened is the warning (FR-005, FR-007).
- Q: How should a note appear on a transaction row? → A: At the bottom of the row's description cell, under the bank account name, in italics; each note on its own line, cut short with "…" when too long; the full text shows when the note is opened for editing (FR-005).
- Q: Should a row show what a note covers? → A: No, only the note text; the user, from their own testing (2026-12-19) (FR-005).
- Q: What shows in the text box when editing from the row? → A: The note already there; the user, from their own testing (2026-12-19) (FR-005b).
- Q: What is the note length limit? → A: 50 characters after leading and trailing spaces are removed (FR-007). Later raised to 500 by the user (2026-12-19).
- Q: What happens when a save meets a note of the same coverage added elsewhere, or a note removed elsewhere? → A: The save is refused with the same reload message; nothing is overwritten (FR-010).
- Q: Can a note be added to a transaction whose description key is empty (blank, or only characters the key rules strip)? → A: Yes, but it covers only that one transaction (coverage This Transaction), so unrelated empty-key transactions never share it (FR-002a).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Explain A Description With A Note (Priority: P1)

On the Budget screen the user adds a note to a transaction to record what its description means, choosing whether it covers only this exact description (its location included) or every transaction of the same merchant; the note then shows, and can be edited, on every transaction it covers.

**Why this priority**: It is the whole of the request.

**Independent Test**: Add a This Description note to "SHRI DURGA ENTERPR ALTONA NORTH" and a This Merchant note to "BUNNINGS HOPPERS CROSSING"; confirm the first shows only on that exact description and the second on every Bunnings transaction.

**Acceptance Scenarios**:

1. **Given** "SHRI DURGA ENTERPR ALTONA NORTH" with no note, **When** the user adds "Liberty Seaholme – end of week treats" covering This Description and saves, **Then** the note shows on every transaction with that exact description.
2. **Given** that note, **When** the Budget screen lists "SHRI DURGA ENTERPR LAVERTON" (same merchant, other location), **Then** the note does not show on it.
3. **Given** "BUNNINGS HOPPERS CROSSING" with no note, **When** the user adds a note covering This Merchant and saves, **Then** it shows on "BUNNINGS ALTONA" and every other transaction with merchant key "BUNNINGS".
4. **Given** a note, **When** the user edits its text on any transaction it covers and saves, **Then** the changed text shows on every transaction it covers.
5. **Given** a note, **When** the user clears its text and saves, **Then** the note is removed from every transaction it covered.
6. **Given** a transaction whose description has no merchant (empty or generic merchant key, 074 FR-020), **When** the user adds a note, **Then** only This Description is offered.
7. **Given** a transaction with both a This Merchant note and a This Description note, **When** the Budget screen lists it, **Then** both show, the This Description note first, each as its text alone.
8. **Given** notes on "TRANSFER TO JOHN SMITH" and "TRANSFER TO JOHN CITIZEN", **When** the Budget screen lists them, **Then** each shows only its own payee's note.
9. **Given** two transactions whose descriptions both give an empty description key, **When** the user adds a note to one, **Then** only This Transaction is offered, and the note shows on that transaction alone.

### Edge Cases

- Note text longer than the limit → the note is not saved and the field shows why; text of only spaces counts as clearing.
- Clearing a note's text and saving removes it at once, with no confirmation, from every transaction it covers, This Merchant notes included.
- The transaction already has a note for the chosen coverage → the user edits that note instead of adding a second.
- The same note was changed or removed elsewhere since it was loaded, or a note of the same coverage for the same key was added elsewhere → the save is refused with a message to reload, and nothing is overwritten.
- A new import brings a transaction a note covers → the note shows on it.
- Every transaction a This Description or This Merchant note covers is deleted → the note is kept and shows again if a covered transaction returns. A This Transaction note is deleted with its transaction.
- The merchant normalisation rules change version (074 FR-023) so a transaction's merchant key changes → it shows the This Merchant note of its new key, if any; This Description notes are unaffected.
- Allocating, reallocating or automatically categorising a transaction → its notes are unchanged; notes never affect categorisation.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The Budget screen MUST let the user add, edit and remove notes on any transaction it lists.
- **FR-002**: When adding a note the user MUST choose what it covers: This Description (every transaction with the same description key, 074 FR-010, so the location is included) or This Merchant (every transaction with the same merchant key, 074 FR-020, at any location). This Description MUST be the initial choice.
- **FR-002a**: For a transaction whose description key is empty, the only coverage offered MUST be This Transaction, which covers that one transaction alone. This Transaction MUST NOT be offered for any other transaction.
- **FR-003**: This Merchant MUST NOT be offered for a transaction with no merchant (empty or generic merchant key).
- **FR-004**: A note MUST never show through merchant families (074 FR-024): a This Merchant note on "MCDONALDS" does not show on "MCDONALDS GATE".
- **FR-005**: A transaction MUST have at most one note of each coverage, and MUST show every note covering it, the This Description (or This Transaction) note first. The row shows each note's text alone; what it covers shows when the note is opened.
- **FR-005a**: Notes MUST show at the bottom of the transaction row's description cell, under the bank account name, in italics, one line per note, cut short with "…" when longer than the line; the full text MUST show when the note is opened for editing.
- **FR-005b**: Opening a transaction's notes MUST show an existing note's text for editing, from the row's button as well as from the note line. Each other coverage offered MUST be selectable there, showing its own note or an empty box to add one.
- **FR-006**: Editing a note MUST change its text only; its coverage is fixed once created. To change coverage the user removes the note and adds a new one.
- **FR-007**: Note text MUST be 1 to 500 characters after leading and trailing spaces are removed; saving empty text MUST remove the note.
- **FR-008**: The coverage choice and note text MUST be validated in the Budget screen, with errors shown at the field, and again on the server, which names the failing field and why (SEC-004).
- **FR-009**: A user MUST only read and change their own notes.
- **FR-010**: A save MUST be refused, with a message to reload, when the note changed or was removed since the user loaded it, or when adding a note whose coverage and key already have a note.
- **FR-011**: Notes MUST NOT affect categorisation, allocation or any other Budget screen behaviour.

### Key Entities *(include if feature involves data)*

- **Transaction note**: a user's free-text explanation; owner, coverage (description, merchant or transaction), key value (description key, merchant key, or the transaction's identity), text, version.

### Constitution Scope

Tick each that applies, so plan can pick requirement IDs without rereading the spec:

- [x] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [x] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [x] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: After a note is saved, 100% of listed transactions it covers show it, and 0% of others do.
- **SC-002**: A user can add or change a note on the Budget screen without leaving it, with visible feedback within 500ms of saving.
- **SC-003**: A user can tell what an unfamiliar description refers to, and whether that applies at every location, from its notes, the latter by opening the note.

## Out Of Scope

- None

## Assumptions

- Keys are those the categorisation engine computes today (`src/Clutch.API/Domain/Categorisation/DescriptionKey.cs`, `MerchantKey.cs`); this feature adds no new matching rules.
- Notes are shared by key regardless of transaction direction; the Budget screen lists outgoing transactions only.
- Notes show only on the Budget screen; other screens are unchanged.
- Note text is not sent to telemetry or logs (SEC-003).
- Concurrent edits use the settled version check (`src/Clutch.API/Application/Mortgages/MortgageService.cs`); no edit leases.
- Ownership, error format and validation follow the settled patterns in `.specify/docs/code-index.md`. No audit entry is specified; note changes follow the existing audit practice and add no audit mechanism.
- A note saved in one tab shows in another open Budget screen when it next loads its transactions; no live push is added.

## Affected Code

- `src/Clutch.API/Domain/Categorisation/`: description key and merchant key rules a note's key reuses.
- `src/Clutch.API/Domain/Budget/`: new transaction note domain model and its validation.
- `src/Clutch.API/Application/Budget/`: note save and remove use cases; budget review adds the notes covering each transaction.
- `src/Clutch.API/Api/Endpoints/BudgetReviewEndpoints.cs`: endpoints to save and remove a note; review response carries notes.
- `src/Clutch.API/Api/Endpoints/JsonBody.cs`: reading the note request body field by field.
- `src/Clutch.API/Api/Endpoints/RequestBodyLimit.cs`: body size limit for the note endpoints.
- `src/Clutch.API/Api/ProblemDetails/`: validation error responses naming the note fields.
- `src/Clutch.API/Application/Mortgages/MortgageService.cs`: version check pattern for concurrent edits.
- `src/Clutch.API/Infrastructure/Persistence/`: note table, configuration and migration.
- `src/Clutch.API/Domain/Transactions/Transaction.cs`: transaction description the keys are computed from.
- `src/clutch-web/src/features/budget/`: note display, coverage choice and editing on transaction rows of the Budget page.
- `src/clutch-web/src/lib/api/`: response schemas and client calls for notes.
- `src/clutch-web/src/components/ui/`: existing primitives for the note field, coverage choice and dialog.
- `tests/Clutch.API.Tests/Unit/`: unit test pattern for note validation and coverage.
- `tests/Clutch.API.Tests/Integration/Accounts/SqlServerFixture.cs`: provider-backed tests for note storage.
- `scripts/affected-tests.json`: coverage map entries for any new area.
- `src/Clutch.API/Infrastructure/DependencyInjection.cs`: registering the note service.
- `src/clutch-web/src/test/` and `tests/Clutch.API.Tests/ParitySamples.cs`: shared samples holding the note text rule in step.
- `src/clutch-web/e2e/budget-review.spec.ts`: browser tests for notes on the Budget page.
