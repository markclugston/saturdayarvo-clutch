# Implementation Plan: Asset Account Links

**Branch**: `055-asset-account-links` | **Date**: 2026-12-06 | **Spec**: [spec.md](spec.md)

## Summary

Add Cash Flow Rules to an asset: an optional income account, an optional expense account and up to 20 income descriptions. They are stored on the asset (two account columns and a child table), saved and audited through the existing asset PUT and edit lease, and cleared from assets when a linked account is deleted. Edit Asset gains a Cash Flow Rules card with two account selects (from the existing GET `/api/accounts`) and a tag input for descriptions. No transactions are matched, listed or totalled.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**:
- Schema: `Assets.IncomeAccountId`, `Assets.ExpenseAccountId` (nullable FKs to `Accounts`); new table `AssetIncomeDescriptions` (`data-model.md`). One migration `AssetCashFlowRules`.
- API: `AssetDetail` and the PUT body of `/api/assets/{id}` gain the rule fields; no new endpoints (`contracts/assets-api.md`).
- Account delete clears asset links and records them in its audit entry (`research.md` R1).
- UI: Cash Flow Rules card on Edit Asset (`contracts/cash-flow-rules-ui.md`).
- No new packages.

**NEEDS CLARIFICATION** (resolved in `research.md`): how two links to `Accounts` are cleared on account delete given SQL Server cascade-path limits (R1); lock order between asset save and account delete (R2); how descriptions are stored, ordered and compared ignoring case (R3); where the account list comes from and what "Name" is (R4).

**Performance Goals**: Constitution defaults.

**Constraints**: Browser and server description rules held equal by parity samples (`src/clutch-web/src/test/*Samples.json`, `tests/Clutch.API.Tests/ParitySamples.cs`). Request stays within the 64 KB asset body limit.

**Scale/Scope**: Assets feature (domain, service, endpoint, persistence, Edit Asset page) plus one change to account delete.

## Constitution Check

*Procedure: `clutch-constitution-check` skill.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only FR-001..FR-011; rule validation in `Domain/Assets` free of HTTP and EF; ownership checks in the Application service; UI only in clutch-web; no matching or profit/loss. | Review | Pass |
| DOT-001 | Yes | .NET 10 unchanged; new server behaviour covered by unit and integration tests. | Build, tests | Pass |
| DOT-002 | Yes | EF Core model, migration and `ExecuteUpdate` for unlinking; provider-backed tests for save round-trip, FK refusal, account delete unlinking and description uniqueness index. | Independent query review, SQL Server integration tests | Pass |
| AUD-001 | Yes | Rule changes appended to the existing `AssetUpdate` text; account delete's `AccountDelete` text names unlinked assets; only new Audit rows are added. | Audit append-only check | Pass |
| ENG-001 | Yes | Unit tests for validator and audit text; integration tests for PUT, ownership, delete unlinking, audit; component tests for the card; e2e for US1/US2; parity samples. | Test tasks, quality gates | Pass |
| OPS-001 | Yes | Logs keep ids and status codes only (no descriptions); migration is additive, Down drops the columns and table (rules lost, recorded in `data-model.md`); seed-check hook runs after implement. | Logging, migration review | Pass |
| SEC-001 | Yes | Existing authorized PUT; account ids accepted only when owned by the caller (FR-008); 64 KB limit unchanged. | Independent security review | Pass |
| SEC-003 | Yes | Descriptions refuse card and labelled account numbers (existing identifier rule); messages never echo the submitted text; descriptions not logged. | Security review | Pass |
| SEC-004 | Yes | Every rule in `data-model.md` enforced in `assetCashFlowRules.ts` and `AssetValidator`/`AssetService`, each server failure keyed by field (`contracts/assets-api.md`); ownership is server-only by nature and the UI offers only listed accounts. | Parity samples, validation tests in UI and server, security review | Pass |
| WEB-001 | Yes | Title Case labels; selects on `FloatingField`; description tag box per `contracts/cash-flow-rules-ui.md` with tags on `Chip`; info on `Tooltip`; keyboard and screen reader use, both themes, panels stack on narrow screens. | Frontend gates, UI compliance checklist | Pass |
| Perf & Observability | Yes | Selects and tags change locally; save keeps the existing pending state and `AssetMetrics` save metrics. | 500 ms feedback, OpenTelemetry metrics | Pass |

N/A: SEC-002 (no secrets).

Style guide sections: §2–3 Layout (card placement, responsive stacking), §4–5 Forms and components (`FloatingField` select and text, `Chip`, `Tooltip`), §6 Tokens, §7–9 Typography, Title Case, focus and accessibility. Gate: every item in `clutch-ui-style/references/compliance-checklist.md`. No list or table is added or changed: description tags are chips, Valuations is untouched (§12 not touched).

**Post-design re-check**: Pass; no violations.

## Project Structure

### Documentation (this feature)

```text
specs/055-asset-account-links/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── assets-api.md
│   └── cash-flow-rules-ui.md
└── tasks.md
```

### Source Code (files this feature touches)

```text
src/Clutch.API/
├── Domain/Assets/
│   ├── Asset.cs                        # rule properties, SetCashFlowRules
│   ├── AssetIncomeDescription.cs       # NEW child entity
│   ├── AssetValidator.cs               # rule fields in candidate, valid asset and checks
│   └── AssetAuditText.cs               # rule changes in Updated
├── Application/Assets/
│   ├── AssetContracts.cs               # AssetDetailResponse rule fields
│   └── AssetService.cs                 # PUT: ownership check, apply rules, FK refusal mapping
├── Application/Accounts/AccountService.cs   # DeleteAsync clears asset links, audit text
├── Api/Endpoints/AssetEndpoints.cs     # read rule fields on PUT
└── Infrastructure/Persistence/
    ├── AppDbContext.cs                 # columns, FKs (NO ACTION), child table, indexes
    └── Migrations/<timestamp>_AssetCashFlowRules.cs (+ Designer, snapshot)

tests/Clutch.API.Tests/
├── Unit/Assets/                        # validator rules, audit text
├── Integration/Assets/                 # save round-trip, ownership, uniqueness, audit
├── Integration/Accounts/DeleteAccountTests.cs   # links cleared, assets kept
└── ParitySamples.cs                    # read assetIncomeDescriptionSamples.json

src/clutch-web/src/
├── features/assets/
│   ├── CashFlowRules.tsx               # NEW card
│   ├── assetCashFlowRules.ts           # NEW browser rules
│   ├── assetDraft.ts                   # rule fields in draft and input
│   ├── AssetPage.tsx                   # place card between details and Valuations
│   └── api.ts                          # PUT body with rule fields
├── lib/api/schemas.ts                  # AssetDetail / AssetInput rule fields
└── test/assetIncomeDescriptionSamples.json   # NEW parity samples
src/clutch-web/e2e/                     # Cash Flow Rules scenarios; style-guide state
```

**Structure Decision**: Existing layout, following sibling files.

## Complexity Tracking

User-approved on 2026-12-06 ("match the image and update the style guide"): the vertical divider and bordered tag box need the `hairline-l` and `hairline` utilities, and the tag box is the `components/ui/tag-field.tsx` primitive; `clutch-ui-style` references updated.


