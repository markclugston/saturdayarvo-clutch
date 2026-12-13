# Quickstart: 073 Budget Month Arrows, Heading And Breadcrumb

Run from the repository root.

## Validate

```powershell
node scripts/affected-tests.mjs --run
```

The selector picks the web lint, typecheck, unit tests (`MonthSelector.test.tsx`, `BudgetPage.test.tsx`) and the browser specs the change reaches (`e2e/budget-review.spec.ts`, `e2e/style-guide.spec.ts`).

## Expected outcomes

| Scenario | Proven by |
|---|---|
| Right arrow → previous month, left arrow → next month, year crossing, limits (US1, FR-001–FR-004) | `MonthSelector.test.tsx` (buttons by DOM position as well as name); `budget-review.spec.ts` month test |
| Heading reads "Budget" on overview, category, subcategory, Unallocated and after a month change (US2, FR-005) | `BudgetPage.test.tsx` |
| Breadcrumb is the heading's next line at the Accounts description's gap; cards follow at the usual gap; links stay 40px (US3, FR-006, FR-007) | `budget-review.spec.ts`: compares the heading-bottom → breadcrumb-text distance with the Accounts heading → description distance, and the breadcrumb buttons' height |
| Contract shape | [contracts/budget-header.md](contracts/budget-header.md) |
