# Quickstart: Close Validation Gaps

Prerequisites: .NET 10 SDK, Node (per `src/clutch-web/package.json`), Docker (SQL Server integration tests).

```powershell
dotnet build saturdayarvo-clutch.slnx
```

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~AccountDescription|FullyQualifiedName~Registration|FullyQualifiedName~JsonBody|FullyQualifiedName~WrongType|FullyQualifiedName~ImportFileSizeLimit"
```

```powershell
dotnet test tests/Clutch.API.Tests
```

```powershell
cd src/clutch-web; npm run lint; npm run typecheck; npm run test
```

```powershell
cd src/clutch-web; npm run test:all
```

Expected:
- Every acceptance scenario in `spec.md` User Stories 1–5 passes.
- Responses match `contracts/validation-errors.md`.
- Browser component tests show each rule's error on its field, with no request sent.
- The parity tests pass the same samples through both identifier and password rules.
- All suites and frontend gates stay green.
