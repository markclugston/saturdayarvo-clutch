# Implementation Plan: Local Log And Trace Export

**Branch**: `062-otlp-logs-traces` | **Date**: 2026-12-08 | **Spec**: [spec.md](spec.md)

## Summary

Add OpenTelemetry tracing (ASP.NET Core request spans) and logging to the existing `AddOpenTelemetry()` registration in `Program.cs`, each with its own OTLP exporter beside the unchanged metrics exporter. Two redacting processors, registered before the exporters, reduce every exported span to an allow-listed set of attributes and replace every log exception with its type and a message-free stack trace (FR-005, FR-008). The three log calls that pass a raw exception object, and the unhandled-exception log, log a redacted exception instead, so no log provider receives an exception message (FR-006).

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`), including OTLP metrics and the destination and service name from `OTEL_EXPORTER_OTLP_ENDPOINT` / `OTEL_SERVICE_NAME` (`src/Clutch.API/Program.cs`, `Properties/launchSettings.json`, `.vscode/launch.json`), and log levels in `appsettings*.json` (`Microsoft.AspNetCore` at Warning).

**Feature-specific changes**:
- Packages: `OpenTelemetry.Instrumentation.AspNetCore` (API, current stable compatible with OpenTelemetry 1.20.1); `OpenTelemetry.Exporter.InMemory` (tests only, same version as the core packages).
- `Program.cs`: `.WithTracing(...)` with ASP.NET Core instrumentation (`RecordException = false`), the span redactor and `AddOtlpExporter()`; `.WithLogging(...)` with the log redactor and `AddOtlpExporter()`, `IncludeFormattedMessage = true`, `IncludeScopes = false`. Metrics unchanged (FR-004).
- New `src/Clutch.API/Infrastructure/Telemetry/`:
  - `ExceptionRedaction.cs`: type name and stack trace text built from each exception's `StackTrace` property and its inner exceptions' types and stack traces, never `Message` or `ToString()`; `RedactedException`, an exception whose message is empty and whose stack trace and `ToString()` are that text, carrying the original type name.
  - `RedactingActivityProcessor.cs`: on end, removes every span tag not in the allow list (`contracts/telemetry.md`) and marks a span with any event other than the redacted exception event as not exported (events cannot be removed).
  - `RedactingLogProcessor.cs`: moves a record's exception into `exception.type` / `exception.stacktrace` attributes from `ExceptionRedaction` and clears `LogRecord.Exception`, so the exporter writes no `exception.message`; redacts exception values in named values. Its `DropUnsafeCategoriesFromExport` logging filter keeps the categories listed in `contracts/telemetry.md` out of the export (a processor cannot discard a record).
- `ApiExceptionHandler.cs`: the 500 path logs `RedactedException` with the existing template, and adds the redacted exception event and `error.type` to `Activity.Current`.
- FR-006 review result (all `Log*` calls in `src/Clutch.API`): only `NavigationPreferenceService`, `LoanPayoffTimelinePreferenceService` and `TransactionService` pass an exception object; a failed save there can be a database exception whose message quotes stored values, so each logs `RedactedException` instead. Every other call logs only identifiers, counts, status codes or the exception type name and is unchanged.

**Performance Goals**: Constitution defaults; export is batched and off the request path.

**Constraints**: FR-005/FR-008 hold for every log provider's exception text and for all exported attributes, including framework ones; an unreachable or default destination never fails a request (FR-007, existing exporter behaviour, proven by test). EF Core sensitive data logging stays off.

**Scale/Scope**: API only; ASP.NET Core server spans only (no database, HTTP client, background job or frontend spans).

Nothing needs clarification: the spec's clarification settles exception content, and the destination follows the existing settings, so there is no `research.md`. No entities or schema change, so there is no `data-model.md`.

## Constitution Check

*Procedure: `clutch-constitution-check` skill.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only FR-001..FR-008; telemetry wiring stays in `Program.cs` and `Infrastructure/Telemetry/`, no domain change. | Review | Pass |
| DOT-001 | Yes | .NET 10; new package versions aligned with the existing OpenTelemetry 1.20.1 packages; warnings stay errors. | Build, tests | Pass |
| ENG-001 | Yes | Unit tests for `ExceptionRedaction`, both processors and `ApiExceptionHandler`; integration tests with in-memory exporters for log export and trace link, one span per request with its attributes, metrics still exported, redaction on a failed request carrying cookie, token, query and body markers, and an unreachable destination; updated preference and transaction logging tests. | Test tasks, quality gates (build, all API tests) | Pass |
| OPS-001 | Yes | Existing structured log templates and levels exported unchanged; health checks unchanged; no migration. | Logging tests | Pass |
| SEC-003 | Yes | Allow-listed span attributes, redacted exceptions in every provider, URL-carrying categories dropped, no scopes, sensitive EF logging off; automated marker checks (SC-002). | Security review (`clutch-security-review`) | Pass |
| SEC-001 | Yes | No endpoint or auth change; dependency vulnerability review of the two new packages. | Security review, `dotnet list package --vulnerable` | Pass |
| Perf & Observability | Yes | Metrics unchanged (FR-004); logs and traces added. | OpenTelemetry metrics test | Pass |

N/A: DOT-002 (no data access change), AUD-001 (no audit), SEC-002 (no secrets; the destination is a local, unauthenticated endpoint), SEC-004 (no data entry), WEB-001 (no UI change).

**Post-design re-check**: Pass.

## Project Structure

### Documentation (this feature)

```text
specs/062-otlp-logs-traces/
├── plan.md
├── quickstart.md
├── contracts/
│   └── telemetry.md
└── tasks.md
```

### Source Code (files this feature touches)

```text
src/Clutch.API/
├── Clutch.API.csproj                                          # + OpenTelemetry.Instrumentation.AspNetCore
├── Program.cs                                                 # WithTracing, WithLogging
├── Infrastructure/Telemetry/
│   ├── ExceptionRedaction.cs                                  # NEW
│   ├── RedactingActivityProcessor.cs                          # NEW
│   └── RedactingLogProcessor.cs                               # NEW
├── Api/ProblemDetails/ApiExceptionHandler.cs                  # redacted exception log and span event
├── Application/Preferences/NavigationPreferenceService.cs     # FR-006
├── Application/Preferences/LoanPayoffTimelinePreferenceService.cs  # FR-006
└── Application/Transactions/TransactionService.cs             # FR-006
tests/Clutch.API.Tests/
├── Clutch.API.Tests.csproj                                    # + OpenTelemetry.Exporter.InMemory
├── Unit/Telemetry/ExceptionRedactionTests.cs, RedactingActivityProcessorTests.cs, RedactingLogProcessorTests.cs  # NEW
├── Unit/ApiExceptionHandlerTests.cs
├── Integration/Telemetry/TelemetryExportTests.cs              # NEW
└── Integration/Preferences/*, Integration/Transactions/TransactionServiceDeleteTests.cs
.specify/docs/code-index.md                                               # pointer for telemetry redaction
```

**Structure Decision**: Existing layout, following sibling files: the new folder sits beside `Infrastructure/Imports/`; integration tests use the shared `SqlServerFixture` and capture logs the way `Integration/Assets/AssetLoggingTests.cs` does.

## Complexity Tracking

None.
