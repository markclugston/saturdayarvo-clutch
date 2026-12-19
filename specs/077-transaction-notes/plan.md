# Implementation Plan: Transaction Notes

**Branch**: `077-transaction-notes` | **Date**: 2026-12-19 | **Spec**: [spec.md](spec.md)

## Summary

A new owner-scoped `TransactionNote` table holds one note per owner, coverage and key, matched against the `DescriptionKey` and `MerchantKey` columns `Transaction` already stores, so no key rules are added or copied to the browser. The Budget transactions response gains each row's notes and the coverages it may add; two endpoints add a note and edit or remove one with the settled version check. `BudgetTransactionsCard` shows notes in italics under the account name and opens a note dialog to add, edit or clear them.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**:

- Schema: table `TransactionNotes` and its migration ([data-model.md](data-model.md)).
- Endpoints: `POST /api/budget-review/notes`, `PUT /api/budget-review/notes/{noteId}`; `GET /api/budget-review/transactions` items gain `notes` and `noteCoverages` ([contracts/transaction-notes-api.md](contracts/transaction-notes-api.md)).
- Keys: the server reads the transaction's stored `DescriptionKey` / `MerchantKey` (`src/Clutch.API/Domain/Transactions/Transaction.cs`); the client never sends a key. The stored merchant key follows the current rules version (074 FR-023), so the spec's rules-change edge case needs no extra work.
- Coverage offered is computed on the server per row (`noteCoverages`), per the data-model.md "Coverage offered" table (FR-002, FR-002a, FR-003).
- Text rule (FR-007) in a domain validator with a browser twin, held together by a new `src/clutch-web/src/test/transactionNoteSamples.json` read through `tests/Clutch.API.Tests/ParitySamples.cs`.
- Metric: one counter in `BudgetReviewMetrics.cs`, split by outcome (added, edited, removed, conflict), with a description.
- UI: note lines and dialog in the Budget transactions list; a radio group primitive from `@base-ui/react` (already a dependency, as `checkbox.tsx` and `dialog.tsx` use) for the coverage choice ([contracts/transaction-notes-ui.md](contracts/transaction-notes-ui.md)).
- Coverage map: the new files fall under the existing `budget` area of `scripts/affected-tests.json`; add the new primitive's path if its area does not already include `components/ui/`.

**Performance Goals**: Constitution defaults. Notes for a listed month are loaded in one extra query per transactions request, filtered by the owner and the listed rows' keys.

**Constraints**: Note text never logged or sent to telemetry (SEC-003); notes never read by categorisation or allocation code (FR-011).

**Scale/Scope**: One table, two endpoints, one response change, one list card, one dialog, one primitive.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Note rules live in `Domain/Budget/`, use cases in `Application/Budget/`, UI in clutch-web; no feature beyond the spec. | Review | Pass |
| DOT-001 | Yes | New code in the existing .NET 10 project. | Build, tests | Pass |
| DOT-002 | Yes | EF Core only; unique index enforces one note per coverage and key; provider-backed tests cover the index, the transaction cascade and the version check. | Independent query review, provider-backed integration tests | Pass |
| ENG-001 | Yes | Test tasks precede each code task: domain validator and coverage unit tests, service and endpoint tests, SQL Server tests, component and browser tests, parity samples. | Test tasks, `node scripts/affected-tests.mjs --run` | Pass |
| OPS-001 | Yes | Migration adds one table only; rollback is the generated `Down` (drop table), no backfill. Existing structured logging, no note text logged. | Migration review | Pass |
| SEC-001 | Yes | Endpoints in the authorised `/api/budget-review` group with the small body limit; every query filters by the caller's owner ID (FR-009); a note or transaction of another user is 404. | Independent security review | Pass |
| SEC-003 | Yes | Transaction descriptions and notes are financial data: not logged, not in metrics tags, not in error details. | Security review | Pass |
| SEC-004 | Yes | Coverage and text validated in the dialog and on the server; server 400s name `coverage`, `text`, `transactionId`, `version`; parity samples hold the text rule identical. | Validation tests in UI and server, security review | Pass |
| WEB-001 | Yes | Built from existing primitives plus a `@base-ui/react` radio group; Title Case labels; keyboard and screen reader access to note lines and dialog. | Frontend gates, UI compliance checklist | Pass |
| Perf & Observability | Yes | Save shows the dialog's pending state at once and the updated row on success (SC-002); note counter with description, checked by `MetricDescriptionTests.cs`. | 500 ms feedback, OpenTelemetry metrics | Pass |

N/A: AUD-001 (spec adds no audit records), SEC-002 (no secrets).

Style guide sections: §4 and §5 (dialog, field, radio choice, buttons), §6 (tokens for note text), §7, §8 and §9 (italic secondary text, Title Case, focus, contrast), §12 (rows of the Budget transactions list). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

List: the Budget transactions list keeps the §12 standard. Notes are added as text lines inside the existing description cell and the note control as a row action (with the standard screen-reader-only Actions column), with no change to visible headers, line styles, scrolling or the list's other controls. No deviation is planned; if implementation finds one is needed, the user approves it before it is built.

## Project Structure

### Documentation (this feature)

```text
specs/077-transaction-notes/
├── plan.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── transaction-notes-api.md
│   └── transaction-notes-ui.md
└── tasks.md             # /speckit-tasks output
```

### Source Code (files this feature touches)

```text
src/Clutch.API/Domain/Budget/TransactionNote.cs                  # new: entity, coverage enum, edit with version
src/Clutch.API/Domain/Budget/TransactionNoteValidator.cs         # new: FR-007 text rule
src/Clutch.API/Application/Budget/TransactionNoteService.cs      # new: add, edit, remove; coverage offered; owner checks
src/Clutch.API/Application/Budget/BudgetReviewService.cs         # notes and noteCoverages on each item
src/Clutch.API/Application/Budget/BudgetReviewMetrics.cs         # note save counter
src/Clutch.API/Api/Endpoints/BudgetReviewEndpoints.cs            # POST and PUT notes
src/Clutch.API/Infrastructure/DependencyInjection.cs             # register TransactionNoteService beside CategoryBudgetService
src/Clutch.API/Infrastructure/Persistence/AppDbContext.cs        # DbSet and configuration
src/Clutch.API/Infrastructure/Persistence/Migrations/*_TransactionNotes.cs   # new migration
src/clutch-web/src/lib/api/schemas.ts                            # note schemas; BudgetTransactionSchema fields
src/clutch-web/src/components/ui/radio-group.tsx                 # new primitive, with radio-group.test.tsx
src/clutch-web/src/features/budget/api.ts                        # addNote, saveNote
src/clutch-web/src/features/budget/transactionNoteValidation.ts  # new: browser twin of the text rule
src/clutch-web/src/features/budget/TransactionNoteDialog.tsx     # new: add, edit, clear
src/clutch-web/src/features/budget/BudgetTransactionsCard.tsx    # note lines and row action
src/clutch-web/src/test/transactionNoteSamples.json              # new parity samples
src/clutch-web/e2e/budget-review.spec.ts                         # note scenarios (mocked API)
tests/Clutch.API.Tests/Unit/Budget/                              # validator, coverage offered, parity samples
tests/Clutch.API.Tests/Integration/Budget/                       # endpoints, owner isolation, SQL Server: unique index, cascade, version check
scripts/affected-tests.json                                      # map entries if needed
```

**Structure Decision**: Existing layout, following sibling files (`CategoryBudget` and `CategoryBudgetService` for an owner-scoped budget entity and its use cases; `MortgageService.cs` for the version check and 409).

## Complexity Tracking

None.
