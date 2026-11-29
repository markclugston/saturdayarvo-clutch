# Quickstart: Validate Whole-Number Fields

Shapes: [contracts/ui.md](contracts/ui.md). Behaviour: [spec.md](spec.md).

## Server (repository root; Docker required for SQL Server tests)

```powershell
dotnet build
```

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~ImportLimitSettingsTests"
```

Expected: each row of the server errors table in the contract returns `400` with an `errors` entry for that field only, nothing is saved, and a valid update still returns `200`.

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~NavigationPreferenceTests|FullyQualifiedName~LoanPayoffTimelinePreferenceTests"
```

Expected: undecodable names and text values return the contract's preference `400`, record `invalid` and save nothing; each rejected view save names its failing fields.

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~AvailableBalanceTests"
```

Expected: an undecodable balance date returns `400` naming `balanceDate`, and nothing is saved.

## Frontend (run from `src/clutch-web`)

```powershell
npm run lint
```

```powershell
npm run typecheck
```

```powershell
npm test -- FormattedNumberField ImportLimitsPage LoanDetailsForm
```

Expected: `formatWholeNumber` cases from the contract pass; Import Limits shows grouped values, plain digits on focus, strips pasted `$12,500` to `12500`, reports empty, zero and over-maximum values on the field, and shows server field errors; Duration strips `1,300 weeks` to `1300`, shows `1,300` on blur and saves 1300.

```powershell
npm run test:e2e:integration -- admin-import-limits
```

Needs Docker. Expected: a changed limit saves and shows grouped after save, and the heading's left edge matches the Your Accounts screen.

```powershell
npm run test:e2e:style-guide -- -g "import-limits"
```

Expected: axe passes in both themes; screenshots show the heading's left edge matching the Your Accounts screen at desktop and narrow widths (SC-004).

```powershell
npm run test:e2e
```

Expected: full suite green.

```powershell
dotnet test
```

Expected: full .NET suite green.
