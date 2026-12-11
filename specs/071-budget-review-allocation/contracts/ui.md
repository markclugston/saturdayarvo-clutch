# UI Contract: Budget Review

Behaviour is in [../spec.md](../spec.md); styling comes from the style guide sections named in
[../plan.md](../plan.md). This file holds the page's shape only.

## Navigation

- `SideNavItem` "Budget" (Lucide `PiggyBank`) between Dashboard and Accounts in `App.tsx`; `current`
  while the page is open (FR-000). Page state follows the Dashboard/Accounts pattern in `App.tsx`.

## Page

- `PageHeading` "Budget", then `MonthSelector`: previous and next icon buttons ("Previous Month",
  "Next Month") around the month text ("November 2026"), opening on the current month (FR-003).
- Changing month or category clears the transaction selection (Story 5 scenario 4).
- Below: the overview, or the detail of the selected category (user choice "Overview, then drill in").

## Category overview — `CategoryOverviewCard` (list, §12)

| Column | Content |
|---|---|
| Category | Name (medium weight); Unallocated last |
| Transactions | `count`, right aligned |
| Total | `total` as `$1,850.00`, right aligned |

- Every top-level category and Unallocated (FR-004). Whole row clickable (approved difference): each
  row is keyboard focusable with an accessible name "Review {name}", Enter/Space selects it.
- Footer row "Total" summing the column.

## Category detail — `CategoryDetail`

In order (FR-007):

1. **Path**: "Budget > Food > Groceries" as a breadcrumb `nav`; each earlier part is a button returning
   to that level ("Budget" returns to the overview) (FR-010, FR-011). The heading names the category
   and the month.
2. **Summary** — `CategorySummaryBoxes`, stat boxes per §5 (`PayoffBoxes.tsx`):
   - Total Spend, Transactions, Budget, Variance (`budget − total`; a negative variance reads
     "Over Budget By $X", a positive one "Under Budget By $X", in words, not colour alone).
   - No budget: Budget box reads "No Budget Set", Variance box shows a dash (-) (FR-008).
   - Unallocated: Total Spend and Transactions only (FR-008).
   - Budget editing (not Unallocated): a "Set Budget" / "Edit Budget" button in the Budget box opens an
     inline `FormattedNumberField` (currency mode, label "Budget For {Month}") with "Save Budget",
     "Cancel" and, when one exists, "Clear Budget". Errors show on the field (FR-008b).
3. **Breakdown** — `BreakdownCard` (list, §12), only when the node has children (FR-009):
   - Columns Subcategory, Transactions, Total; a row per direct child; whole row clickable (approved
     difference), accessible name "Review {name}".
   - When `ownCount > 0`, a first row "{Name} (Direct)" with its own total, not clickable.
   - Footer "Total" equal to the category total (SC-005).
4. **Transactions** — `BudgetTransactionsCard` (list, §12, with approved differences):

| Column | Content |
|---|---|
| (select) | Checkbox "Select {description}"; header checkbox "Select All Transactions" |
| Date | `14 Nov 2026` |
| Description | Truncated, `title` full text; account description beneath in secondary text |
| Category | Allocation path ("Food > Groceries") or "Unallocated" |
| Amount | `$56.40`, right aligned |
| Actions | Icon button "Change Category For {description}" (Lucide `Tags`) |

- Bulk bar above the table, shown when any row is selected: "{N} Selected" and primary "Apply Category"
  (opens the picker for all selected). With nothing selected Apply is not offered (spec Edge Cases).
  With more selected than the allocation request rules allow ([../data-model.md](../data-model.md)),
  Apply Category is disabled and the bar shows the rule's message (SEC-004).
- Empty: "Choose another month or category to review its transactions."

## Category picker — `CategoryPickerDialog` (`dialog.tsx`)

- Title "Choose Category" (single) or "Choose Category For {N} Transactions" (bulk).
- A filter field ("Filter Categories") above a `listbox` of every category in tree order, indented
  by depth, with "Unallocated" first (approved §12 difference, plan.md Complexity Tracking). Arrow
  keys move, Enter applies.
- The current allocation is marked selected (`selected` tint) for a single transaction.
- While applying: options disabled, progress label on the dialog. Success closes the dialog, shows a
  toast ("Moved {N} Transactions To Household"), refetches the summary and list (FR-016, FR-017).
- Failure keeps the dialog open with `ErrorMessage` naming each failing transaction by description, or
  the destination problem (FR-022).

## Data and refresh

- `api.ts`: `budgetReviewQueryKey(month)`, `budgetTransactionsQueryKey(month, category)`; allocation
  and budget mutations invalidate both for the month (FR-016). Pending state appears at once (≤500 ms).
- `budgetTree.ts` derives overview rows, breakdown entries and paths from the month summary only.
