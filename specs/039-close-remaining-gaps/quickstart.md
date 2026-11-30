# Quickstart: Validation Commands

From the repository root. Docker must be running for the SQL Server tests.

```powershell
dotnet build saturdayarvo-clutch.slnx -v q -clp:ErrorsOnly
```

```powershell
dotnet test tests/Clutch.API.Tests --no-build -v q --logger "console;verbosity=minimal" --filter "FullyQualifiedName~Imports|FullyQualifiedName~Categories|FullyQualifiedName~Security|FullyQualifiedName~Mortgages|FullyQualifiedName~Transaction|FullyQualifiedName~Accounts|FullyQualifiedName~Unit.Api|FullyQualifiedName~Persistence"
```

```powershell
dotnet list saturdayarvo-clutch.slnx package --vulnerable --include-transitive
```

From `src/clutch-web`:

```powershell
npm run lint
```

```powershell
npm test
```

```powershell
npm run build
```

```powershell
npm audit --omit=dev
```

```powershell
npx playwright test accounts-validation navigation startup --reporter=line
```

```powershell
npx playwright test --config playwright.style-guide.config.ts -g "sign-in|sign-up|import|categories" --reporter=line
```

```powershell
npx playwright test --config playwright.integration.config.ts accounts-import active-import categories-groups csv-file-configurations accounts-transaction-delete mortgages --reporter=line
```

Expected: every command passes with no findings.
