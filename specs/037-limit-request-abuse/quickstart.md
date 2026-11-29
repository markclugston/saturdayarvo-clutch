# Quickstart: Limit Request Abuse

Prerequisites: .NET 10 SDK, Docker (SQL Server integration tests).

```powershell
dotnet build Clutch.slnx
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~Integration.Security|FullyQualifiedName~ImportUploadAdmission"
dotnet test tests/Clutch.API.Tests
```

Expected: every scenario in `spec.md` User Stories 1–3 passes; refusals match `contracts/refusals.md`; the full suite stays green.
