# Implementation Plan: Asset Multiple Accounts

**Branch**: `056-asset-multiple-accounts` | **Date**: 2026-12-06 | **Spec**: [spec.md](spec.md)

## Summary

Replace 055's single income account, single expense account and asset-wide description list with two ordered lists of up to 5 accounts each, where every income account holds its own up to 5 descriptions. Storage moves to two child tables (`AssetIncomeAccounts` with its `AssetIncomeAccountDescriptions`, and `AssetExpenseAccounts`), with a one-off carry-over migration. The rules are still saved, validated and audited through the existing asset PUT and edit lease. Edit Asset repeats today's account select (and, for income, its tag field) once per entry, with add and remove buttons.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`), including 055's rule storage, validation and account-delete unlinking (`specs/055-asset-account-links/`).

**Feature-specific changes**:
- Schema: drop `Assets.IncomeAccountId`, `Assets.ExpenseAccountId` and `AssetIncomeDescriptions`; add `AssetIncomeAccounts`, `AssetIncomeAccountDescriptions`, `AssetExpenseAccounts` (`data-model.md`). One migration `AssetMultipleAccounts` with carry-over (research R2).
- API: `AssetDetail` and the PUT body of `/api/assets/{id}` replace the three rule fields with `incomeAccounts` and `expenseAccounts`; no new endpoints (`contracts/assets-api.md`).
- Account delete: link rows go with the account through the database cascade; audit text unchanged in form (research R1).
- UI: Cash Flow Rules card repeats the account controls per entry (`contracts/cash-flow-rules-ui.md`).
- No new packages. `JsonBody.List` with item `TextList` already names nested wrong-typed fields.

**NEEDS CLARIFICATION** (resolved in `research.md`): how link rows are removed on account delete now that each table has one key to `Accounts` (R1); how the migration carries existing rules over and back (R2); how a save replaces rows under the new unique indexes (R3).

**Performance Goals**: Constitution defaults.

**Constraints**: Browser and server rules held equal by parity samples (`src/clutch-web/src/test/*Samples.json`, `tests/Clutch.API.Tests/ParitySamples.cs`). Worst-case body (5 × 5 descriptions of 100 characters plus valuations) stays within the existing asset body limit.

**Scale/Scope**: Assets feature (domain, service, endpoint, persistence, Edit Asset card) plus account delete.

## Constitution Check

*Procedure: `clutch-constitution-check` skill.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only FR-001..FR-013; rule checks in `Domain/Assets` free of HTTP and EF; ownership in the Application service; UI only in clutch-web; no transaction matching. | Review | Pass |
| DOT-001 | Yes | .NET 10 unchanged; new server behaviour covered by unit and integration tests. | Build, tests | Pass |
| DOT-002 | Yes | EF Core model and migration; provider-backed tests for save round-trip and order, unique indexes, account delete cascade, and migration carry-over up and down. | Independent query review, SQL Server integration tests | Pass |
| AUD-001 | Yes | Rule changes appended to the existing `AssetUpdate` text (`data-model.md`); `AccountDelete` keeps naming unlinked assets; only new Audit rows. | Audit append-only check | Pass |
| ENG-001 | Yes | Unit tests for validator and audit text; integration tests for PUT, limits, ownership, delete, audit, migration; component tests for the card; e2e for US1/US2; updated parity samples. | Test tasks, quality gates | Pass |
| OPS-001 | Yes | Logs keep ids and status codes only; migration review covers the lossy carry-over (FR-013) and lossy Down (research R2); seed-check hook runs after implement. | Logging, migration review | Pass |
| SEC-001 | Yes | Existing authorized PUT; every account id checked as owned by the caller; limits refuse oversized lists before per-item checks; body limit unchanged. | Independent security review | Pass |
| SEC-003 | Yes | Descriptions keep the financial identifier rule; messages never echo submitted text; descriptions not logged. | Security review | Pass |
| SEC-004 | Yes | Every rule in `contracts/assets-api.md` enforced in `assetCashFlowRules.ts` and `AssetValidator`/`AssetService`, each failure keyed by field; ownership is server-only by nature and the UI offers only listed accounts. | Parity samples, validation tests in UI and server, security review | Pass |
| WEB-001 | Yes | Title Case labels; existing `FloatingField` select, `TagField`, `Tooltip` and panel headers reused per entry; add and remove buttons on `Button`; keyboard and screen reader use, both themes, narrow screens. | Frontend gates, UI compliance checklist | Pass |
| Perf & Observability | Yes | Entries change locally; save keeps the existing pending state and `AssetMetrics`. | 500 ms feedback, OpenTelemetry metrics | Pass |

N/A: SEC-002 (no secrets).

Style guide sections: §2–3 Layout (panels, stacking), §4–5 Forms and components (`FloatingField` select, `TagField`, `Button`, `Tooltip`), §6 Tokens, §7–9 Typography, Title Case, focus and accessibility, §12 Lists (approved difference below). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

**Post-design re-check**: Pass; the one §12 difference is approved and recorded below.

## Project Structure

### Documentation (this feature)

```text
specs/056-asset-multiple-accounts/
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
│   ├── Asset.cs                         # IncomeAccounts, ExpenseAccounts; SetCashFlowRules; limits 5/5/5
│   ├── AssetIncomeAccount.cs            # NEW (replaces AssetIncomeDescription.cs)
│   ├── AssetIncomeAccountDescription.cs # NEW
│   ├── AssetExpenseAccount.cs           # NEW
│   ├── AssetIncomeDescription.cs        # REMOVED
│   ├── AssetValidator.cs                # list candidates and rules
│   └── AssetAuditText.cs                # list changes in Updated
├── Application/Assets/
│   ├── AssetContracts.cs                # AssetDetailResponse lists
│   └── AssetService.cs                  # ownership per entry, includes, FK refusal mapping
├── Application/Accounts/AccountService.cs   # DeleteAsync: linked assets from the new tables
├── Api/Endpoints/AssetEndpoints.cs      # read incomeAccounts / expenseAccounts on PUT
└── Infrastructure/Persistence/
    ├── AppDbContext.cs                  # three tables, keys, indexes
    └── Migrations/<timestamp>_AssetMultipleAccounts.cs (+ Designer, snapshot)

tests/Clutch.API.Tests/
├── Unit/Assets/                         # validator, audit text
├── Integration/Assets/                  # round-trip, limits, ownership, audit, wrong types
├── Integration/Accounts/DeleteAccountTests.cs
├── Integration/Persistence/AssetMultipleAccountsMigrationTests.cs   # NEW carry-over up/down
└── ParitySamples.cs                     # read the renamed samples

src/clutch-web/src/
├── features/assets/
│   ├── CashFlowRules.tsx                # repeated entries, add/remove
│   ├── assetCashFlowRules.ts            # list rules
│   ├── assetDraft.ts                    # entry lists in draft, input and change detection
│   ├── AssetPage.tsx                    # error clearing and 400 mapping for the new keys
│   └── testSupport.tsx                  # fixtures
├── lib/api/schemas.ts                   # AssetDetail / PUT body lists
└── test/assetCashFlowRuleSamples.json   # replaces assetIncomeDescriptionSamples.json
src/clutch-web/e2e/assets.spec.ts, style-guide.spec.ts
```

**Structure Decision**: Existing layout, following sibling files.

## Complexity Tracking

| Difference | Approval |
|---|---|
| §12 Lists: the income and expense account entries are not built from `list.tsx` (no column header, row lines or delete confirmation); each entry repeats today's controls with a remove button (`contracts/cash-flow-rules-ui.md`). | 2026-12-06, the user: "keep that as it is today. just repeat the control for the different accounts" |
