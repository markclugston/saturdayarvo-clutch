# Validation: Local Log And Trace Export

## FR-006 review (T015)

Every `Log*` call in `src/Clutch.API` was listed. Only three passed an exception object:
`NavigationPreferenceService`, `LoanPayoffTimelinePreferenceService` and `TransactionService`. All
three now log `RedactedException`, as does the unhandled-exception log in `ApiExceptionHandler`.
Every other call logs identifiers, counts, status codes or an exception type name.

## Dependency review (T025)

`dotnet list saturdayarvo-clutch.slnx package --vulnerable --include-transitive`: no vulnerable
packages. Added `OpenTelemetry.Instrumentation.AspNetCore` 1.21.0 (API) and
`OpenTelemetry.Exporter.InMemory` 1.20.1 (tests).

## Security review (T026)

A separate pass over the diff, by the implementing agent (not a second reviewer).

| Severity | Finding | Result |
|---|---|---|
| High | EF Core's retry log (retry on failure is enabled) puts the exception in the `{error}` named value and message, so its message would be exported | Fixed in `RedactingLogProcessor`, with a test |
| Info | `server.address` comes from the caller's `Host` header. The contract allows it and the destination is local | Accepted |

No endpoint, authentication, input or UI change. No secrets added. The processor cannot detect a
framework log that passes an exception message as a plain string; none was found in the categories
this app logs at its configured levels (from knowledge of those components, not captured output).

## ARC-001, OPS-001, Performance & Observability (T027)

Pass. Telemetry wiring is in `Program.cs` and `Infrastructure/Telemetry/`; no domain change. Log
templates and levels are unchanged, meters are unchanged and a test confirms metrics still export.

## Differences from the plan

- Dropped log categories are a logging filter on the OpenTelemetry provider, because a processor
  cannot discard a record.
- A span with an event other than the redacted exception is not exported, because an `Activity`'s
  events cannot be removed. Nothing in the app adds such an event.

## Quality gates (T028)

| Gate | Result |
|---|---|
| `dotnet build saturdayarvo-clutch.slnx` | Pass: 0 warnings, 0 errors |
| Telemetry, Preference, Transaction, ApiExceptionHandler and Logging tests | Pass: 178 tests |
| Dependency vulnerability scan | Pass |
| Re-run at completion: `--filter "FullyQualifiedName~Telemetry\|FullyQualifiedName~Preference\|FullyQualifiedName~TransactionServiceDelete\|FullyQualifiedName~ApiExceptionHandler\|FullyQualifiedName~Logging"` | Pass: 103 tests, 0 failed (2026-12-08) |
| All of `tests/Clutch.API.Tests` | Not run, by user decision: only tests relevant to the change run. The affected areas are covered by the rows above |
| Local dashboard check (`quickstart.md`, optional) | Not run |
