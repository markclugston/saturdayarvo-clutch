# Quickstart: Balance Sheet Row Links validation

Run from the repository root. Run only the tests named here, not the whole suite.

## Server

```powershell
dotnet build saturdayarvo-clutch.slnx
```

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~BalanceSheet"
```

Expect pass. Covers: asset lines carry their asset id, liability lines their account id, Savings `null` ([data-model.md](data-model.md)); `id` present in the JSON ([contracts/balance-sheet-api.md](contracts/balance-sheet-api.md)); order, totals and logs unchanged; another user's ids never appear. The SqlServer-trait tests need Docker running.

## Browser (from `src/clutch-web`)

```powershell
npm run lint; npm run typecheck
```

```powershell
npx vitest run src/features/balance-sheet src/App
```

```powershell
npx playwright test e2e/balance-sheet.spec.ts
```

```powershell
npm run test:e2e:style-guide
```

Expect pass. Covers ([contracts/balance-sheet-ui.md](contracts/balance-sheet-ui.md)): clicking an asset row opens its edit screen at `/assets/{id}` with Assets current, and Back returns to the Balance Sheet (research R1); clicking a liability row opens the account with Accounts current; Enter on the row's button does the same, once; Savings and Other have no button, pointer or tint; lines in a second currency behave the same; axe in both themes.
