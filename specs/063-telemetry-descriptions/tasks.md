---

description: "Task list for Plain-English Metric Descriptions"
---

# Tasks: Plain-English Metric Descriptions

**Input**: `specs/063-telemetry-descriptions/` (plan.md, spec.md, research.md, contracts/metric-descriptions.md, quickstart.md)

**Tests**: REQUIRED. ENG-001 makes every behaviour change an explicit request for tests. Write
tests first and confirm they fail before implementing.

## Format: `- [ ] T### [P?] [US#?] Description with exact file path`

- **[P]**: parallel-safe (different files, no dependency). **[US#]**: user story label.

No Setup or Foundational phase: no packages, config, schema or shared types are needed.

---

## Phase 3: User Story 1 - Understand A Metric From The Dashboard (Priority: P1) 🎯 MVP

**Goal**: Every exported metric carries a plain-English description, enforced by a test and the constitution | **Independent Test**: `MetricDescriptionTests` finds 9 meters and at least 46 instruments, each with a description (quickstart step 2)

### Tests (write first, confirm they fail)

- [X] T001 [US1] Add `src/Clutch.API/Application/TelemetryMeters.cs` per research.md R2 and register meters from `TelemetryMeters.Names` in `src/Clutch.API/Program.cs` (FR-005, FR-006)
- [X] T002 [US1] Create `tests/Clutch.API.Tests/Unit/Telemetry/MetricDescriptionTests.cs` per research.md R2 (three assertions); run it, confirm it fails on missing descriptions (FR-006, SC-001, SC-003)

### Implementation

- [X] T003 [P] [US1] Add descriptions per contracts/metric-descriptions.md Accounts in `src/Clutch.API/Application/Accounts/AccountMetrics.cs` (FR-001..FR-005)
- [X] T004 [P] [US1] Make the `Create` helper take counter and duration descriptions per R1, and describe each Assets metric per the contract, in `src/Clutch.API/Application/Assets/AssetMetrics.cs` (FR-001..FR-005)
- [X] T005 [P] [US1] Make the `Instrument` helper take descriptions per R1, and describe each Available balances metric, in `src/Clutch.API/Application/AvailableBalances/AvailableBalanceMetrics.cs` (FR-001..FR-005)
- [X] T006 [P] [US1] Add descriptions per the contract Dashboard section in `src/Clutch.API/Application/Dashboard/DashboardMetrics.cs` (FR-001..FR-005)
- [X] T007 [P] [US1] Add descriptions per the contract Imports section in `src/Clutch.API/Application/Imports/ImportMetrics.cs` (FR-001..FR-005)
- [X] T008 [P] [US1] Add descriptions per the contract Mortgages section in `src/Clutch.API/Application/Mortgages/MortgageMetrics.cs` (FR-001..FR-005)
- [X] T009 [P] [US1] Add descriptions per the contract Preferences section in `src/Clutch.API/Application/Preferences/PreferenceMetrics.cs` (FR-001..FR-005)
- [X] T010 [P] [US1] Add the description per the contract Security section in `src/Clutch.API/Application/Security/SecurityMetrics.cs` (FR-001..FR-005)
- [X] T011 [P] [US1] Add descriptions per the contract Transactions section in `src/Clutch.API/Application/Transactions/TransactionMetrics.cs` (FR-001..FR-005)
- [X] T012 [US1] Run `MetricDescriptionTests` and the existing per-area `*MetricsTests` untouched (quickstart step 2), then the negative check (quickstart step 3) (FR-005, FR-006, SC-003)

### Constitution amendment and guidance

- [X] T013 [P] [US1] Amend `.specify/memory/constitution.md` per research.md R3 (version, text, Sync Impact Report) and R4 (heading names `clutch-dotnet-service`) (FR-007, SC-004)
- [X] T014 [P] [US1] Add the metric description rule line per R4 to `.claude/skills/clutch-dotnet-service/SKILL.md` (FR-007)
- [X] T015 [P] [US1] Add a row for `MetricDescriptionTests` to `.specify/docs/code-index.md` (FR-006, FR-007)
- [X] T016 [US1] Run `.\.specify\tools\sync-agent-config.ps1 -From claude`; if `.github/instructions/dotnet.instructions.md` does not follow, edit it to match T014 (FR-007, quickstart step 5)

**Checkpoint**: quickstart steps 1–3 and 5 pass.

---

## Phase 4: Completion Gates

- [X] T017 Review every description against FR-002..FR-004 and SC-002 per quickstart step 4; report any metric with no clear purpose instead of removing it (spec Edge Cases, ARC-001)
- [X] T018 Independent security review of the full diff, including description text for real values or credentials (SEC-003, `clutch-security-review`)
- [X] T019 Run completion quality gates and record results: build, affected tests per test cadence (ENG-001, DOT-001, OPS-001, Perf & Observability, `clutch-dotnet-service`)

---

## Dependencies & Execution Order

- T001 before T002. T002 before T003–T011 (test-first). T012 needs T001–T011.
- T013–T015 are independent of T003–T012. T016 needs T013–T015.
- Completion Gates need all of Phase 3.

## Parallel Opportunities

- US1: T003–T011 (one file each); T013, T014, T015.

## Implementation Strategy

MVP = User Story 1, the only story. Land the test, then the nine metrics files, then the amendment and guidance, then the gates.
