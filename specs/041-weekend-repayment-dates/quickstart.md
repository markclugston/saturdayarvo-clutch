# Quickstart: Validation Commands

From the repository root.

```powershell
dotnet build saturdayarvo-clutch.slnx -v q -clp:ErrorsOnly
```

```powershell
dotnet test tests/Clutch.API.Tests --no-build -v q --logger "console;verbosity=minimal" --filter "FullyQualifiedName~Unit.Mortgages"
```

```powershell
dotnet list saturdayarvo-clutch.slnx package --vulnerable --include-transitive
```

From `src/clutch-web`:

```powershell
npm run lint
```

```powershell
npx vitest run src/features/mortgages
```

```powershell
npm run build
```

```powershell
npx playwright test --config playwright.style-guide.config.ts -g "mortgage" --reporter=line
```

## Expected outcomes

- Spec Story 1 scenarios and SC-001 to SC-003: period 36 of a monthly mortgage disbursed 29 Nov 2023 is 30 Nov 2026; period 37 is 29 Dec 2026; no row of any frequency is a Saturday or Sunday; weekday rows are unchanged.
- Spec Story 1 scenario 2 and SC-004: with the latest transaction on 30 Nov 2026, period 36's Actual Balance is that balance in both the table and the Burndown chart, and period 37 has none.
- Spec FR-007: a rate change dated 31 Jan 2050 is accepted for a final calculated date of Saturday 29 Jan 2050, and 1 Feb 2050 is refused with `contracts/repayment-date.md`'s message, in both the loan form and the server.
