# Quickstart: Validate Import Date and Number Format Detection

Commands from `src/clutch-web/package.json` and the solution at the repository root. Integration tests need Docker (SQL Server fixture, `.specify/docs/code-index.md`).

## Server

```powershell
dotnet build
```

```powershell
dotnet test --filter "FullyQualifiedName~Imports"
```

Expect: matcher, validator, parser detection, serializer, parity and migration tests pass, including:
- `14-Aug-26` with `dd-MMM-yy` and `14-August-2026` with `dd-MMMM-yyyy` read as 2026-08-14 (SC-003).
- With current year 2026: `26` → 2026, `27` → 1927, `99` → 1999 (FR-008).
- Amounts `1.234,56`, `-12,00` read as 1234.56, -12.00 with no stored number format; `1,23,4` refused with `InvalidAmount` naming its row (FR-011).
- Migration: rows lose only `numberFormat`; Down restores the key (data-model.md).

## Browser

```powershell
cd src/clutch-web; npm run lint; npm run typecheck; npm test
```

Expect: detection unit tests (spec US1–US4 scenarios), parity samples, `ImportMappingForm` and `ImportPage` component tests pass.

```powershell
cd src/clutch-web; npm run test:e2e
```

Expect scenarios (`contracts/import-mapping-ui.md`):
1. File with `14-Aug-2026`, `03-Sep-2026` → Date Format shows `Day-Month-Year (DD-MMM-YYYY)`, no choice.
2. File with `03/04/2026`, `05/06/2026` → choice of exactly Day/Month/Year and Month/Day/Year.
3. Description column picked as date → unreadable message naming row.
4. Amounts `1.234,56` → no Number Format field; import confirms; saved configuration JSON has no `numberFormat`.
5. Saved `dd/MM/yyyy` configuration → date format not re-detected.

Style guide states: `npm run test:e2e:style-guide` passes (axe, focus).
