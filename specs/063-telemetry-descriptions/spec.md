# Feature Specification: Plain-English Metric Descriptions

**Feature Branch**: `063-telemetry-descriptions`

**Created**: 2026-12-09

**Status**: Draft

**Input**: User description: "Review all the metrics,traces and logs. Make sure there is a description for each in plain clear English that says what it is and why it's important"

## Clarifications

### Session 2026-12-09

- Q: Logs and traces have no field that carries a description to the dashboard. Should they still get descriptions? → A: No. Remove logs and traces from scope; describe metrics only, since their descriptions are sent.
- Q: How are future metrics held to this? → A: Amend the constitution so every future metric must carry a description meeting this spec's requirements.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Understand A Metric From The Dashboard (Priority: P1)

A developer looking at a metric in the telemetry dashboard reads, next to its name, what it counts or measures and why it matters.

**Why this priority**: Metrics are the API's largest set of signals and today none carries a description, so their meaning must be guessed from the name.

**Independent Test**: List every metric the API exports and confirm each has a non-empty description that states what it is and why it matters.

**Acceptance Scenarios**:

1. **Given** the API exports a metric, **When** a developer views it in the dashboard, **Then** its description says in plain English what it records and why it is worth watching.
2. **Given** a metric is split by a value such as outcome or operation, **When** a developer reads its description, **Then** the description says what that split shows.

### Edge Cases

- A description would need to mention data values → it describes the kind of value only, never a real value, and states no credential, personal or financial data.
- Two metrics differ only in operation (for example create, update, delete) → each description names its own operation.
- A metric that has no clear purpose is found during review → it is reported to the user, not removed.
- Adding a description → each metric's name, unit, splits and recorded values are unchanged.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Every metric the API exports MUST carry a description, exported with it, that states in plain English what it records and why it matters.
- **FR-002**: A metric description MUST say what its unit and any split (such as outcome or operation) represent, where the metric has one.
- **FR-003**: Descriptions MUST be written for a reader who does not know the code: short sentences, no internal type names, no unexplained abbreviations.
- **FR-004**: Descriptions MUST NOT contain credentials, tokens, personal or financial data.
- **FR-005**: Metric names, units, splits and the values recorded MUST NOT change.
- **FR-006**: An automated check MUST fail if any exported metric has no description.
- **FR-007**: The constitution MUST be amended so that every metric, including any added in future, carries a description meeting FR-001 to FR-004, following its amendment rules (rationale, version update, review).

### Constitution Scope

- [ ] Stores, changes or deletes data (DOT-002, OPS-001 migrations)
- [ ] Creates or reads audit records (AUD-001)
- [ ] Adds or changes endpoints, auth or input handling (SEC-001, SEC-004)
- [ ] Handles personal, payment or financial data (SEC-003)
- [ ] Changes UI in clutch-web (WEB-001, style guide)

## Success Criteria *(mandatory)*

- **SC-001**: 100% of exported metrics show a description in the dashboard.
- **SC-002**: A developer unfamiliar with an area can say what any metric is for after reading only its description.
- **SC-003**: A metric added later without a description is caught by an automated check before completion.
- **SC-004**: The constitution states the metric description requirement, so a future feature that adds a metric without one fails its Constitution Check.

## Out Of Scope

- Descriptions for logs and traces: they have no field that carries a description to the dashboard (user decision, 2026-12-09).

## Assumptions

- Telemetry is settled behaviour (`.specify/docs/code-index.md`): metrics are defined per area in `src/Clutch.API/Application/<Area>/*Metrics.cs` and registered in `src/Clutch.API/Program.cs`. This feature changes only their descriptions.
- Each description travels with its metric to the dashboard, so it lives where the metric is defined, not in a separate catalogue document, which the constitution's Governance section forbids as a restatement of code.
- Scope is the API (`src/Clutch.API`); the web app exports no telemetry.
- The amendment adds an obligation without loosening any, so it is a MINOR version change, and it belongs under the constitution's Performance & Observability heading beside "OpenTelemetry metrics required." Guidance that the amendment affects (the skill its heading names, and the `.github/` copies) is updated in the same change, as the constitution's Governance and `CLAUDE.md` require.
