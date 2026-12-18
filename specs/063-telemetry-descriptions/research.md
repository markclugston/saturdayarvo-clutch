# Research: Plain-English Metric Descriptions

## R1 Where the description lives

- **Decision**: Pass it as the `description` argument of `Meter.CreateCounter` / `CreateHistogram` in each `Application/<Area>/*Metrics.cs`. The shared helpers in `AssetMetrics` and `AvailableBalanceMetrics` (`Create` / `Instrument`) take one description for the counter and one for the duration histogram.
- **Rationale**: `Instrument.Description` is exported by the OTLP exporter with the metric, so the dashboard shows it (FR-001), and it sits beside the name and unit it explains.
- **Alternatives rejected**: a catalogue document (restates code, forbidden by Governance; never reaches the dashboard).

## R2 How the automated check finds every exported metric (FR-006)

- **Decision**: One unit test, `tests/Clutch.API.Tests/Unit/Telemetry/MetricDescriptionTests.cs`. It reflects over the `Clutch.API` assembly for every type with a static `Meter` field, runs each type's static constructor, and collects instruments with a `MeterListener` whose `InstrumentPublished` accepts meters named `Clutch.API.*`. It asserts:
  1. every collected instrument has a non-blank `Description`;
  2. the set of meter names found equals `TelemetryMeters.Names`, a public static array in `src/Clutch.API/Application/TelemetryMeters.cs` holding the nine `MeterName` values, which `Program.cs` now registers with `.AddMeter(TelemetryMeters.Names)` as its only list of exported meters. A metrics type left out of the list, or a listed meter whose type the reflection misses, fails;
  3. the instrument count is at least the 46 listed in `contracts/metric-descriptions.md`, so a broken discovery cannot pass vacuously.
- **Rationale**: Reflection catches a metric added in a new area without anyone editing the test (SC-003). The existing per-area `*MetricsTests` keep checking names, units and tags (FR-005).
- **Alternatives rejected**: comparing against the `MeterName` constants of the reflected types (compares the set with itself, so it always passes); a hand-kept list of metric names (misses new metrics); booting the host and reading the OTel provider (no public API to enumerate instruments, and slow).

## R3 Constitution amendment (FR-007)

- **Decision**: Version 1.12.0 → 1.13.0 (MINOR: adds an obligation). Under "Performance & Observability", after "OpenTelemetry metrics required.", add: "Every metric carries a description, exported with it, that says in plain English what it records, what its unit and any split represent, and why it matters. Descriptions are written for a reader who does not know the code and never contain credentials, tokens, personal or financial data. Enforced by an automated test (`.specify/docs/code-index.md`)." Update the Sync Impact Report and Last Amended date.
- **Rationale**: Spec Assumptions place it beside the existing metrics obligation; the wording carries FR-001 to FR-004 so it binds future features without citing this spec.

## R4 Which skill holds the guidance

- **Decision**: The "Performance & Observability" heading names no skill today. Name `clutch-dotnet-service` on it, since that skill already holds "registers … OpenTelemetry metrics the way existing areas do" (OPS-001). Add one line there: new metrics carry a description meeting the constitution, checked by `MetricDescriptionTests`. Add a `.specify/docs/code-index.md` row for the test. Sync `.github/` with `.\.specify\tools\sync-agent-config.ps1 -From claude`; the `.github/instructions/dotnet.instructions.md` copy follows from the sync if it mirrors the skill, otherwise edit it by hand.
- **Rationale**: Governance requires each heading to name the skill holding its process; leaving it unnamed would repeat an existing gap.
