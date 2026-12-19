# Contract: Transaction Notes UI

Behaviour: [../spec.md](../spec.md) (FR-001–FR-008, FR-010). API: [transaction-notes-api.md](transaction-notes-api.md).

## Budget transactions list row (`BudgetTransactionsCard.tsx`)

Description cell, top to bottom, each line taking the column's full width (user, 2026-12-19):

1. Description (unchanged).
2. Account description (unchanged).
3. One line per note, in `notes` order: italic secondary text, truncated with "…" on one line; the note text alone, with no coverage marker (the dialog says what it covers). Each line is a button, accessible name `Edit Note: <text>`, opening the dialog for that note.

Row action, shown while `noteCoverages` is not empty: an icon button that opens the dialog on the row's first note (accessible name `Edit Note for <description>`, tooltip `Edit Note`), or, with no note, to add one (`Add Note to <description>`, tooltip `Add Note`). Placement and style follow the list standard's row actions (§12). Note lines follow the account line with the same spacing.

## Note dialog (`TransactionNoteDialog.tsx`)

| Mode | Title | Coverage | Text | Buttons |
|---|---|---|---|---|
| Add (chosen coverage has no note) | `Add Note` | Radio group of all `noteCoverages`; with no note on the row `This Description` is selected first when offered; shown as fixed text when only one choice | Empty | `Save`, `Cancel` |
| Edit (chosen coverage has a note) | `Edit Note` | The same radio group; choosing another coverage shows that coverage's note and never moves this one (FR-006) | Full current text | `Save`, `Cancel` |

- Text field: floating label `Note`, FR-007 limit, character count shown.
- Validation (shared rule `transactionNoteValidation.ts`, samples `src/clutch-web/src/test/transactionNoteSamples.json`): over the FR-007 limit → field error, no request. Blank on Add → field error `Enter a note.`; blank on Edit → saves as remove, no confirmation (FR-007, spec edge case).
- Server 400: each named field's message shown at that field.
- Server 409: dialog stays open with the message `This note was changed elsewhere; reload to see the latest`, nothing overwritten.
- Saving: `Save` shows pending state immediately; on success the dialog closes and the transactions list reloads so every covered row shows the change.
