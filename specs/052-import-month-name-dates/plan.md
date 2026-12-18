# Implementation Plan: Import Date and Number Format Detection

**Branch**: `052-import-month-name-dates` | **Date**: 2026-12-05 | **Spec**: [spec.md](spec.md)

## Summary

Add the 90 date formats of FR-001 and work out the date format in the browser from the picked date column, asking only when fitting formats read some date differently. Stop storing the number format: browser and server each work it out from the mapped amount and balance values on every import, and a migration strips it from saved configurations. Date parsing moves to an explicit matcher on both sides so month names and the FR-008 century rule read identically (`research.md`).

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**:
- `ImportMapping.NumberFormat` removed; mapping JSON no longer carries `numberFormat` (`contracts/import-mapping.md`). Old JSON with it still parses (unknown names are ignored by `ImportMappingValidator.ReadProperties`).
- Supported date formats per `data-model.md`; server and browser matchers per `research.md` R1, R2.
- Server number format detection in `CsvImportParser` (`research.md` R3).
- Migration `RemoveImportNumberFormat`: data-only update of `CsvFileConfigurations.MappingJson`, plus the Bankwest seed row (`data-model.md`).
- UI: the Date Format select and Number Format select are replaced by a determined-format display, a choice among fitting date formats, or an unreadable message (`contracts/import-mapping-ui.md`).
- No new packages or endpoints.

**NEEDS CLARIFICATION** (resolved in `research.md`): how both sides read month names and two-digit years identically (R1); which clock gives the current year (R2); how the server detects the number format in one pass (R3).

**Performance Goals**: Constitution defaults. Detection runs over the rows already limited by the upload limits.

**Constraints**: Browser and server rules held equal by parity samples (`src/clutch-web/src/test/*Samples.json`, `tests/Clutch.API.Tests/ParitySamples.cs`). Existing saved date formats, including legacy `d/M/yyyy` and `M/d/yyyy`, keep their reading (SC-004).

**Scale/Scope**: Imports feature only: mapping model, parser, configuration save, one migration, import page mapping panel.

## Constitution Check

*Procedure: `clutch-constitution-check` skill.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only FR-001..FR-012; format matching stays in Application/Infrastructure import code with no HTTP or EF dependency; UI only in clutch-web. | Review | Pass |
| DOT-001 | Yes | .NET 10 unchanged; changed server code covered by unit and integration tests. | Build, tests | Pass |
| DOT-002 | Yes | Migration via EF Core `migrationBuilder.Sql` (JSON_MODIFY) and `UpdateData` for the seed row; provider-backed test that migrated rows lose only `numberFormat`. | Independent query review, SQL Server integration test | Pass |
| ENG-001 | Yes | Unit tests for both matchers, detection, ambiguity grouping, FR-008 boundary years, number detection; parity samples; component and e2e tests for the panel; migration integration test. | Test tasks, quality gates | Pass |
| OPS-001 | Yes | No new logging or health needs; migration review covers rollback: Down writes `"numberFormat":"dot-decimal-comma-grouping"` into rows without it (lossy, recorded in `data-model.md`). | Migration review | Pass |
| SEC-001 | Yes | Import endpoints keep their auth and limits; parser input handling extended, not loosened (bounded cell length, invariant matching, no regex from user input). | Independent security review | Pass |
| SEC-003 | Yes | Amounts and dates are financial data; no new logging of values; errors keep naming row and field only. | Security review | Pass |
| SEC-004 | Yes | Date format: supported-set check in `csvFileConfigurationValidation.ts` and `ImportMappingValidator`; row-level date check on both sides through the matchers. Number format: detected and refused by the same rule on both sides. Removing the `numberFormat` field from both sides together leaves no gap. | Parity samples, validation tests in UI and server, security review | Pass |
| WEB-001 | Yes | Title Case labels; status and choice controls reuse `FloatingField`/existing primitives; errors announced; no list added or changed. | Frontend gates, UI compliance checklist | Pass |
| Perf & Observability | Yes | Detection is synchronous over in-memory rows, well inside 500 ms; existing `ImportMetrics` unchanged. | 500 ms feedback, OpenTelemetry metrics | Pass |

N/A: AUD-001 (no audit records created or read), SEC-002 (no secrets).

Style guide sections: §4 Form controls, §5 Components, §9 Accessibility, §7 Typography (Title Case). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`. No list or table is added or changed (§12 not touched).

**Post-design re-check**: Pass; no violations.

## Project Structure

### Documentation (this feature)

```text
specs/052-import-month-name-dates/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── import-mapping.md
│   └── import-mapping-ui.md
└── tasks.md
```

### Source Code (files this feature touches)

```text
src/Clutch.API/
├── Application/Imports/
│   ├── ImportMapping.cs                 # drop NumberFormat
│   ├── ImportMappingSerializer.cs       # drop NumberFormat check
│   ├── ImportMappingValidator.cs        # supported date formats; drop numberFormat
│   ├── ImportDateFormat.cs              # NEW: matcher (research R1, R2)
│   ├── ImportReviewService.cs, ConfirmImportService.cs  # pass current year / drop number format where used
├── Infrastructure/Imports/CsvImportParser.cs   # date matcher; number detection (research R3)
└── Infrastructure/Persistence/
    ├── AppDbContext.cs                  # Bankwest seed JSON without numberFormat
    └── Migrations/<timestamp>_RemoveImportNumberFormat.cs (+ Designer, snapshot)

tests/Clutch.API.Tests/
├── Unit/Imports/                        # matcher, validator, parser detection, serializer
├── Integration/Imports/                 # migration, review/confirm with detected formats
└── ParitySamples.cs                     # read importDateSamples.json

src/clutch-web/src/
├── features/imports/
│   ├── importDateFormats.ts             # NEW: formats, matcher, date detection
│   ├── importNumberFormat.ts            # NEW: number detection (shares parseAmount rules)
│   ├── importContentValidation.ts       # use matcher; detect amount format
│   ├── csvFileConfigurationValidation.ts# date format set; drop numberFormat
│   ├── importMappingLabels.ts           # format labels; drop number select label
│   ├── ImportMappingForm.tsx            # determined / choose / unreadable states
│   ├── ImportPage.tsx                   # parse file rows once; run detection on column change
│   └── api.ts                           # mapping type without numberFormat
├── lib/api/schemas.ts                   # mapping schema without numberFormat
├── test/importContentSamples.json       # drop numberFormat; add month-name, yy and detection samples
└── test/importDateSamples.json          # NEW: matcher parity samples
src/clutch-web/e2e/                      # import mapping detection scenarios
```

**Structure Decision**: Existing layout, following sibling files.

## Complexity Tracking

None.
