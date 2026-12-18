# Implementation Plan: Expense Descriptions

**Branch**: `057-expense-descriptions` | **Date**: 2026-12-06 | **Spec**: [spec.md](spec.md)

## Summary

Give each asset expense account its own ordered list of up to 5 descriptions, mirroring 056's income account descriptions in storage, validation, audit, API and UI. A new child table `AssetExpenseAccountDescriptions` hangs off `AssetExpenseAccounts`; the description rules and the description field in Cash Flow Rules are shared by both sides so they cannot drift (FR-007). The expense note changes to the FR-009 wording.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`), including 056's account lists, save-by-replacement, cascade on account delete and parity samples (`specs/056-asset-multiple-accounts/`).

**Feature-specific changes**:
- Schema: new table `AssetExpenseAccountDescriptions` (`data-model.md`); migration `AssetExpenseAccountDescriptions` creates it, with no carry-over (spec edge case "Existing assets").
- API: `ExpenseAccount` gains `descriptions` in `AssetDetail` and the PUT body of `/api/assets/{id}`; no new endpoints (`contracts/assets-api.md`).
- Domain: one description rule set used for both sides (`AssetValidator.ValidateDescriptions` already takes the list key; the limits move to one shared constant pair). Expense candidates and valid rules carry descriptions like income.
- Account delete: no code change; descriptions go with the expense entry by cascade (056 research R1). Only the comment in `AccountService.DeleteAsync` changes.
- UI: the income description field becomes one component used by both panels (`contracts/cash-flow-rules-ui.md`); `EXPENSE_NOTE` text changes.
- No new packages.

**Performance Goals**: Constitution defaults.

**Constraints**: Browser and server rules held equal by the parity samples (`src/clutch-web/src/test/assetCashFlowRuleSamples.json`, `tests/Clutch.API.Tests/ParitySamples.cs`). Worst case (5 × 5 descriptions of 100 characters on each side, plus valuations) must stay within `AssetEndpoints.MaximumRequestBytes` (64 KiB); an integration test sends it.

**Scale/Scope**: Assets feature (domain, service, endpoint, persistence, Cash Flow Rules card) plus parity samples and seed check.

## Constitution Check

*Procedure: `clutch-constitution-check` skill.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only FR-001..FR-009; rules in `Domain/Assets` free of HTTP and EF; UI only in clutch-web; no transaction matching. | Review | Pass |
| DOT-001 | Yes | .NET 10 unchanged; new behaviour covered by unit and integration tests. | Build, tests | Pass |
| DOT-002 | Yes | EF Core model and migration; provider-backed tests for save round-trip and order, unique indexes, cascade on account delete, migration up and down. | Independent query review, SQL Server integration tests | Pass |
| AUD-001 | Yes | Expense description clauses appended to the existing `AssetUpdate` text (`data-model.md`); only new Audit rows. | Audit append-only check | Pass |
| ENG-001 | Yes | Unit tests for validator and audit text; integration tests for PUT, limits, wrong types, ownership, delete, audit, migration; component tests for the shared field on both panels; e2e for US1/US2; parity samples extended. | Test tasks, quality gates | Pass |
| OPS-001 | Yes | Logs keep ids and status codes only; migration review notes Down drops all expense descriptions; seed-check hook runs after implement. | Logging, migration review | Pass |
| SEC-001 | Yes | Existing authorized PUT and ownership checks per entry; description list over 5 refused before per-item checks; body limit unchanged. | Independent security review | Pass |
| SEC-003 | Yes | Expense descriptions use the same financial identifier rule; messages never echo submitted text; descriptions not logged. | Security review | Pass |
| SEC-004 | Yes | Every expense description rule in `contracts/assets-api.md` enforced in `assetCashFlowRules.ts` and `AssetValidator`, keyed by field, with the same messages as income. | Parity samples, validation tests in UI and server, security review | Pass |
| WEB-001 | Yes | Title Case labels; existing `TagField`, `Tooltip`, `ErrorMessage` reused through one shared component; keyboard and screen reader use, both themes, narrow screens. | Frontend gates, UI compliance checklist | Pass |
| Perf & Observability | Yes | Descriptions change locally; save keeps the existing pending state and `AssetMetrics`. | 500 ms feedback, OpenTelemetry metrics | Pass |

N/A: SEC-002 (no secrets).

Style guide sections: §4–5 Forms and components (`TagField`, `Tooltip`, `ErrorMessage`), §6 Tokens, §7–9 Typography, Title Case, focus and accessibility, §12 Lists (056's approved difference unchanged; no new list). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

**Post-design re-check**: Pass.

## Project Structure

### Documentation (this feature)

```text
specs/057-expense-descriptions/
├── plan.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── assets-api.md
│   └── cash-flow-rules-ui.md
└── tasks.md
```

No `research.md`: Technical Context had no open unknowns.

### Source Code (files this feature touches)

```text
src/Clutch.API/
├── Domain/Assets/
│   ├── Asset.cs                          # shared description limits; SetCashFlowRules compares expense descriptions
│   ├── AssetExpenseAccount.cs            # Descriptions, OrderedDescriptions
│   ├── AssetExpenseAccountDescription.cs # NEW
│   ├── AssetIncomeAccount.cs             # limit moves to the shared constant
│   ├── AssetValidator.cs                 # ExpenseAccountCandidate, ValidExpenseAccount; shared description rules
│   └── AssetAuditText.cs                 # expense description clauses
├── Application/Assets/
│   ├── AssetContracts.cs                 # ExpenseAccountResponse.Descriptions
│   └── AssetService.cs                   # ThenInclude expense descriptions; audit snapshot
├── Application/Accounts/AccountService.cs   # comment only
├── Api/Endpoints/AssetEndpoints.cs       # read expenseAccounts[i].descriptions
└── Infrastructure/Persistence/
    ├── AppDbContext.cs                   # new table, keys, indexes
    └── Migrations/<timestamp>_AssetExpenseAccountDescriptions.cs (+ Designer, snapshot)

tests/Clutch.API.Tests/
├── Unit/Assets/AssetValidatorTests.cs, AssetAuditTextTests.cs, AssetEditTests.cs
├── Integration/Assets/AssetUpdateTests.cs, AssetWrongTypeTests.cs, AssetEditLeaseTests.cs
├── Integration/Accounts/DeleteAccountTests.cs
├── Integration/Persistence/AssetExpenseAccountDescriptionsMigrationTests.cs   # NEW
└── ParitySamples.cs

src/clutch-web/src/
├── features/assets/
│   ├── CashFlowRules.tsx                 # shared AccountDescriptions field on both panels; EXPENSE_NOTE
│   ├── assetCashFlowRules.ts             # expense description rules
│   ├── assetDraft.ts                     # one entry draft type with descriptions; draftRules sends them
│   ├── AssetPage.tsx                     # only if re-keying needs it (already list-generic)
│   ├── testSupport.tsx                   # fixtures
│   └── CashFlowRules.test.tsx, AssetPage.test.tsx, assetDraft.test.ts
├── lib/api/schemas.ts                    # expenseAccounts[].descriptions
└── test/assetCashFlowRuleSamples.json    # expense description cases
src/clutch-web/e2e/assets.spec.ts, style-guide.spec.ts
```

**Structure Decision**: Existing layout, following sibling files. Mirrors `AssetIncomeAccountDescription` rather than one shared table, keeping each link table's cascade path simple (056 research R1).

## Complexity Tracking

None.
