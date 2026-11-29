# Quickstart: Editable CSV File Configurations

Run each block from the repository root. SQL Server integration and live-backend browser tests need Docker.

```powershell
dotnet build saturdayarvo-clutch.slnx
```

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~Imports|FullyQualifiedName~Persistence"
```

Expect: the review-creation transitions in [data-model.md](data-model.md) pass, including rollback when the lease is taken, version conflicts and rename uniqueness; the migration test shows every configuration, account selection and review reference kept under the new names with `Version` 1, and `Down` restoring the old names (SC-006); SC-004 holds against [contracts/csv-file-configurations-api.md](contracts/csv-file-configurations-api.md).

```powershell
git grep -n -i -E "import ?setting|import-setting" -- src tests docs ":!**/Migrations/**" ":!tests/Clutch.API.Tests/Integration/Persistence/*MigrationTests.cs"
```

Expect: no output (SC-006). Migrations before `EditableCsvFileConfigurations`, and the migration tests that seed or check their schema, keep their historical names.

```powershell
cd src/clutch-web; npm run lint; npm run typecheck; npm test
```

Expect: component tests cover labels, enablement, button labels and change detection in [contracts/csv-file-configurations-ui.md](contracts/csv-file-configurations-ui.md) (SC-003, SC-005).

```powershell
cd src/clutch-web; npm run test:e2e:integration -- csv-file-configurations.spec.ts
```

Expect: spec user stories 1–4 pass against the real API, covering SC-001 to SC-005.

```powershell
cd src/clutch-web; npm run test:e2e:style-guide
```

Expect: the disabled, filled, changed and field-error panel states and the delete dialog pass axe, focus and screenshot checks in both themes.
