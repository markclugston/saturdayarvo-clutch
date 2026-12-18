# Implementation Plan: Mortgage Details On The Account Screen

**Branch**: `069-mortgage-details-on-account` | **Date**: 2026-12-11 | **Spec**: [spec.md](spec.md)

## Summary

Mortgage details move from the `Mortgages` table onto `Accounts` (nullable columns plus a mortgage version), and interest rate changes re-key from mortgage to account. A migration carries each linked mortgage (earliest created per account) across, discards the rest and audits each discard. The account screen gains a Mortgage Details group (the existing details form without Name and Mortgage Account) between the description group and the transactions row; the Mortgages dashboard tab drops its tabs and form and shows one titled Amortization Schedule card per account with complete details.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**:

- Schema: `Accounts` gains mortgage columns and `MortgageVersion`; `MortgageInterestRateChanges` re-keys to `AccountId`; `Mortgages` is dropped. See [data-model.md](data-model.md).
- Endpoints: `GET`/`PUT /api/accounts/{accountId}/mortgage`; `GET /api/mortgages` returns the complete mortgage accounts; `POST /api/mortgages`, `PUT`/`DELETE /api/mortgages/{id}` are removed; `GET /api/mortgages/period-balances` is unchanged. See [contracts/mortgage-api.md](contracts/mortgage-api.md).
- UI: Mortgage Details group on the account screen; Mortgages tab becomes a stack of titled cards. See [contracts/mortgage-ui.md](contracts/mortgage-ui.md).
- No new packages.

**Performance Goals**: Constitution defaults.

**Constraints**:

- The mortgage version is checked by a conditional update on `MortgageVersion`, not an EF concurrency token on `Account`, so description edits and imports never fail on a mortgage save (data-model.md).
- The migration's data move is SQL inside the migration and must keep every kept mortgage's values and rate changes exactly (SC-001).
- Burndown view: each card's chart keeps its standard size (`BurnDownChart.tsx`, `lg:min-h-96` unchanged); cards stack and the page scrolls (user, 2026-12-11). Schedule view keeps the list standard (§12, `usePinnedList`) per card; no list deviation (user, 2026-12-11).
- The Mortgage Details group is the only unsaved-changes source on the account screen (`UnsavedChangesProvider` holds one flag).

**Scale/Scope**: One mortgage per account; up to 60 rate changes each (unchanged). Touches mortgages and accounts API, one migration, two web features.

## Constitution Check

*Procedure: `clutch-constitution-check` skill.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only the spec's changes; mortgage rules stay in `Domain/` (validator, account mortgage methods), endpoints stay thin, UI in clutch-web. | Review | Pass |
| DOT-001 | Yes | Existing .NET 10 projects; mortgage unit and integration tests updated. | Build, tests | Pass |
| DOT-002 | Yes | EF Core migration and queries only; save/remove/list and the data move get provider-backed SQL Server tests. | Independent query review, migration integration tests | Pass |
| AUD-001 | Yes | Save, remove and each upgrade discard add `Audits` rows only; no audit row is updated or deleted. | Audit append-only check; audit integration tests | Pass |
| ENG-001 | Yes | Test tasks for every changed behaviour (server, migration, components, e2e); gates rerun after any later change. | Test tasks, quality gates | Pass |
| OPS-001 | Yes | Existing structured logs and `MortgageMetrics` kept on the new operations; migration has a review and a rollback note (data-model.md). | Logging, migration review | Pass |
| SEC-001 | Yes | Endpoints require auth; every read and write filters by owner; a foreign account returns 404 like an unknown one. | Independent security review | Pass |
| SEC-003 | Yes | Mortgage amounts are not logged (ids only, as today) and never appear in error responses. | Security review | Pass |
| SEC-004 | Yes | Name and account rules are removed from both the browser (`loanDraft.ts`) and the server (`MortgageValidator.cs`) together; every other rule is unchanged in both. | Validation tests in UI and server, security review | Pass |
| WEB-001 | Yes | Built from existing primitives and the delete dialog; Title Case labels; formatted number fields reused. | Frontend gates, UI compliance checklist | Pass |
| Perf & Observability | Yes | Save and remove show progress (existing button states); existing mortgage meter reused, no new metric. | 500 ms feedback, metric description test | Pass |

N/A: SEC-002 (no secrets touched).

Style guide sections: §2–3 (cards on the account screen and dashboard tab), §4–5 (fields, buttons, chart), §7–9 (Title Case, focus, contrast), §12 (Amortization Schedule list keeps the standard pinned scrolling; empty state). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

List: the Amortization Schedule list is unchanged and follows §12; no deviation planned.

Post-design re-check: Pass (data-model and contracts add no violations).

## Project Structure

### Documentation (this feature)

```text
specs/069-mortgage-details-on-account/
├── plan.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── mortgage-api.md
│   └── mortgage-ui.md
└── tasks.md             # /speckit-tasks output
```

### Source Code (files this feature touches)

```text
src/Clutch.API/
├── Domain/Accounts/Account.cs                       # mortgage fields, SaveMortgage/RemoveMortgage
├── Domain/Mortgages/Mortgage.cs                     # removed
├── Domain/Mortgages/InterestRateChange.cs           # MortgageId -> AccountId
├── Domain/Mortgages/MortgageValidator.cs            # drops Name and AccountId
├── Application/Mortgages/MortgageService.cs         # per-account get/save/remove, list complete
├── Application/Accounts/AccountService.cs           # DeleteAsync: details go with the account
├── Api/Endpoints/MortgageEndpoints.cs               # new routes, removed routes
└── Infrastructure/Persistence/
    ├── AppDbContext.cs
    └── Migrations/<timestamp>_MortgageDetailsOnAccount.cs (+ Designer, snapshot)

tests/Clutch.API.Tests/
├── Unit/Mortgages/MortgageValidatorTests.cs, MortgageTests.cs (-> account mortgage tests)
├── Integration/Mortgages/*                           # rewritten for account routes
└── Integration/Persistence/MortgageDetailsOnAccountMigrationTests.cs

src/clutch-web/src/
├── lib/api/schemas.ts
├── features/mortgages/api.ts, loanDraft.ts, LoanDetailsForm.tsx, MortgagesPage.tsx,
│   LoanPayoffTimeline.tsx, BurnDownChart.tsx
├── features/mortgages/AccountMortgageDetails.tsx      # new: loads and hosts the group
├── features/mortgages/MortgageTabs.tsx (+ test)       # removed
├── features/accounts/AccountDetails.tsx               # places the group
└── e2e/mortgages.spec.ts, e2e/style-guide.spec.ts (+ snapshots)

.specify/docs/code-index.md                                       # mortgage pointers (NameKey row, account delete)
```

**Structure Decision**: Existing layout, following sibling files. The group's components stay in `features/mortgages/` and are placed by `features/accounts/AccountDetails.tsx`.

## Complexity Tracking

None. The user chose (2026-12-11, during /speckit-plan): "on the list take the space needed and push any below amortization schedules down. on the chart it must show two on the screen without a vertical scroll bar" — later withdrawn by the user (2026-12-11): the chart keeps its standard size; the list standard is kept.
