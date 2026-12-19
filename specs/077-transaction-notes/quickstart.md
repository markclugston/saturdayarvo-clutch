# Quickstart: Transaction Notes

Behaviour under test: [spec.md](spec.md). Shapes: [data-model.md](data-model.md), [contracts/transaction-notes-api.md](contracts/transaction-notes-api.md), [contracts/transaction-notes-ui.md](contracts/transaction-notes-ui.md).

## Validate

From the repository root, after the last change (Docker running for the SQL Server tests):

```powershell
node scripts/affected-tests.mjs --run
```

It selects and runs the API and web builds, lint, the unit, .NET and browser tests below.

Focused runs while developing:

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~TransactionNote"
```

```powershell
cd src/clutch-web; npx vitest run src/features/budget src/components/ui/radio-group.test.tsx
```

```powershell
cd src/clutch-web; npx playwright test e2e/budget-review.spec.ts
```

## Expected

- Validator and parity tests: every sample in `transactionNoteSamples.json` gives the same result in .NET and the browser (FR-007).
- Coverage offered: empty description key → `Transaction` only; no merchant → `Description` only; otherwise `Description`, `Merchant` (spec scenarios 6 and 9).
- Endpoint tests: each 400 names its field; another user's transaction is 404 and note is 409; duplicate add and stale version are 409 with nothing changed (FR-008–FR-010).
- SQL Server tests: unique index refuses a second note of one coverage and key; deleting a transaction removes its `Transaction` note and keeps `Description` / `Merchant` notes.
- Budget review tests: notes show on exactly the rows they cover, `Description` first, never through merchant families or across transfer payees (spec scenarios 1–3, 7, 8; FR-004).
- Browser tests: add, edit and clear a note from a row; a 409 shows the reload message; the note line is italic under the account name and truncated.
