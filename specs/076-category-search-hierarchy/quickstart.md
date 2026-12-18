# Quickstart: Category Search Hierarchy

Behaviour under test: [spec.md](spec.md). Shapes: [contracts/category-picker.md](contracts/category-picker.md).

## Validate

From the repository root, after the last change:

```powershell
node scripts/affected-tests.mjs --run
```

It selects and runs the web build, lint, the unit tests below and the budget browser tests.

Focused runs while developing (from `src/clutch-web`):

```powershell
npx vitest run src/features/budget/budgetTree.test.ts src/features/budget/CategoryPicker.test.tsx
```

```powershell
npx playwright test e2e/budget-review.spec.ts
```

## Expected

- `budgetTree.test.ts`: `filterPickerOptions` cases for spec scenarios 1–4 and every edge case pass.
- `CategoryPicker.test.tsx`: searching "prod" lists Food, Groceries, Produce; Enter moves to Produce; a context parent is selectable; clearing restores the full list; the current category stays marked when listed only as a parent.
- `budget-review.spec.ts`: a search from a row pill and from the selected-transactions bar both show the matched category beneath its parents.
