# Implementation Plan: Delete Account

**Branch**: `044-delete-account` | **Date**: 2026-12-03 | **Spec**: [spec.md](spec.md)

## Summary

Add `DELETE /api/accounts/{accountId}` and a red Delete Account button at the far right of the Save line on Account Details. In one database transaction, the service locks the owned account row, refuses while one of its imports is Processing, deletes its import reviews, transactions and available balances, clears the link on its mortgages, writes one audit entry, and deletes the account. The page uses the shared delete confirmation and returns to the accounts list on success. No schema change.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**:

- New endpoint `DELETE /api/accounts/{accountId}` in `AccountEndpoints.cs` ([contracts/delete-account-api.md](contracts/delete-account-api.md)).
- `AccountService.DeleteAsync`: execution strategy and `ReadCommitted` transaction, account row locked first with a no-op `ExecuteUpdate` (as `AssetLeaseStore.LockAssetAsync`); children removed with set-based `ExecuteDelete`/`ExecuteUpdate`; steps and order in [data-model.md](data-model.md).
- New `AccountMetrics.cs` (delete count and duration by outcome), meter registered in `Program.cs`; structured logs by account id only.
- New UI `DeleteAccountControl` in `features/accounts/`, placed in the Save line of `AccountDetailsForm.tsx`; `deleteAccount` in `features/accounts/api.ts`; `App.tsx` returns to the accounts list on success ([contracts/delete-account-ui.md](contracts/delete-account-ui.md)).
- No new packages, tables, columns or migrations. The existing `Restrict` foreign keys stay; the service deletes children explicitly.

**Unknowns**: none. Race with an import claim resolved from the code: locking the account's import rows before the Processing check serialises delete and claim, also under read committed snapshot (see [data-model.md](data-model.md) step 1b and Concurrency).

**Performance Goals**: Constitution defaults. Set-based deletes keep one round trip per table however many transactions the account has.

**Constraints**: FR-006 single operation; existing audit rows and CSV file configurations untouched (spec Assumptions).

**Scale/Scope**: One endpoint, one service method, one control on one page.

## Constitution Check

*GATE: passed before Phase 0; re-checked after Phase 1 — no change.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Only the specified delete and unlink; rules in the Application service, HTTP in the endpoint, UI in clutch-web. | Review | Pass |
| DOT-001 | Yes | .NET 10 project unchanged in target; new code builds and is tested. | `dotnet build`, `dotnet test` | Pass |
| DOT-002 | Yes | EF Core only (`ExecuteUpdate`/`ExecuteDelete` in one transaction); delete, unlink, refusal, not-found and rollback covered by SQL Server integration tests. | Independent query review, provider-backed integration tests | Pass |
| AUD-001 | Yes | One `AccountDelete` row added to the Audit table in the same transaction; no audit row is updated or deleted. | Audit append-only check, integration test | Pass |
| ENG-001 | Yes | .NET unit and integration tests, component tests for the control and form line, e2e journey for delete with a linked mortgage. | Test tasks, all quality gates | Pass |
| OPS-001 | Yes | Structured logs (account id, outcome, never description); no migration, so no migration review or rollback plan. | Logging review | Pass |
| SEC-001 | Yes | Endpoint in the authorised group with existing CSRF protection; ownership in the query, foreign or unknown ids return 404. | Independent security review (OWASP, dependencies) | Pass |
| SEC-003 | Yes | Logs and errors carry no account description or amounts; audit text per [data-model.md](data-model.md). | Security review | Pass |
| SEC-004 | Yes | The only input is the route id, typed by the `:guid` constraint; no body is read. No UI-entered data, so no UI validation applies. | Integration test for malformed id, security review | Pass |
| WEB-001 | Yes | TypeScript; `danger` button with `Trash2` icon and Title Case text; shared `DeleteDialog`; focus returns to the button on cancel; WCAG 2.2 AA both themes. | Frontend gates, UI compliance checklist | Pass |
| Perf & Observability | Yes | Button and dialog show "Deleting…" at once and block a second submit; `AccountMetrics` meter. | Component test, metrics unit test | Pass |

N/A: SEC-002 (no secrets).

Style guide sections: §2 (layout of the Save line, wrapping), §4–5 (buttons: `danger` variant, icon with text; dialog), §6 (tokens), §7–9 (Title Case, focus return, contrast, assistive text). Gate: every item in `clutch-ui-style/references/compliance-checklist.md`.

No list or table is added or changed (§12 not applicable; the shared `DeleteDialog` is reused as is).

## Project Structure

### Documentation (this feature)

```text
specs/044-delete-account/
├── plan.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── delete-account-api.md
│   └── delete-account-ui.md
└── tasks.md             # /speckit-tasks output
```

### Source Code (files this feature touches)

```text
src/Clutch.API/
├── Api/Endpoints/AccountEndpoints.cs                 # + MapDelete
├── Application/Accounts/AccountService.cs            # + DeleteAsync
├── Application/Accounts/AccountMetrics.cs            # new
└── Program.cs                                        # + AccountMetrics meter

tests/Clutch.API.Tests/
├── Integration/Accounts/DeleteAccountTests.cs        # new
└── Unit/Accounts/AccountMetricsTests.cs              # new

src/clutch-web/
├── src/features/accounts/api.ts                      # + deleteAccount
├── src/features/accounts/api.test.ts
├── src/features/accounts/DeleteAccountControl.tsx    # new
├── src/features/accounts/DeleteAccountControl.test.tsx  # new
├── src/features/accounts/AccountDetailsForm.tsx      # control in the Save line
├── src/features/accounts/AccountDetailsForm.test.tsx
├── src/features/accounts/AccountDetails.tsx          # passes onDeleted
├── src/App.tsx                                       # onDeleted -> accounts list
├── src/App.test.tsx
├── e2e/accounts-delete.spec.ts                       # new
└── e2e/style-guide.spec.ts                           # Account Details with Delete Account, dialog open
```

**Structure Decision**: Existing layout, following sibling files (`AssetService.DeleteAsync`, `DeleteMortgageControl.tsx`, `e2e/accounts-transaction-delete.spec.ts`).

## Complexity Tracking

None.
