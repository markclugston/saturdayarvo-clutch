---

description: "Task list for 062 Local Log And Trace Export"
---

# Tasks: Local Log And Trace Export

**Input**: `specs/062-otlp-logs-traces/` (plan.md, spec.md, contracts/telemetry.md, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.

## Phase 1: Setup

- [X] T001 Add `OpenTelemetry.Instrumentation.AspNetCore` (stable, compatible with OpenTelemetry 1.20.1) to `src/Clutch.API/Clutch.API.csproj` per plan.md
- [X] T002 [P] Add `OpenTelemetry.Exporter.InMemory` (same version as the core packages) to `tests/Clutch.API.Tests/Clutch.API.Tests.csproj`

## Phase 2: Foundational (blocks all stories)

- [X] T003 [P] Unit tests for type, message-free stack trace, inner exceptions and `RedactedException.ToString()` in `tests/Clutch.API.Tests/Unit/Telemetry/ExceptionRedactionTests.cs` (FR-008)
- [X] T004 Implement `ExceptionRedaction` and `RedactedException` in `src/Clutch.API/Infrastructure/Telemetry/ExceptionRedaction.cs` per contracts/telemetry.md Redacted Stack Trace (FR-008)

**Checkpoint**: build + `ExceptionRedactionTests` pass.

---

## Phase 3: User Story 1 - See API Logs Locally (Priority: P1) 🎯 MVP

**Goal**: API structured logs reach the OTLP destination, linked to the request trace, with no sensitive data. | **Independent Test**: Cause a logged action and confirm the record reaches an in-memory exporter with its named values and trace id.

- [X] T005 [P] [US1] Unit tests for redacted exception attributes and every dropped category (contracts/telemetry.md) in `tests/Clutch.API.Tests/Unit/Telemetry/RedactingLogProcessorTests.cs` (FR-005, FR-008)
- [X] T006 [P] [US1] Integration tests (in-memory exporter) for exported log fields and request trace id in `tests/Clutch.API.Tests/Integration/Telemetry/TelemetryExportTests.cs` (FR-001, FR-003, SC-001)
- [X] T007 [P] [US1] Assert failed saves log a `RedactedException` in `tests/Clutch.API.Tests/Integration/Preferences/NavigationPreferenceTests.cs` and `LoanPayoffTimelinePreferenceTests.cs` (FR-006)
- [X] T008 [P] [US1] Update failed-delete logging test to assert a `RedactedException` with no message in `tests/Clutch.API.Tests/Integration/Transactions/TransactionServiceDeleteTests.cs` (FR-006)
- [X] T009 [P] [US1] Unit test that the 500 path logs a `RedactedException` with the existing template in `tests/Clutch.API.Tests/Unit/ApiExceptionHandlerTests.cs` (FR-006, FR-008)
- [X] T010 [US1] Implement `RedactingLogProcessor` per contracts/telemetry.md Log Record in `src/Clutch.API/Infrastructure/Telemetry/RedactingLogProcessor.cs` (FR-005, FR-008)
- [X] T011 [US1] Add `.WithLogging(...)` with `RedactingLogProcessor` then `AddOtlpExporter()`, options per plan.md, metrics unchanged, in `src/Clutch.API/Program.cs` (FR-001, FR-003, FR-004)
- [X] T012 [P] [US1] Log `RedactedException` instead of the raw exception in `src/Clutch.API/Application/Preferences/NavigationPreferenceService.cs` and `LoanPayoffTimelinePreferenceService.cs` (FR-006)
- [X] T013 [P] [US1] Log `RedactedException` instead of the raw exception in `src/Clutch.API/Application/Transactions/TransactionService.cs` (FR-006)
- [X] T014 [US1] Log `RedactedException` on the 500 path in `src/Clutch.API/Api/ProblemDetails/ApiExceptionHandler.cs` (FR-006, FR-008)
- [X] T015 [US1] Confirm the plan.md FR-006 review still holds: list every `Log*` call in `src/Clutch.API` passing an exception object; record the result in `specs/062-otlp-logs-traces/validation.md` (FR-006)

**Checkpoint**: US1 tests pass.

---

## Phase 4: User Story 2 - See Request Traces Locally (Priority: P2)

**Goal**: One redacted server span per API request reaches the OTLP destination; metrics still export. | **Independent Test**: Send a request and confirm one span with the contract attributes reaches an in-memory exporter.

- [X] T016 [P] [US2] Unit tests for allow-listed tags, removed events and kept `exception` event in `tests/Clutch.API.Tests/Unit/Telemetry/RedactingActivityProcessorTests.cs` (FR-005)
- [X] T017 [P] [US2] Unit test that the 500 path adds the redacted `exception` event and `error.type` to `Activity.Current` in `tests/Clutch.API.Tests/Unit/ApiExceptionHandlerTests.cs` (FR-008)
- [X] T018 [US2] Integration tests for one contract-shaped span per request and metrics still exported in `tests/Clutch.API.Tests/Integration/Telemetry/TelemetryExportTests.cs` (FR-002, FR-004)
- [X] T019 [US2] Integration test: a failed request or DB save exports no marker or exception message in `tests/Clutch.API.Tests/Integration/Telemetry/TelemetryExportTests.cs` (FR-005, FR-008, SC-002)
- [X] T020 [US2] Integration test: requests succeed with an unreachable or unset OTLP destination in `tests/Clutch.API.Tests/Integration/Telemetry/TelemetryExportTests.cs` (FR-007)
- [X] T021 [US2] Implement `RedactingActivityProcessor` per contracts/telemetry.md Request Span in `src/Clutch.API/Infrastructure/Telemetry/RedactingActivityProcessor.cs` (FR-005)
- [X] T022 [US2] Add `.WithTracing(...)` with ASP.NET Core instrumentation (`RecordException = false`), `RedactingActivityProcessor`, `AddOtlpExporter()` in `src/Clutch.API/Program.cs` (FR-002, FR-003, FR-007)
- [X] T023 [US2] Add the redacted `exception` event and `error.type` to `Activity.Current` on the 500 path in `src/Clutch.API/Api/ProblemDetails/ApiExceptionHandler.cs` (FR-008)

**Checkpoint**: US2 tests pass; US1 tests still pass.

---

## Phase 5: Polish

- [X] T024 [P] Add a telemetry redaction pointer to `src/Clutch.API/Infrastructure/Telemetry/` in `.specify/docs/code-index.md`

---

## Phase 6: Completion Gates

- [X] T025 Dependency vulnerability review of the new packages: `dotnet list src/Clutch.API package --vulnerable --include-transitive`; record in `specs/062-otlp-logs-traces/validation.md` (SEC-001)
- [X] T026 Independent security review of the full diff, including exported-data redaction (SEC-001, SEC-003, `clutch-security-review`); record in `specs/062-otlp-logs-traces/validation.md`
- [X] T027 Review against ARC-001, OPS-001 and Perf & Observability (log templates, levels and metrics unchanged); record in `specs/062-otlp-logs-traces/validation.md`
- [X] T028 Run completion quality gates (build with warnings as errors, all `tests/Clutch.API.Tests`, quickstart.md commands) and record results in `specs/062-otlp-logs-traces/validation.md` (ENG-001, DOT-001)

---

## Dependencies & Execution Order

- Setup → Foundational → US1 → US2 → Polish → Completion Gates.
- T004 needs T003; T010, T012–T014, T021, T023 need T004.
- T011 and T022 both edit `Program.cs`; T014 and T023 both edit `ApiExceptionHandler.cs`; T009 and T017 both edit `ApiExceptionHandlerTests.cs`: run each pair in order.
- T018–T020 extend the file T006 creates.

## Parallel Opportunities

- Setup: T001, T002
- US1: T005, T006, T007, T008, T009; then T012, T013
- US2: T016, T017

## Implementation Strategy

MVP = User Story 1 (logs visible and redacted). Deliver stories incrementally; each must pass its own tests before the next starts.
