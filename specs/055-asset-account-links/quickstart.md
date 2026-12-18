# Quickstart: Validate Asset Account Links

Commands from `src/clutch-web/package.json` and the solution at the repository root. Integration tests need Docker (SQL Server fixture, `.specify/docs/code-index.md`).

## Server

```powershell
dotnet build
```

```powershell
dotnet test --filter "FullyQualifiedName~Assets|FullyQualifiedName~DeleteAccount|FullyQualifiedName~Parity"
```

Expect:
- PUT with both accounts and four descriptions, then acquire an edit: `EditLease.asset` returns them in order (SC-002).
- Another user's or an unknown account id → 400 naming `incomeAccountId` / `expenseAccountId`; edit stays active.
- 21 descriptions, a 101-character one, `Card 4111 1111 1111 1111`, or `Rent` after `rent` → 400 naming the field (`contracts/assets-api.md`).
- Deleting a linked account clears the link, keeps the asset and its descriptions, and its `AccountDelete` audit names the asset (FR-010, SC-004).
- `AssetUpdate` audit lists account and description changes (FR-009).
- Migration applies and rolls back on the fixture.

## Browser

```powershell
cd src/clutch-web; npm run lint; npm run typecheck; npm test
```

Expect: `assetCashFlowRules` and parity samples, `CashFlowRules` and `AssetPage` component tests (US1, US2 scenarios and the states in `contracts/cash-flow-rules-ui.md`) pass.

```powershell
cd src/clutch-web; npm run test:e2e
```

Expect scenarios:
1. Edit Asset shows Cash Flow Rules between the details card and Valuations; options are `Name (CUR)` in alphabetical order.
2. Add descriptions with Enter, remove one, choose both accounts, Save, reopen → same values.
3. Change rules, Cancel, reopen → stored rules unchanged.
4. Select "None" for a linked expense account, Save → link removed; note hidden.
5. Narrow viewport → panels stack.

```powershell
cd src/clutch-web; npm run test:e2e:style-guide
```

Expect: axe, focus and both-theme states pass for the Cash Flow Rules card.
