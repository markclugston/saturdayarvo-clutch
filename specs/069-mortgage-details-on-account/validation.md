# Validation: Mortgage Details On The Account Screen

Run on 2026-12-11 against the final code. Whole-project test runs were skipped by user decision (only affected tests were run).

## Rerun after Convergence (T053–T055), 2026-12-11

Changes: the 404 problem from the account mortgage routes is now "Account not found." / "The account does not exist or is not available to this user." (asserted in `AccountMortgageSaveTests`); `CurrentInterestRate.tsx` renamed `InterestRatesControl.tsx`; comments that named the withdrawn remove action or Current Interest Rate display corrected. Every gate reran on the final code:

| Gate | Result |
|---|---|
| `dotnet build saturdayarvo-clutch.slnx` | Passed, 0 errors |
| Affected .NET classes (Mortgage*, DeleteAccount, MetricDescription, QueryValue, NameKey, PeriodBalance; Docker SQL Server included) | 281 passed, 0 failed |
| `dotnet list package --vulnerable --include-transitive` | No vulnerable packages |
| `dotnet ef migrations has-pending-model-changes` | No pending changes |
| `npm run lint` | Passed |
| Vitest `src/lib/api src/features/mortgages src/features/accounts src/features/dashboard` | 44 files, 988 tests passed |
| `npm run build` (includes `tsc`) | Passed |
| `npm audit --omit=dev` | 0 vulnerabilities |
| Playwright `style-guide.spec.ts` (`playwright.style-guide.config.ts`), `-g` mortgages-, account-, Mortgages layout, mortgages schedule, transactions card, System theme | 192 passed |
| Playwright `mortgages.spec.ts`, `accounts-delete.spec.ts` (`playwright.integration.config.ts`, Docker, real API) | 9 passed |

The first run's tables below are kept for history.

## Gates

| Gate | Result |
|---|---|
| `dotnet build saturdayarvo-clutch.slnx` | Passed, 0 warnings, 0 errors |
| `dotnet list package --vulnerable --include-transitive` | No vulnerable packages |
| `dotnet ef migrations has-pending-model-changes` | No pending changes |
| Affected .NET classes (Mortgage*, DeleteAccount, MetricDescription, QueryValue, NameKey, PeriodBalance; Docker SQL Server included) | 281 passed, 0 failed |
| `npm run lint` | Passed |
| `npx tsc --noEmit` (app and node configs) | Passed |
| Vitest, `related` to every changed source file | 49 files, 1112 tests passed (whole mortgages, accounts, lib, dashboard folders) |
| `npm run build` | Passed |
| `npm audit --omit=dev` | 0 vulnerabilities |
| Playwright `navigation.spec.ts`, `error-boundary.spec.ts` (`playwright.config.ts`) | 46 passed |
| Playwright `mortgages.spec.ts`, `accounts-delete.spec.ts` (`playwright.integration.config.ts`, Docker, real API) | 9 passed |
| Playwright `style-guide.spec.ts` (`playwright.style-guide.config.ts`), scenarios `mortgages-*`, `account-*`, Mortgages layout, mortgages schedule, transactions card, System theme; `STYLE_SCREENSHOTS=1`, snapshots refreshed | 184 passed, re-verified after snapshot refresh |

## Reviews

- **T047 Independent query review** (`MortgageService`): list is two queries (accounts with a complete-details filter, then all rate changes by `IN`), no N+1; reads use `AsNoTracking` and project only needed columns; every query filters by `OwnerUserId`; save and remove use one conditional `ExecuteUpdateAsync` on `MortgageVersion`; rate changes replaced by `ExecuteDelete` + insert inside the same transaction; unique index `(AccountId, EffectiveDate)` supports the existence subquery and the per-account reads. No audit row is updated or deleted.
- **T048 Migration review** (`MortgageDetailsOnAccount`): data-loss risk is deliberate and audited: only the earliest-created mortgage per account is carried, every other mortgage (and any unlinked one) is dropped with one `MortgageDiscard` Audit row naming the reason. Rollback: `Down` recreates one mortgage per account that has details (name = description cut to 100, clash resolved with the account id) and moves rate changes back, but discarded mortgages are not restorable; restore from the pre-deploy backup if they matter. The Audit table is only inserted into (append-only, AUD-001). Migration tests cover copy, discard, audit rows, empty database, check constraint and down restore.
- **T049 Security review** (SEC-001/003/004): all routes `RequireAuthorization`; every query and update filters by the signed-in owner and a foreign account is 404; no amounts, balances or rates in logs or metrics (ids and status only); the same validator rules run in the browser and on the server, without name and account; version required on save and remove; ProblemDetails responses carry no internals. No findings.
- **T051**: domain/application/API placement unchanged (ARC-001); save and remove feedback is local state plus one request, no polling; `MetricDescriptionTests` included in the .NET run.

## UI compliance (T050)

Mortgage Details group (no Remove or Cancel button; Interest Rates and Save share the Payment Frequency line) and Mortgages cards follow the existing tokens and primitives (lint rule `clutch/style-tokens` clean); Title Case labels; `FormattedNumberField` for the balance and duration; the shared `DeleteDialog` for removal; toasts for save and remove. Axe checks (WCAG 2.2 AA) in Light and Dark pass in the integration journeys and in the style-guide scenarios. The Burndown chart keeps its standard size (two-on-one-screen requirement withdrawn by the user); the Schedule view stacks the cards. No horizontal scroll at 320 px.

## Quickstart (T052)

Every row of the quickstart outcomes table is covered by the runs above. The seed script check (`.\.specify\tools\test-seed-data.ps1`) belongs to the `seed-check` hook; `testdata/seed-data.sql` has no mortgage references.
