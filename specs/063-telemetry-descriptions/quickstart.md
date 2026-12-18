# Quickstart: Plain-English Metric Descriptions

Run from the repository root. Solution and test project paths: `.specify/docs/code-index.md`.

1. Build: `dotnet build -v q -clp:ErrorsOnly`
2. Description coverage (FR-006, SC-001, SC-003) and unchanged names, units and tags (FR-005):

   ```powershell
   dotnet test tests/Clutch.API.Tests --no-build -v q --filter "FullyQualifiedName~MetricDescriptionTests|FullyQualifiedName~MetricsTests"
   ```

   Expected: all pass; `MetricDescriptionTests` finds 9 meters and at least 46 instruments, each with a description.
3. Negative check (SC-003): temporarily remove one description argument, rerun step 2's `MetricDescriptionTests`, confirm it fails naming that metric, then restore it.
4. Wording review (FR-002 to FR-004, SC-002): compare each description in `src/Clutch.API/Application/*/*Metrics.cs` with `contracts/metric-descriptions.md`; none names an internal type or contains a real value.
5. Constitution (FR-007, SC-004): `.specify/memory/constitution.md` shows version 1.13.0 and the description obligation under Performance & Observability; `.\.specify\tools\sync-agent-config.ps1 -From claude` leaves no diff to commit afterwards.
