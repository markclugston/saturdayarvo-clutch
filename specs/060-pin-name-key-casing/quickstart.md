# Quickstart: Pin Name Key Casing

## Server

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~Clutch.API.Tests.Unit.Shared.NameKeyTests"
```

Expected: all pass on Windows. On Linux the same tests run in CI (`.github/workflows/ci.yml`, API Tests) and pass (SC-001, SC-004).

## Browser

```powershell
npx --prefix src/clutch-web vitest run src/lib/nameKey.test.ts --root src/clutch-web
```

Expected: all pass (SC-002).
