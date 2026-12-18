# Implementation Plan: Single Currency

**Branch**: `072-single-currency` | **Date**: 2026-12-13 | **Spec**: [spec.md](spec.md)

## Summary

Remove the currency from accounts and assets end to end. A migration drops `CurrencyCode` from `Accounts` and `Assets`; every amount is validated, stored and written at two decimal places; responses that were split by currency become one set (`contracts/api.md`); the web app formats every amount with `$` and shows no code or name. CSV import keeps both decimal-separator formats and no longer recognises currency codes: an amount field holds a number only (spec FR-008).

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**:

- Schema: drop `Accounts.CurrencyCode`, `Assets.CurrencyCode` and their `CK_*_SupportedCurrency` checks (`data-model.md`).
- API: remove `GET /api/currencies`; drop `currencyCode` from every request and response; flatten per-currency arrays (`contracts/api.md`).
- Domain: `Currency` (code, name, minor units) is removed. What remains:
  - `AmountFormats` (replaces `CurrencyAmountFormatRegistry`): the two separator formats, not keyed by currency, used by import.
- Import: `RemoveCurrencyCode` (`CsvImportParser.cs`) and `withoutCurrencyCode` (`importNumberFormat.ts`) are removed, so a value with a code fails the number read and is refused as `InvalidAmount`. The `currency` field leaves every sample in `src/clutch-web/src/test/importContentSamples.json`; the five `CurrencyMismatch` samples now expect `InvalidAmount`.
  - A single two-decimal precision rule used by transactions, available balances, asset valuations, import and every amount writer (replacing `MinorUnits`).
- Dashboard and balance sheet domain (`CashAtBankDelta`, `NetPosition`, `BalanceSheet`, `Savings`, `AssetNetPosition`) stop grouping by currency; `AssetNetPosition` includes every linked account (spec FR-006).
- Audit text (`AssetAuditText`, account delete, available balance add and delete) names no currency and writes values with two decimals (FR-009). Existing audit rows are untouched.
- Web: `formatCurrencyAmount(amount, locale?)` and `chartAxis.tickFormat()` always use `$` with two decimals; currency selects, currency text and per-currency headings, keys and totals are removed; import validation takes the two amount formats from a constant in `importNumberFormat.ts`, not `/api/currencies`.
- Guidance: `clutch-ui-style/references/lists.md` §12 says totals are "one per currency"; it becomes one total row. Edit the `.claude` copy, then run `.\.specify\tools\sync-agent-config.ps1 -From claude`.
- Style-guide browser baselines (`e2e/style-guide.spec.ts`) that show currency text or per-currency repeats are regenerated.
- Kept on purpose: "currency" meaning a `$` amount (`formatCurrency`, `formatCurrencyAmount`, currency entry controls in WEB-001, the `clutch/numeric-align` rule). These are dollar-amount formatting, not multi-currency.
- No new packages.

**Performance Goals**: Constitution defaults.

**Constraints**:

- Stored amounts are never converted (FR-005). Amounts from former zero-decimal (JPY) data are whole numbers, so they pass the two-decimal rule and show `.00`.
- A client still sending `currencyCode` is not refused: `JsonBody` ignores unknown properties (`src/Clutch.API/Api/Endpoints/JsonBody.cs`).

**Scale/Scope**: About 40 API files, 60 web files and their tests (every match of `currenc` outside migrations); one migration.

## Constitution Check

*Procedure: `clutch-constitution-check` skill.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Removes a feature as specified; grouping changes stay in `Domain/Dashboard`, no HTTP or EF in domain. | Review | Pass |
| DOT-001 | Yes | Existing .NET 10 projects; builds and tests updated for removed types. | Build, tests | Pass |
| DOT-002 | Yes | Column drop via EF migration; dashboard, balance sheet and asset list queries no longer project currency. | Independent query review; provider-backed migration test (sibling of `AssetsMigrationTests.cs`) and endpoint integration tests | Pass |
| AUD-001 | Yes | New audit text omits currency; the migration and code never update or delete `Audit` rows. | Audit append-only check; migration test asserts audit rows unchanged | Pass |
| ENG-001 | Yes | Unit, integration, component and browser tests updated or added for every changed behaviour; selector plan run before commit. | Test tasks, `node scripts/affected-tests.mjs --run` | Pass |
| OPS-001 | Yes | Migration review with rollback plan (`data-model.md`); logging unchanged (no currency in logs). | Migration review | Pass |
| SEC-001 | Yes | Endpoint auth and ownership unchanged; one endpoint removed; import input still validated. | Independent security review | Pass |
| SEC-003 | Yes | Financial amounts keep existing handling; no amounts added to logs or errors. | Security review | Pass |
| SEC-004 | Yes | Two-decimal rule enforced in UI and server for every amount field; import refuses a non-numeric amount the same way in both, held by parity samples; errors name the field (`amount`, `value`, row and field for import). | Validation tests in UI and server, parity test, security review | Pass |
| WEB-001 | Yes | Fields and text removed only; amount entry keeps `FormattedNumberField`; Title Case retained; no new controls. | Frontend gates, UI compliance checklist | Pass |

N/A: SEC-002 (no secrets), Perf & Observability (no new user action or metric; existing metrics carry no currency split — confirm in review).

Style guide sections: §2 (cards on dashboard and balance sheet lose per-currency repeats), §4 (account and asset forms lose the Currency select; amount entry), §5 (charts, stat boxes), §7 (headings), §9 (accessibility of changed pages), §12 (Accounts list loses currency text in rows, Assets list totals become one Total row; both keep the list standard — no deviation planned). Gate: every item in `.claude/skills/clutch-ui-style/references/compliance-checklist.md`.

**Post-design re-check**: Pass. The design adds no unrequested feature, keeps audit rows untouched, and plans no list or card deviation.

## Project Structure

### Documentation (this feature)

```text
specs/072-single-currency/
├── plan.md
├── data-model.md
├── quickstart.md
├── contracts/api.md
└── tasks.md             # /speckit-tasks output
```

No `research.md`: Technical Context had no NEEDS CLARIFICATION.

### Source Code (files this feature touches)

```text
src/Clutch.API/
├── Domain/Shared/Currency.cs                          # removed
├── Domain/Shared/CurrencyAmountFormatRegistry.cs      # → AmountFormats.cs
├── Domain/Accounts/Account.cs, AvailableBalanceValidator.cs
├── Domain/Assets/Asset.cs, AssetValidator.cs, AssetAuditText.cs, Savings.cs
├── Domain/Transactions/Transaction.cs
├── Domain/Budget/CategoryBudget.cs                    # comment "there is no currency" removed
├── Domain/Dashboard/AssetNetPosition.cs, BalanceSheet.cs, CashAtBankDelta.cs, NetPosition.cs
├── Application/Accounts/AccountService.cs
├── Application/Assets/AssetContracts.cs, AssetService.cs
├── Application/AvailableBalances/AvailableBalanceContracts.cs, AvailableBalanceService.cs
├── Application/Dashboard/BalanceSheetService.cs, CashAtBankDeltaService.cs, MonthEndData.cs, PropertiesService.cs
├── Application/Imports/ConfirmImportService.cs, ImportMapping.cs, ImportReviewService.cs
├── Application/Mortgages/PeriodBalanceService.cs
├── Api/Endpoints/AccountEndpoints.cs, AssetEndpoints.cs
├── Infrastructure/Imports/CsvImportParser.cs
└── Infrastructure/Persistence/AppDbContext.cs, Migrations/<timestamp>_SingleCurrency.cs (new)

src/clutch-web/src/
├── lib/formatCurrencyAmount.ts, lib/api/schemas.ts
├── features/accounts/   AccountsPage, AccountDetails, AccountDetailsForm, AvailableBalancesList, TransactionsTable, api.ts, accountDescriptionValidation.ts
├── features/assets/     AssetsPage, AssetPage, AssetForm, AddValuationDialog, CashFlowRules, assetDraft.ts
├── features/balance-sheet/  BalanceSheetPage, BalanceLinesCard, NetPositionTrendChart, AssetAllocationCard, allocationSegments.ts, shareText.ts
├── features/dashboard/  CashAtBankTab, CashAtBank*Chart, AssetCard, AssetNetPositionChart, ChangeBadge, MonthTotals, PositionBoxes, assetCardFigures.ts, chartAxis.ts, netPositionChange.ts, usePlotHeight.ts
├── features/imports/    ImportPage, ImportReviewTable, importContentValidation.ts, importNumberFormat.ts
├── features/mortgages/  AmortizationSchedule, BurnDownChart, LoanDetailsForm, LoanPayoffTimeline, PayoffBoxes, FormattedNumberField, actualBalances.ts
├── features/budget/format.ts
├── test/importContentSamples.json
└── each file's *.test.ts(x) and testSupport

src/clutch-web/e2e/      every spec that mocks or asserts a currency (see the grep in quickstart.md)
tests/Clutch.API.Tests/  Unit and Integration files that mention currency; new SingleCurrencyMigrationTests.cs
.claude/skills/clutch-ui-style/references/lists.md (+ .github copy via sync script)
scripts/affected-tests.json  # only if a file is added or removed in a mapped area
```

**Structure Decision**: Existing layout. `AmountFormats` stays in `Domain/Shared`.

## Complexity Tracking

None.
