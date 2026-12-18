# Validation: Budget Review and Allocation (071)

Final gate run: 2026-12-12, after the Phase 9 (Convergence) changes and the touch-target fix. It replaces the earlier
results. The query, migration and security reviews were separate passes over the code by the
implementing agent, not by a second reviewer. The touch-target fix changed only UI classes, tests
and documents, so it touched nothing the query or migration reviews cover.

## Query review (DOT-002)

Reviewed from the EF-generated SQL (command logging) for the month summary, transaction list,
budget set and clear, and allocation.

- [x] Query shape: flat projections, filtering on the server, no client evaluation of data sets.
- [x] Generated SQL: the month summary is one `GROUP BY CategoryNodeId` over `Transactions` joined to `Accounts`, plus the owner's category tree and one budgets join. Allocation is one select, one Audit insert per changed row and one update per row in a single `SaveChanges`.
- [x] Indexing: the month reads use `Transactions (AccountId, TransactionDate, Sequence)`; `IX_Transactions_CategoryNodeId`; a budget is found by the unique `IX_CategoryBudgets_CategoryNodeId` (one budget per category).
- [x] Round-trips: no per-row lookups.
- [x] Bottlenecks: none outstanding.
- [x] No Audit row is updated or deleted.

## Migration review (`BudgetReviewAllocation`)

`BudgetPerCategory` was folded into it before release (T080), so no released migration deletes
rows or drops a column.

- [x] Data loss: additive only (nullable `Transactions.CategoryNodeId`, new `CategoryBudgets`).
- [x] Rollback: `Down` drops the foreign key, index, column and `CategoryBudgets`. Allocations and budgets are lost; nothing else. Covered by `BudgetReviewAllocationMigrationTests`.
- [x] Audit stays append-only.
- A database that had applied both earlier migrations already has this schema and shows the merged one as applied; its leftover `BudgetPerCategory` history row is ignored by EF. A database that had applied only the first would need to be rolled back and migrated again.
- `.\.specify\tools\test-seed-data.ps1`: PASS.

## Security review (SEC-001..004)

- [x] Authorisation: the endpoint group requires it; every query is scoped to the owner; another owner's ids return 404 and change nothing (tested).
- [x] CSRF: the `/api` anti-forgery middleware covers the PUT and DELETE endpoints.
- [x] Validation: month, category, amount, selection size and a 32 KiB body limit are enforced on the server. The amount rules now judge the same text in the browser and on the server (`budgetAmountSamples.json`); the gap is recorded as fixed in `specs/vulnerability-roadmap.md`.
- [x] Errors: only a destination or category deleted during a save returns 404; other save failures return a 500 with no detail and are logged redacted (tested).
- [x] Logging: no descriptions or amounts.
- [x] No unsafe HTML or new network calls in the new components; `Checkbox` and `Popover` use the existing `@base-ui/react` dependency.
- [x] Dependencies: `dotnet list package --vulnerable --include-transitive` none; `npm audit --omit=dev` 0 vulnerabilities.

## UI compliance checklist (WEB-001, FR-024)

| Item | Result | Evidence |
|---|---|---|
| Only tokens used | Pass | Lint |
| No borders or divider lines on layout containers | Pass | Lint; hairline utilities only. The summary panel's `hairline` outline holds the budget controls |
| Transitions within the allowed set; reduced motion | Pass | Lint; the popover fade is covered by the global reduced-motion rule |
| Surface hierarchy | Pass | Screenshots in both themes: canvas, content, card, raised |
| Built from existing primitives and variants | Pass | `ListCard` gained a `nested` variant; `Checkbox` and `Popover` are new Base UI primitives. The picker listbox and category pill are approved list differences |
| Cards | Pass after fix | The two lists inside the detail card overrode `Card` padding and the Transactions title was hand-built; now `ListCard nested` and `CardHeader`. The overview and breakdown have no card title: the page heading and column header name them |
| Floating labels | Pass, recorded difference | "Filter Categories" is a search box with a placeholder (plan.md Complexity Tracking) |
| Title Case labels; sentence case body text | Pass after fix | The move toast and progress text were in Title Case; now sentence case |
| %, $ and whole-number fields use the shared field | Pass | Monthly Budget uses `FormattedNumberField` |
| Numbers right aligned | Pass | Lint, component tests; summary figures are displayed values |
| Navigation expand and collapse unchanged | Pass | `navigation.spec.ts` |
| No pure black surface or pure white text | Pass | Style-guide tests |
| Both themes verified (screenshots) | Pass | Overview, detail with a selection, and picker viewed in Light and Dark |
| WCAG 2.2 AA (axe) and contrast | Pass | Style-guide tests |
| Visible focus ring | Pass | Style-guide tests |
| Status not by colour alone | Pass | "over/under budget", "Up/Down" text, category names in pills |
| Lists: structure, header, rows, cells, footer | Pass | Shared list parts; component tests |
| Lists: pinned scrolling | Pass | `pinnedLists` in `style-guide.spec.ts` |
| Lists: edit and remove, loading, error, empty | Pass | No edit or delete actions; shared loading and error states; one-sentence empty state |
| Lists: differences from §12 approved | Pass | plan.md Complexity Tracking |

No currency code is shown; amounts render with `$` only.

Style guide §5 (40x40px touch targets, not a checklist item): the checkboxes, category pills,
picker options, breadcrumb buttons and clickable rows now meet it, measured by
`budget-review.spec.ts`.

## Verification

`node scripts/affected-tests.mjs --run`: coverage map, agent configuration sync, script tests,
.NET build, web build, lint, related unit tests, all .NET tests, mocked-API browser specs, style
guide (all) and real-API browser specs all PASSED. Nothing was waived.
