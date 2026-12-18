# Implementation Plan: Account Available Balances

**Branch**: `034-account-available-balance` | **Date**: 2026-11-29 | **Spec**: [spec.md](spec.md)

## Summary

A new `AvailableBalance` entity per account (date, amount in the account currency, one per date) with list, create and delete endpoints that check ownership, validate on the server and write audit records. The Account Details description card gains the available balance date and amount on the line beneath the description, with one Save for both, and an Available Balances list takes one third of the row beside the transactions list (change request, spec Clarifications). Negative amounts are entered through the shared currency field, extended per [research.md](research.md) R1.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**:

- Domain: `AvailableBalance` and `AvailableBalanceValidator` in `Domain/Accounts/` ([data-model.md](data-model.md)).
- Schema: table `AccountAvailableBalances`, one migration ([data-model.md](data-model.md)).
- API: three endpoints under `/api/accounts/{accountId}/available-balances` ([contracts/available-balances.md](contracts/available-balances.md)).
- Application: `AvailableBalanceService` and `AvailableBalanceMetrics` (meter registered in `Program.cs`).
- UI: form card, list, page layout; `FormattedNumberField` gains opt-in `allowNegative` ([contracts/available-balances.md](contracts/available-balances.md), research R1).
- No new packages or settings.

**Unknowns**: ~~How is a negative amount entered when the shared currency field drops `-`?~~ Resolved in [research.md](research.md) R1.

**Performance Goals**: Constitution defaults.

**Constraints**: The entry changes no transaction, balance figure or calculation (spec Assumptions). Currency always comes from the account.

**Scale/Scope**: One entity, one service, one endpoint file, one migration, two components and one shared-field change.

## Constitution Check

*Procedure: `clutch-constitution-check` skill.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Validation is a pure domain rule with no HTTP or EF types; only the requested create, list and delete are built; UI stays in clutch-web. | Review | Pass |
| DOT-001 | Yes | Existing .NET 10 projects, no new targets. | Build, tests | Pass |
| DOT-002 | Yes | New table, owner-filtered queries and unique index via EF Core only; create, duplicate race, list order and delete run against SQL Server. | Independent query review; integration tests in `Integration/Accounts/` | Pending |
| AUD-001 | Yes | `AvailableBalanceCreate` / `AvailableBalanceDelete` rows added to `Audits` in the same save; never updated or deleted. | Audit append-only check, integration tests | Pending |
| ENG-001 | Yes | Unit tests for the validator and `clean`; integration tests for endpoints; component tests for form and list; browser style-guide states. | Test tasks, quality gates | Pending |
| OPS-001 | Yes | Structured error log on failed save or delete (ids only); migration creates a table, rollback drops it, no backfill. | Migration review, logging review | Pending |
| SEC-001 | Yes | All endpoints `RequireAuthorization`, CSRF on writes; ownership joined in every query; foreign entries return 404 like unknown ones. | Independent security review | Pending |
| SEC-003 | Yes | Amounts are financial data: not logged (logs carry ids only), not in error responses; audit text follows the existing transaction-delete precedent. | Security review | Pending |
| SEC-004 | Yes | Every rule in the contract's validation table is enforced in the UI and on the server; 400 errors name each field without implementation detail. | Validation tests in UI and server, security review | Pending |
| WEB-001 | Yes | Built from `Card`, `FloatingField`, shared `FormattedNumberField`, list parts and `DeleteDialog`; Title Case; amounts right aligned; WCAG 2.2 AA. List differences approved (Complexity Tracking). | Lint, typecheck, component and style-guide browser tests, UI compliance checklist | Pending |
| Perf & Observability | Yes | Save and delete show pending state immediately; `AvailableBalanceMetrics` records create and delete outcome and duration. | 500 ms feedback, OpenTelemetry metrics | Pending |

N/A: SEC-002 (no secrets, configuration or integrations).

**Style guide sections**: §2–3 (page layout, cards side by side, stacking), §4–5 (fields, buttons, date and $ entry), §6 (danger token for delete), §7 (Title Case, captions), §8 (no new motion), §9 (accessibility, focus), §12 (list). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

**List standard (§12)**: the Available Balances list uses `ListCard`, list parts, `DeleteButton`, `DeleteDialog`, loading, failure and empty states and pinned scrolling, and is added to `pinnedLists` and the style-guide states. Differences are only the two approved below.

## Project Structure

### Documentation (this feature)

```text
specs/034-account-available-balance/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/available-balances.md
└── tasks.md             # /speckit-tasks output
```

### Source Code (files this feature touches)

```text
src/Clutch.API/
├── Domain/Accounts/AvailableBalance.cs                       # new
├── Domain/Accounts/AvailableBalanceValidator.cs              # new
├── Application/AvailableBalances/AvailableBalanceService.cs  # new: list, create, delete, audit
├── Application/AvailableBalances/AvailableBalanceContracts.cs  # new: request/response records
├── Application/AvailableBalances/AvailableBalanceProblems.cs # new
├── Application/AvailableBalances/AvailableBalanceMetrics.cs  # new
├── Api/Endpoints/AvailableBalanceEndpoints.cs                # new
├── Program.cs                                                # map endpoints, register service and meter
├── Infrastructure/Persistence/AppDbContext.cs                # DbSet and mapping
└── Infrastructure/Persistence/Migrations/<ts>_AddAccountAvailableBalances.cs
tests/Clutch.API.Tests/
├── Unit/Accounts/AvailableBalanceValidatorTests.cs           # new
└── Integration/Accounts/AvailableBalanceTests.cs             # new
src/clutch-web/
├── src/lib/api/schemas.ts (+ schemas.test.ts)
├── src/features/mortgages/FormattedNumberField.tsx (+ test)  # allowNegative
├── src/features/accounts/api.ts (+ api.test.ts)
├── src/features/accounts/useAvailableBalances.ts (+ test)    # new
├── src/features/accounts/AccountDetailsForm.tsx (+ test)     # new: description and available balance, one Save
├── src/features/accounts/AvailableBalancesList.tsx (+ test)  # new
├── src/features/accounts/AccountDetails.tsx (+ test)         # layout
└── e2e/style-guide.spec.ts                                   # states, pinnedLists
```

**Structure Decision**: Existing layout, following sibling files (`Application/Assets/`, `TransactionEndpoints.cs`, `TransactionsTable.tsx`).

## Complexity Tracking

List differences from §12, approved by the user in the feature description on 2026-11-29 (spec Input):

| Difference | Approval (user's words) | Scope |
|---|---|---|
| Entries are added through the date and amount fields beneath the description, saved by that box's single Save, not an "Add Available Balance" button in a heading row. | "join the description and the available balance in to the same group box ... the save button will save the description and available balance details" (change request) | Available Balances list only |
| The list card is one third of the lists row instead of the full content width. | "make the available balance list take 1/3 of the available space on screen" (change request) | Available Balances list only |

No other deviations.
