# UI Contract: Budget Review

Behaviour is in [../spec.md](../spec.md); styling comes from the style guide sections named in
[../plan.md](../plan.md). This file holds the page's shape only.

## Navigation

- `SideNavItem` "Budget" (Lucide `PiggyBank`) between Dashboard and Accounts in `App.tsx`; `current`
  while the page is open (FR-000). Page state follows the Dashboard/Accounts pattern in `App.tsx`.

## Page

- `PageHeading` "Budget", then `MonthSelector`: previous and next icon buttons ("Previous Month",
  "Next Month") around the month text ("November 2026"), opening on the last complete month, with "Next Month" disabled there (FR-003).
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

1. **Heading and path**: the page heading is the category name in place of "Budget", with the month selector beside it;
   beneath it "Budget > Food > Groceries" as a breadcrumb `nav`; each earlier part is a button returning
   to that level ("Budget" returns to the overview) (FR-010, FR-011). Items 2 to 4 sit in one `Card`.
2. **Summary** — `CategorySummaryBoxes`, as in the category detail mockup: a hairline-outlined panel of four
   divided columns over a progress bar ("{N}% of budget"):
   - Total Spent (change badge and "$X less/more than last month"), Budgeted, Remaining (`budget − total`),
     Variance (`total − budget`, "{N}% under/over budget"); under budget `success`, over `danger`.
   - No budget: Budgeted "$0.00", "0% of budget", Remaining and Variance show a dash (-) (FR-008).
   - Budget editing (not Unallocated): an icon button "Set Budget" / "Edit Budget" beside Budgeted opens an
     inline `FormattedNumberField` (currency mode, label "Monthly Budget") with "Save Budget",
     "Cancel" and, when one exists, "Clear Budget". Errors show on the field (FR-008b).
3. **Breakdown** — `BreakdownCard` (list, §12), only when the node has children (FR-009):
   - Columns Subcategory, Transactions, Total; a row per direct child; whole row clickable (approved
     difference), accessible name "Review {name}".
   - When `ownCount > 0`, a first row "{Name} (Direct)" with its own total, not clickable.
   - Footer "Total" equal to the category total (SC-005).
4. **Transactions** — `BudgetTransactionsCard` (list, §12, with approved differences), subtitled
   "{N} transactions in {Month}":

| Column | Content |
|---|---|
| (select) | Checkbox "Select {description}"; header checkbox "Select All Transactions" |
| Date | `14 Nov 2026` |
| Description | Truncated, `title` full text; account description beneath in secondary text |
| Category | Colour-coded pill showing the category name (`title` and name carry the full path "Food > Groceries") or "Unallocated"; a dropdown trigger "Category For {description}: {path}" that opens the category picker popover. A branch shares one colour (its top-level category's); there is no separate change button |
| Amount | `$56.40`, right aligned |

- Bulk bar above the table, shown when any row is selected: "{N} Selected" and the same category pill as a
  row, showing the current category, which opens the picker for all selected. With more selected than the
  allocation request rules allow ([../data-model.md](../data-model.md)), the pill is disabled and the bar
  shows the rule's message (SEC-004).
- Checkboxes are `components/ui/checkbox.tsx`; the header one is mixed when only some rows are selected.
- Empty: "Choose another month or category to review its transactions."

## Category picker — `CategoryPicker`, in a popover from a category pill

- A filter field ("Filter Categories") above a `listbox` of every category in tree order, indented
  by depth, with "Unallocated" first (approved §12 difference, plan.md Complexity Tracking). Arrow
  keys move, Enter applies.
- The current allocation is marked selected (`selected` tint) when every transaction shares it.
- While applying: options disabled, progress label in the popover. Success closes it, shows a
  toast ("Moved {N} transactions to Household", sentence case as toasts are), refetches the summary and list (FR-016, FR-017).
- Failure keeps it open with `ErrorMessage` naming each failing transaction by description, or
  the destination problem (FR-022).

## Data and refresh

- `api.ts`: `budgetReviewQueryKey(month)`, `budgetTransactionsQueryKey(month, category)`; allocation
  and budget mutations invalidate both for the month (FR-016). Pending state appears at once (≤500 ms).
- `budgetTree.ts` derives overview rows, breakdown entries and paths from the month summary only.
