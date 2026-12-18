# Implementation Plan: Savings System Asset

**Branch**: `050-savings-asset` | **Date**: 2026-12-05 | **Spec**: [spec.md](spec.md)

## Summary

The Assets list gains a calculated, never-stored "Savings" line per account currency: the sum of account values above zero, using the 049 account value rule moved into a shared domain `Savings` calculation. Net Position reuses the same calculation so accounts reach Total Assets only through Savings, with unchanged totals. Asset names become unique per user by `NameKey` (new column, unique index, migration), with "Savings" reserved, enforced in the browser and on the server.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**:
- Schema: `Assets.NameKey` + unique index, migration `AssetNameKeys` ([data-model.md](data-model.md)).
- Domain: `Savings` calculation and shared `AccountValue`; `NetPosition` uses them.
- API: `GET /api/assets` response gains Savings rows and `isSystem`; name validation on POST/PUT ([contracts/assets-api.md](contracts/assets-api.md)).
- UI: Savings row, form name rules ([contracts/assets-ui.md](contracts/assets-ui.md)).
- Resolved unknowns ([research.md](research.md)): R1 date bound for "latest", R2 how Savings is protected, R3 name-key storage.

**Performance Goals**: Constitution defaults. The list adds two owner-filtered per-account latest-value lookups.

**Constraints**: Dashboard figures unchanged for the same data (SC-005); currencies never combined.

**Scale/Scope**: Assets and Dashboard areas only; accounts, imports, mortgages unchanged.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only the specified line, name rule and Net Position refactor; calculation pure in Domain, queries in Application, UI in clutch-web. | Review | Pass |
| DOT-001 | Yes | .NET 10 unchanged; new code builds and is tested. | Build, tests | Pending |
| DOT-002 | Yes | EF Core only: new owner-filtered no-tracking latest balance/available reads in `AssetService.ListAsync`; `NameKey` column and unique index. | Independent query review; SQL Server integration tests in `Integration/Assets/` (list, uniqueness race, migration) | Pending |
| ENG-001 | Yes | Unit tests for `Savings`, `AccountValue`, name rules and Net Position equivalence; integration tests for list, ownership, refusals, names; component tests for the row and form errors; parity samples; e2e and style-guide states. | Test tasks, quality gates | Pending |
| OPS-001 | Yes | Logs keep ids and status codes only, no amounts or names; migration with Down and duplicate pre-check (quickstart). Seed script checked by the `speckit.clutch.seed-check` hook. | Logging test (`AssetLoggingTests`), migration review | Pending |
| SEC-001 | Yes | Existing authorised endpoints; accounts and assets filtered by `OwnerUserId`; Savings not addressable (research R2). | Independent security review | Pending |
| SEC-003 | Yes | Only per-currency Savings amounts returned, no per-account data; amounts never logged; errors unchanged. | Security review | Pending |
| SEC-004 | Yes | Reserved and duplicate name rules enforced in `assetDraft.ts` and on the server with the same messages on `name`; shared samples file holds them in step. | Validation tests in UI and server, parity samples, security review | Pending |
| WEB-001 | Yes | TypeScript; existing list primitives and chip; Title Case; accessible system marker; WCAG 2.2 AA in both themes; approved list deviation only. | Frontend gates, UI compliance checklist | Pending |
| Perf & Observability | Yes | Same single list request with existing loading state; existing `AssetMetrics` save metrics record the new `invalid` outcomes. | Existing metric tests | Pending |

N/A: AUD-001 (no new audit records; existing asset audits unchanged); SEC-002 (no secrets).

Style guide sections: §5 (chip), §6 (secondary text tokens), §7–9 (Title Case, contrast, assistive text), §12 (Assets list, the reference list). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

§12: the Assets list changes. Its only deviation is recorded and approved in Complexity Tracking.

**Post-design re-check**: Pass. No new violations; the list deviation is approved.

## Project Structure

### Documentation (this feature)

```text
specs/050-savings-asset/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── assets-api.md
│   └── assets-ui.md
└── tasks.md
```

### Source Code (files this feature touches)

```text
src/Clutch.API/
├── Domain/Assets/Savings.cs                         # new: AccountValue, Savings.Calculate/Total
├── Domain/Assets/Asset.cs                           # NameKey
├── Domain/Assets/AssetValidator.cs                  # reserved name
├── Domain/Dashboard/NetPosition.cs                  # use Savings.Total and AccountValue
├── Application/Assets/AssetService.cs               # Savings rows, totals, duplicate names, unique violation
├── Application/Assets/AssetContracts.cs             # isSystem, nullable id/date
├── Infrastructure/Persistence/AppDbContext.cs       # NameKey mapping and index
└── Infrastructure/Persistence/Migrations/*_AssetNameKeys.cs
tests/Clutch.API.Tests/
├── Unit/Assets/SavingsTests.cs                      # new
├── Unit/Assets/AssetValidatorTests.cs
├── Unit/Dashboard/NetPositionTests.cs
├── Integration/Assets/AssetListTests.cs, AssetCreateTests.cs, AssetUpdateTests.cs, AssetDeleteTests.cs
└── (parity) ParitySamples.cs reads assetNameSamples.json
src/clutch-web/
├── src/lib/api/schemas.ts
├── src/features/assets/AssetsPage.tsx, AssetsPage.test.tsx
├── src/features/assets/assetDraft.ts, assetDraft.test.ts, AssetPage.tsx, AssetPage.test.tsx
├── src/test/assetNameSamples.json                   # new
├── e2e/assets.spec.ts, e2e/style-guide.spec.ts (+ snapshots)
.specify/tools/test-seed-data.ps1 / seed script            # if the seed-check hook finds it affected
```

**Structure Decision**: Existing layout, following sibling files (`Mortgage` for `NameKey`, `NameKeys` migration for backfill).

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| List standard (§12) deviation on the Savings row: empty actions cell (no Edit, no Delete), a `System` chip with screen-reader text "System asset calculated from your accounts", always listed first. Approved by the user 2026-12-05: "Approve (Recommended)" to that exact description. | FR-005, FR-006, FR-013: the row is calculated and must not be changed or removed. | Disabled Edit/Delete buttons — offer actions that can never work. |
