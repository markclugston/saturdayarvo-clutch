# Quickstart: Validate Asset Multiple Accounts

Commands from `src/clutch-web/package.json` and the solution at the repository root. Integration tests need Docker (SQL Server fixture, `.specify/docs/code-index.md`).

## Server

```powershell
dotnet build
```

```powershell
dotnet test --filter "FullyQualifiedName~Assets|FullyQualifiedName~DeleteAccount|FullyQualifiedName~Parity|FullyQualifiedName~Migration"
```

Expect:
- PUT with 3 income accounts (2 descriptions each) and 2 expense accounts, then acquire an edit: `EditLease.asset` returns both lists and each entry's descriptions in entry order (SC-002).
- The same description under two income accounts saves; the same account in both lists saves.
- 6 entries in a list, 6 descriptions on one entry, an account twice in one list, an entry with no account, or another user's account → 400 naming the key in `contracts/assets-api.md`; edit stays active (SC-003, SC-004).
- Deleting an account linked in both lists removes those entries and the income entry's descriptions, keeps the other entries in order, and its `AccountDelete` audit names the asset.
- `AssetUpdate` audit lists account list and per-account description changes (`data-model.md`).
- Migration: an asset with an income account, 7 descriptions and an expense account becomes one income entry with the first 5 descriptions and one expense entry; descriptions with no income account are dropped; Down restores the first entries (research R2).

## Browser

```powershell
cd src/clutch-web; npm run lint; npm run typecheck; npm test
```

Expect: parity samples, `assetCashFlowRules`, `assetDraft`, `CashFlowRules` and `AssetPage` component tests for US1 and US2 and the states in `contracts/cash-flow-rules-ui.md` pass.

```powershell
cd src/clutch-web; npm run test:e2e
```

Expect scenarios:
1. Add a second income account; add a description to the first only; Save, reopen → each account shows its own descriptions.
2. Add income entries up to 5 → Add disabled with the limit note; sixth description on an entry → message, not added.
3. Remove an income entry, Save, reopen → entry and its descriptions gone.
4. Add three expense accounts, remove one, Save, reopen → two remain in order; note says "these accounts".
5. An account chosen in one income entry is not offered in another income entry, but is offered in Expenses.
6. Change entries, Cancel, reopen → stored rules unchanged.
7. Narrow viewport → panels stack; keyboard reaches every select, Remove and Add.

```powershell
cd src/clutch-web; npm run test:e2e:style-guide
```

Expect: axe, focus and both-theme states pass for the Cash Flow Rules card with several entries.
