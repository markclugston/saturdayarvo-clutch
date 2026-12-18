# Contract: Category Picker Options

Behaviour: spec FR-001–FR-006. This file fixes only the shapes.

## `filterPickerOptions` (`src/clutch-web/src/features/budget/budgetTree.ts`)

```ts
export type PickerOption = {
  id: string | null      // null = Unallocated
  name: string
  depth: number          // 0 for Unallocated and top-level categories
  match: boolean         // true when the option's own name matches the filter
}

export function filterPickerOptions(summary: BudgetReview, filter: string): PickerOption[]
```

- Order: the order of `pickerOptions(summary)` (Unallocated, then tree order); each id at most once.
- Included: options whose own name matches, plus every ancestor of a matching category (by `parentId`, up to `parentId === null`). Descendants of a match are not added.
- Empty or whitespace-only filter: every option, all with `match: true`.
- `pickerOptions` keeps its current shape and callers.

## `CategoryPicker` listbox

- Options render as today (role `option`, name = category name, `paddingLeft` by depth, `aria-selected` = current category). `match` is not rendered.
- Highlight (`aria-activedescendant`) after each filter change: index of the first option with `match: true`; none when no option is listed.
- Click, arrow keys and Enter select any listed option, matching or not.
