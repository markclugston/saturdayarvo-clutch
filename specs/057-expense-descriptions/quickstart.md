# Quickstart: Validate Expense Descriptions

Commands from `src/clutch-web/package.json` and the solution at the repository root. Integration tests need Docker (SQL Server fixture, `.specify/docs/code-index.md`).

## Server

```powershell
dotnet build
```

```powershell
dotnet test --filter "FullyQualifiedName~Assets|FullyQualifiedName~DeleteAccount|FullyQualifiedName~Parity|FullyQualifiedName~Migration"
```

Expect:
- PUT with 2 expense accounts of 2 descriptions each, then acquire an edit: `EditLease.asset.expenseAccounts` returns each entry's own descriptions in entry order (SC-002).
- The same description under two expense accounts, and under an income and an expense account, saves.
- 6 descriptions on an expense entry, a blank, a 101-character, a card-number or a case-insensitive repeat description → 400 naming the `expenseAccounts[i].descriptions…` key with the income message; edit stays active (SC-003).
- Wrong JSON types under `expenseAccounts[i].descriptions` are named.
- The worst-case body (5 × 5 × 100 characters on both sides) is accepted.
- Deleting an account linked as an expense removes the entry and its descriptions, keeps other entries in order.
- `AssetUpdate` audit lists added and removed expense descriptions per account (`data-model.md`).
- Migration up creates the empty table on a database with existing expense entries; down drops it.

## Browser

```powershell
cd src/clutch-web; npm run lint; npm run typecheck; npm test
```

Expect: parity samples (with expense description cases), `assetCashFlowRules`, `assetDraft`, `CashFlowRules` and `AssetPage` tests pass, including the same action run on an income and an expense entry giving the same outcome.

```powershell
cd src/clutch-web; npm run test:e2e
```

Expect scenarios:
1. Two expense accounts, a different description on each; Save, reopen → each shows its own (US1).
2. Sixth description on an expense entry → "Add up to 5 descriptions per account", not added.
3. Remove a description, Save, reopen → gone; remove the entry, Save, reopen → entry and descriptions gone.
4. Change an expense entry's account → its descriptions stay.
5. Change descriptions, Cancel, reopen → unchanged.
6. With an expense account selected, the note shows the FR-009 text.
7. Narrow viewport and keyboard → every expense tag field, chip remove and tooltip reachable.

```powershell
cd src/clutch-web; npm run test:e2e:style-guide
```

Expect: axe, focus and both-theme states pass for the Cash Flow Rules card with expense descriptions.
