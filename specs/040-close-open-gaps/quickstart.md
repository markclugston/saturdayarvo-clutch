# Quickstart: Validation Commands

From the repository root. Docker must be running.

```powershell
dotnet build saturdayarvo-clutch.slnx -v q -clp:ErrorsOnly
```

```powershell
dotnet test tests/Clutch.API.Tests --no-build -v q --logger "console;verbosity=minimal" --filter "FullyQualifiedName~Imports|FullyQualifiedName~Categories|FullyQualifiedName~Security|FullyQualifiedName~Mortgages|FullyQualifiedName~Assets|FullyQualifiedName~Accounts|FullyQualifiedName~Persistence|FullyQualifiedName~Unit.Shared|FullyQualifiedName~Preferences|FullyQualifiedName~Admin|FullyQualifiedName~Transaction|FullyQualifiedName~QueryValueTests"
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
npx playwright test accounts-validation startup error-boundary --reporter=line
```

```powershell
npx playwright test --config playwright.style-guide.config.ts -g "sign-in|sign-up|import|categories|mortgage" --reporter=line
```

```powershell
npx playwright test --config playwright.integration.config.ts accounts-import active-import categories-groups csv-file-configurations accounts-transaction-delete mortgages asset-edit-lease --reporter=line
```

Expected: every command passes with no findings.
