# Quickstart: Validate the Categorisation Engine

Prerequisites: Docker running (SQL Server fixture), repository root as the working directory.

## Selected checks (required before every commit, ENG-001)

```powershell
node scripts/affected-tests.mjs --run
```

## Focused runs while implementing

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~Unit.Categorisation"
```

Covers FR-010, FR-020 (every row of the spec's table), consensus, minimums and merchant families (FR-011–FR-013, FR-022, FR-024),
pipeline order and abstention (FR-001, FR-012, FR-038), ML eligibility by direction (FR-006, FR-030,
research R6), calibration (FR-033), retention (FR-036), age
weight (FR-037), stage-3 timing (User Story 4 scenarios 3, 6, 7), and the reference-history replay
(SC-001, SC-003, SC-004).

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~Integration.Categorisation&Category=SqlServer"
```

Covers User Stories 1–3 and 5 against SQL Server: immediate re-evaluation within 2 s (SC-005, SC-009),
manual wins (FR-050), never touching manual rows (FR-002), lease stop and overdue wait (FR-054, FR-055),
batch atomicity and resume after an interrupted run (SC-010), category, transaction and account delete,
audit rows for every change (SC-011), run metrics (SC-012), the release backfill (FR-065, research R1), and two API instances sharing one database: work
recorded on one runs on the other, and a run on one reaches an event stream on the other (FR-066).

```powershell
dotnet test tests/Clutch.API.Tests --filter "FullyQualifiedName~MetricDescriptionTests"
```

```powershell
npm --prefix src/clutch-web test -- src/features/budget
```

Covers [contracts/ui.md](contracts/ui.md): refetch on a newer revision event, baseline on first event, held
during selection, previous data kept when the stream drops or a background refetch fails.

```powershell
npm --prefix src/clutch-web run test:e2e:integration -- budget-review.spec.ts
```

Expected: allocating one of three identical transactions shows the other two under the same category
(User Story 1), and an automatic categorisation made while the page is open appears right after its stage
completes, without a reload.
