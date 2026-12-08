# Feature Specification: Local Log And Trace Export

**Feature Branch**: `062-otlp-logs-traces`

**Created**: 2026-12-08

**Status**: Draft

**Input**: User description: "Export the API's structured logs and request traces to the local Aspire dashboard over OTLP, alongside the existing metrics, so a developer can see them when running locally. No credentials, tokens, personal or financial data may appear in exported logs or traces. Review existing log calls that pass whole exception objects before they are exported."

## Clarifications

### Session 2026-12-08

- Q: When a failed request is logged and traced, should the export include the exception's stack trace along with its type? → A: Yes: export the exception type and a stack trace with the message removed.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - See API Logs Locally (Priority: P1)

A developer runs the app locally, uses it, and reads the API's structured logs in the Aspire dashboard.

**Why this priority**: The empty Structured Logs page is the reported problem.

**Independent Test**: Cause a logged action and confirm the entry reaches the local telemetry receiver with its named values.

**Acceptance Scenarios**:

1. **Given** the app is running locally with the dashboard, **When** an action writes a log entry, **Then** the dashboard shows it with its level, message, named values and the API's service name.
2. **Given** a request writes a log entry, **When** the developer views that entry, **Then** it is linked to that request's trace.

---

### User Story 2 - See Request Traces Locally (Priority: P2)

A developer inspects each API request's route, outcome and duration in the dashboard.

**Why this priority**: Traces add timing and correlation once logs are visible.

**Independent Test**: Send a request and confirm one trace for it reaches the local telemetry receiver.

**Acceptance Scenarios**:

1. **Given** the app is running locally, **When** the API handles a request, **Then** the dashboard shows a trace with its method, route, status code and duration.
2. **Given** metrics were exported before this feature, **When** it is complete, **Then** the same metrics are still exported.

### Edge Cases

- Dashboard not running → the API starts and serves requests normally.
- No telemetry destination configured → requests behave as before and no error reaches the user.
- A request fails with an unhandled exception → its log and trace carry the exception type and stack trace, with no exception message (including inside the stack trace text) or data values.
- A request carries cookies, tokens, query values or a body → none of these appear in its trace or logs.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST export the API's structured logs over OTLP to the configured destination.
- **FR-002**: System MUST export one trace per API request over OTLP, with method, route, status code and duration.
- **FR-003**: Log entries written during a request MUST be linked to that request's trace.
- **FR-004**: System MUST continue to export the existing metrics.
- **FR-005**: Exported logs and traces MUST NOT contain credentials, tokens, personal data or financial data, including those from framework components.
- **FR-006**: Every existing log call that passes a whole exception object MUST be reviewed, and changed where the exception could carry data covered by FR-005.
- **FR-007**: An unavailable or unconfigured destination MUST NOT change request outcomes.
- **FR-008**: Exceptions in exported logs and traces MUST carry the exception type and stack trace, and MUST NOT carry the exception message, including where a stack trace text would normally begin with it.

### Constitution Scope

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [ ] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [x] Handles personal, payment or financial data (SEC-003)
- [ ] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: A developer sees the logs and trace for an action in the dashboard within 1 minute of performing it, with no extra setup beyond the usual local launch.
- **SC-002**: Zero credentials, tokens, personal or financial values appear in exported logs or traces under automated checks, including failed requests.

## Out Of Scope

- None

## Assumptions

- The existing local launch settings already supply the destination and service name (`.vscode/launch.json`, `src/Clutch.API/Properties/launchSettings.json`).
- The dashboard container is already started by `.vscode/start-otel-dashboard.ps1`.
- Export follows the configured destination, as metrics do today (`src/Clutch.API/Program.cs`); no environment-specific switch is added.
- Database command traces, frontend telemetry and traces of background jobs are not requested.
- Existing log levels are unchanged; record identifiers already logged are not personal or financial data.
