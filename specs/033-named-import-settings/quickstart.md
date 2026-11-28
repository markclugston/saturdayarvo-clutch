# Quickstart: Named Import Settings

Run each block from the repository root. SQL Server integration and live-backend browser tests need Docker.

```powershell
dotnet build saturdayarvo-clutch.slnx
```

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~Imports|FullyQualifiedName~Persistence"
```

Expect: SC-004 and SC-006 hold; the migration test shows old account settings gone, Bankwest present and accounts remembering nothing; confirm and delete cases in data-model.md pass.

```powershell
cd src/clutch-web; npm run lint; npm run typecheck; npm test
```

Expect: component tests cover the modes, validation and messages in contracts/import-settings-ui.md.

```powershell
cd src/clutch-web; npm run test:e2e:integration -- import-settings.spec.ts
```

Expect: spec user stories 1–4 pass against the real API, covering SC-001, SC-002, SC-003 and SC-005.

```powershell
cd src/clutch-web; npm run test:e2e:style-guide
```

Expect: saved setting, details, entry-error and delete dialog states pass axe, focus and screenshot checks in both themes.
