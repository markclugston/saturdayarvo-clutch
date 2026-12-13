# UI Contract: Budget Page Header

Behaviour is in [spec.md](../spec.md) (FR-001–FR-007). This file fixes the shape.

## Structure

```text
section[aria-label="Budget"]
└── header row: flex, wrap, justify-between, items-start, gap-3
    ├── heading column
    │   ├── h1 (PageHeading) "Budget"                      always (FR-005)
    │   └── nav[aria-label="Category Path"]                 only when a category, subcategory or Unallocated is open
    └── group[aria-label="Month"] (MonthSelector)
        ├── button "Next Month"      ChevronLeft   disabled when month >= latest
        ├── p[data-testid="budget-month"][aria-live="polite"] month name
        └── button "Previous Month"  ChevronRight  disabled when month <= 0001-01
```

## Spacing

| Element | Rule |
|---|---|
| Heading → breadcrumb text | Same as Accounts: heading → description, `mt-2` on the heading's next line (FR-006). Breadcrumb buttons keep `min-h-10`; the list takes a negative vertical margin equal to the button's padding above the text (`(min-h-10 − text-sm line height) / 2`) so the line box, not the pressable box, sits at `mt-2`. |
| Breadcrumb → detail cards | The section's existing `space-y-4`. |
| Overview open | No breadcrumb and no placeholder; heading column holds only the h1. |

## Unchanged

Breadcrumb content, labels, `aria-current="page"` on the last part, link classes and `onSelect` behaviour (moved verbatim from `CategoryDetail`). Month range and data fetching (071).
