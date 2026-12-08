# Quickstart: Local Log And Trace Export

## Server

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~Telemetry"
```

Expected: all pass. Integration tests need Docker (SQL Server fixture). Covers log export with named values and trace ids (US1), one span per request with the `contracts/telemetry.md` attributes and metrics still exported (US2, FR-004), no cookie, token, query, body or exception message marker in any exported log or span on a failed request (SC-002), and requests succeeding with an unreachable destination (FR-007).

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~Preference|FullyQualifiedName~TransactionServiceDelete|FullyQualifiedName~ApiExceptionHandler"
```

Expected: all pass (FR-006).

```powershell
dotnet test tests/Clutch.API.Tests
```

Expected: all pass.

```powershell
dotnet list src/Clutch.API package --vulnerable --include-transitive
```

Expected: no vulnerable packages.

## Local Dashboard (Optional)

Launch the API from `.vscode/launch.json` (starts the dashboard), sign in and use the app, then open http://localhost:18888. Expected: Structured Logs and Traces show `Clutch.API` entries within 1 minute (SC-001).
