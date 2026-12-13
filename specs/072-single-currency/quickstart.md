# Quickstart: Single Currency

Run from the repository root. Docker must be running for the SQL Server integration tests.

## 1. No currency left in code or UI text

```powershell
git grep -n -i -E "currencyCode|/api/currencies|CurrencyAmountFormatRegistry|MinorUnits|CurrencyMismatch" -- src ':!src/Clutch.API/Infrastructure/Persistence/Migrations'
```

Expected: no matches. Then:

```powershell
git grep -n -E "\b(AUD|CAD|EUR|GBP|HKD|INR|JPY|NZD|SGD|USD)\b" -- src/clutch-web/src ':!*.test.*' ':!src/clutch-web/src/test'
```

Expected: no matches.

## 2. Migration keeps every amount (SC-003)

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~SingleCurrencyMigrationTests"
```

Expected: pass — columns and checks dropped, rows, amounts and audit rows unchanged (`data-model.md`).

## 3. API contract (`contracts/api.md`)

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~Integration.Accounts|FullyQualifiedName~Integration.Assets|FullyQualifiedName~Integration.Dashboard|FullyQualifiedName~Integration.Imports|FullyQualifiedName~Integration.Mortgages|FullyQualifiedName~ImportContentParityTests"
```

Expected: pass, including: account and asset create without `currencyCode`; `GET /api/currencies` is 404; one set of dashboard and balance sheet figures across accounts formerly in two currencies; an asset's net position includes a linked account formerly in another currency; import refuses `123.45 USD` and `$123.45` with `InvalidAmount` naming row and field, and still accepts both decimal-separator formats; three decimals refused with `Enter at most 2 decimal places`.

## 4. Web (`contracts/ui.md`)

```powershell
npm --prefix src/clutch-web run typecheck
```

```powershell
npm --prefix src/clutch-web run lint
```

```powershell
npm --prefix src/clutch-web run test
```

```powershell
npm --prefix src/clutch-web run test:e2e
```

Expected: pass, including: no Currency select on the account and asset forms; a former USD balance of `1234.5` shows `$1,234.50`; a former JPY value `1500` shows `$1,500.00`; one Total row on Assets; one set of Cash At Bank cards and one Balance Sheet section; no currency code on any page.

## 5. Before commit

```powershell
node scripts/affected-tests.mjs --run
```

Expected: every step in the selector's plan passes.
