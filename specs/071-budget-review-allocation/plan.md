# Implementation Plan: Budget Review & Manual Transaction Allocation

**Branch**: `071-budget-review-allocation` | **Date**: 2026-12-12 | **Spec**: [spec.md](spec.md)

## Summary

Add a Budget page (left navigation, between Dashboard and Accounts) that reviews one month's outgoing
spend per category, drills down the existing category tree, and reallocates transactions singly or in
bulk. Transactions gain a nullable category; a new Category Budget table holds one amount per category,
applying to every month. The API returns the whole month's tree of totals in one read, so every total, count and
summary on the page derives from one query that is refetched after each change.

## Technical Context

**Baseline**: The existing stack and settled decisions in the code (see `.specify/docs/code-index.md`).

**Feature-specific changes**:

- Schema: `Transactions.CategoryNodeId` (nullable, FK, `ON DELETE SET NULL`); new `CategoryBudgets`
  table. One migration. Fields and constraints: [data-model.md](data-model.md).
- Endpoints under `/api/budget-review`: month summary, transaction list, allocation (single and bulk),
  set and clear budget. Shapes: [contracts/api.md](contracts/api.md).
- UI: new `features/budget/` page, Budget nav item, category picker dialog. Shapes and behaviour:
  [contracts/ui.md](contracts/ui.md).
- Metrics: `BudgetReviewMetrics` (outcome counter and duration histogram for allocate and budget
  writes), added to `TelemetryMeters.Names`.
- No new packages.

**Performance Goals**: Constitution defaults.

**Constraints**:

- Single currency (FR-024): amounts from every account are summed as they are; the UI formats with a
  fixed internal code that renders `$` (`formatCurrencyAmount`, `narrowSymbol`) and never shows a code.
- Concurrency: last change wins for allocations and budgets (spec Assumptions); no version check.
- Bulk allocation is one database transaction, all or none (FR-015); at most 500 transactions per
  request, with its own request body limit.

**Scale/Scope**: One user's month of transactions across all accounts; the transaction list for a
category is month-bounded and returned whole (no paging).

## Constitution Check

*Procedure: `clutch-constitution-check` skill.*

| ID | Applies | How the plan complies | Gate / evidence | Status |
|----|---------|-----------------------|-----------------|--------|
| ARC-001 | Yes | Rollup and validation in `Domain/Budget/`, use cases in `Application/Budget/`, HTTP in `Api/Endpoints/`; no mockup extras built (spec Assumptions). | Review | PASS (design) |
| DOT-001 | Yes | .NET 10 code with unit tests for rollup, budget validation and month parsing. | Build, tests | PENDING |
| DOT-002 | Yes | EF Core only; month aggregate query, allocation update and budget upsert reviewed; SQL Server integration tests for rollup, set-null on category delete, cascade of budgets, all-or-none bulk. | Independent query review, provider-backed integration tests | PENDING |
| AUD-001 | Yes | One `Audit` row per changed transaction allocation and per budget set or clear, added in the same `SaveChanges`; no updates or deletes of audit rows. | Audit append-only check | PENDING |
| ENG-001 | Yes | Unit, integration, component and browser tests per story; coverage map (`scripts/affected-tests.json`) gains the new API area, web feature and browser spec. | Test tasks, quality gates | PENDING |
| OPS-001 | Yes | Structured, redacted error logging in the services; migration adds a nullable column and a new table, rollback is `Down` (drops both; allocations and budgets are lost, nothing else). | Logging, health checks, migration review | PENDING |
| SEC-001 | Yes | All endpoints `RequireAuthorization`; every transaction and category is checked against the caller's ownership (FR-021); not-owned is indistinguishable from not-found. | Independent security review | PENDING |
| SEC-003 | Yes | Logs carry ids and outcomes only, never descriptions or amounts; ProblemDetails name fields without internals. | Security review | PENDING |
| SEC-004 | Yes | Budget amount, month, category id and transaction ids validated on the server (`JsonBody`/`QueryValue`, field-named ProblemDetails) and the budget amount in the UI with the shared currency field; browser rules mirror server rules via a `*Samples.json` parity file. | Validation tests in UI and server, security review | PENDING |
| WEB-001 | Yes | Built from primitives (`Card`, `list.tsx`, `dialog.tsx`, `FormattedNumberField`, stat boxes); Title Case; WCAG 2.2 AA; list differences approved below. | Frontend gates, UI compliance checklist | PENDING |
| Perf & Observability | Yes | Pending state on every action within 500 ms; `BudgetReviewMetrics` with descriptions (checked by `MetricDescriptionTests`). | 500 ms feedback, OpenTelemetry metrics | PENDING |

N/A: SEC-002 (no secrets or configuration added).

**Style guide sections**: §2 and §3 (page, cards, side navigation), §4 and §5 (currency field, buttons,
stat boxes, dialog, toasts, selection tint), §6 (tokens), §7–§9 (Title Case, motion, accessibility),
§12 (overview, breakdown and transaction lists). Gate: every item in
`clutch-ui-style/references/compliance-checklist.md`.

**Lists**: the category overview, the subcategory breakdown and the transaction list follow §12 except
the approved differences in Complexity Tracking.

## Project Structure

### Documentation (this feature)

```text
specs/071-budget-review-allocation/
├── plan.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── api.md
│   └── ui.md
└── tasks.md             # /speckit-tasks output
```

No `research.md`: Technical Context had no NEEDS CLARIFICATION.

### Source Code (files this feature touches)

```text
src/Clutch.API/
├── Domain/Transactions/Transaction.cs              # CategoryNodeId, Allocate()
├── Domain/Budget/CategoryBudget.cs                 # new entity
├── Domain/Budget/BudgetAmountValidator.cs          # new
├── Domain/Budget/BudgetMonth.cs                    # new: parse/format yyyy-MM, month bounds
├── Domain/Budget/MonthlyCategoryTotals.cs          # new: rollup over the tree
├── Application/Budget/BudgetReviewService.cs       # new: month summary, transaction list
├── Application/Budget/AllocationService.cs         # new: single and bulk allocate, audit
├── Application/Budget/CategoryBudgetService.cs     # new: set, clear, audit
├── Application/Budget/BudgetReviewMetrics.cs       # new
├── Application/TelemetryMeters.cs                  # add meter
├── Api/Endpoints/BudgetReviewEndpoints.cs          # new
├── Api/Endpoints/RequestBodyLimit.cs               # allocation body limit
├── Program.cs                                      # register services, map endpoints
└── Infrastructure/Persistence/
    ├── AppDbContext.cs                             # mapping
    └── Migrations/<timestamp>_BudgetReviewAllocation.cs

tests/Clutch.API.Tests/
├── Unit/Budget/                                    # rollup, month, amount validator
└── Integration/Budget/                             # endpoints against SQL Server

src/clutch-web/
├── src/App.tsx                                     # Budget nav item and page state
├── src/lib/api/schemas.ts                          # response schemas
├── src/features/budget/
│   ├── BudgetPage.tsx                              # month selector, overview or detail
│   ├── MonthSelector.tsx
│   ├── CategoryOverviewCard.tsx
│   ├── CategoryDetail.tsx                          # path, summary, breakdown, transactions
│   ├── CategorySummaryBoxes.tsx                    # stat boxes + budget field
│   ├── BreakdownCard.tsx
│   ├── BudgetTransactionsCard.tsx                  # selection, bulk bar, category pill
│   ├── budgetTree.ts                               # path, breakdown entries from summary
│   ├── budgetValidation.ts                         # amount rules (UI side of SEC-004)
│   ├── api.ts
│   └── *.test.ts(x)
├── src/test/budgetAmountSamples.json               # parity samples
└── e2e/budget-review.spec.ts                       # + style-guide.spec.ts pinnedLists/states

scripts/affected-tests.json                         # coverage map entries
```

**Structure Decision**: Existing layout, following sibling files (`Dashboard`/`BalanceSheet` for the
month read, `CategoryNodeService` for tree handling, `features/balance-sheet` for the page).

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| §12 difference, `budget/BudgetTransactionsCard.tsx`: a first column of row checkboxes with a select-all checkbox in the header, and a bulk bar above the table ("N Selected", the category pill). Approved 2026-12-12: "Approve both (Recommended)". | FR-015 bulk allocation. | Single-row only would not meet FR-015 / SC-003. |
| §12 difference, `budget/BudgetTransactionsCard.tsx`: there is no Actions column: the Category cell is a colour-coded pill (status tones by top-level category; Unallocated neutral) that is itself the dropdown trigger for the category picker popover, as in `references/category-detail-mockup.webp` and `category-picker-mockup.png`. Approved 2026-12-12 (the earlier icon button was replaced on the user's direction the same day). | FR-014, SC-002. | Bulk-only reallocation needs more actions than SC-002 allows. |
| §12 difference, `budget/CategoryOverviewCard.tsx` and `budget/BreakdownCard.tsx`: a row with a category is clickable as a whole, with pointer and `hover` tint, in place of an Edit button column; the parent's own-spend entry is not clickable (FR-009). Approved 2026-12-12: "Whole row clickable". | FR-010, SC-001. | — (user's choice) |
| §12 difference, `budget/CategoryPicker.tsx`: a filterable `listbox` of every category in tree order, indented by depth, Unallocated first; arrow keys move, Enter applies, the current allocation has the `selected` tint; no table, header or pinned scrolling. Approved 2026-12-12: "Approve listbox". | FR-014, SC-002: pick a destination in one step. | — (user's choice) |
| §4 difference, `budget/CategoryPicker.tsx`: "Filter Categories" is a search box with a placeholder and an accessible name, not a floating-label field. | The category picker mockup; it filters the listbox and is not a form field that is saved. | A floating label would take a second line in a small popover. |
| §5 difference, `budget/CategorySummaryBoxes.tsx`: one hairline-outlined panel of four divided figures over a progress bar, not the stat boxes of `PayoffBoxes.tsx`. | FR-008 requires the format of the category detail mockup. | Separate stat boxes would not meet FR-008. |
