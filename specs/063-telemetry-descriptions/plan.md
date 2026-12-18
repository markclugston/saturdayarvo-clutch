# Implementation Plan: Plain-English Metric Descriptions

**Branch**: `063-telemetry-descriptions` | **Date**: 2026-12-09 | **Spec**: [spec.md](spec.md)

## Summary

Give each of the API's 46 metrics a plain-English description by passing it to `CreateCounter` / `CreateHistogram` where the metric is defined, so the OTLP exporter carries it to the dashboard. A reflection-based unit test fails if any metric lacks one. The constitution gains the obligation for future metrics (1.13.0), and the guidance it names is updated in the same change.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**: Description argument on every instrument in the 9 `Application/<Area>/*Metrics.cs` files; a `TelemetryMeters` list that `Program.cs` registers (R2); one new unit test; constitution amendment; skill, code index and `.github/` sync. No packages, schema, endpoints or UI.

**Resolved unknowns** (were NEEDS CLARIFICATION): where descriptions live (R1), how the test finds every metric (R2), amendment text and version (R3), which skill the Performance & Observability heading names (R4) — `research.md`.

**Performance Goals**: Constitution defaults.

**Constraints**: FR-005 — names, units, tags and recorded values unchanged; the existing per-area `*MetricsTests` must pass untouched.

**Scale/Scope**: 46 instruments in 9 meters (`contracts/metric-descriptions.md`).

## Constitution Check

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only what the spec asks: descriptions, a check, the amendment; no metric added or removed. | Review | Pass |
| DOT-001 | Yes | C# changes in `Clutch.API` and its tests, following sibling patterns. | Build, affected tests | Pass |
| ENG-001 | Yes | `MetricDescriptionTests` covers the new behaviour; existing `*MetricsTests` prove FR-005. | Test tasks, quality gates | Pass |
| OPS-001 | Yes | Metrics remain registered as before; descriptions make them operable. | Existing metrics tests, review | Pass |
| SEC-003 | Yes | Descriptions name kinds of value only, never real data or credentials (FR-004). | Security review of description text | Pass |
| Perf & Observability | Yes | Every metric gains a description; amendment R3 makes it an obligation, enforced by R2. | `MetricDescriptionTests`, amended constitution | Pass |

N/A: DOT-002, AUD-001 (no data access or audit), SEC-001, SEC-004 (no endpoints, auth or input), SEC-002 (no secrets), WEB-001 (no UI; clutch-web exports no telemetry).

Amendment process (FR-007): rationale and Sync Impact Report in the constitution, version 1.12.0 → 1.13.0, review at completion. Post-design re-check: no change, all Pass.

## Project Structure

### Documentation (this feature)

```text
specs/063-telemetry-descriptions/
├── plan.md
├── research.md
├── quickstart.md
├── contracts/metric-descriptions.md
└── tasks.md             # /speckit-tasks output
```

No `data-model.md`: no entities or schema change.

### Source Code (files this feature touches)

```text
src/Clutch.API/Application/
├── Accounts/AccountMetrics.cs
├── Assets/AssetMetrics.cs                       # Create helper takes descriptions
├── AvailableBalances/AvailableBalanceMetrics.cs # Instrument helper takes descriptions
├── Dashboard/DashboardMetrics.cs
├── Imports/ImportMetrics.cs
├── Mortgages/MortgageMetrics.cs
├── Preferences/PreferenceMetrics.cs
├── Security/SecurityMetrics.cs
├── Transactions/TransactionMetrics.cs
└── TelemetryMeters.cs                           # new: exported meter list (R2)
src/Clutch.API/Program.cs                        # AddMeter(TelemetryMeters.Names)
tests/Clutch.API.Tests/Unit/Telemetry/MetricDescriptionTests.cs   # new
.specify/memory/constitution.md                  # 1.13.0
.claude/skills/clutch-dotnet-service/SKILL.md    # description rule line
.specify/docs/code-index.md                                 # row for the check
.github/…                                        # via sync-agent-config.ps1
```

**Structure Decision**: Existing layout, following sibling files.

## Complexity Tracking

None.
