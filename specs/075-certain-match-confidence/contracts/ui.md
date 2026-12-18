# Contract: Budget Page

Changes to the Budget page only. Behaviour is in [spec.md](../spec.md); data is in [api.md](api.md).

## Confidence column (FR-020–FR-024)

`BudgetTransactionsCard`: a `Confidence` header cell after `Category`, before `Amount`. Each row's cell
renders `AllocationConfidence`:

| Item | Cell |
|---|---|
| `allocation: "Automatic"`, `confidencePercent: n` | `{n}%` as text |
| `allocation: "Manual"` | `UserCheck` icon (lucide-react, not used elsewhere on the page), `aria-hidden`, inside a focusable `span` with `role="img"`, `aria-label="Allocated by you"` and `tabIndex={0}`, wrapped in `Tooltip` with content "You allocated this transaction yourself." |
| Unallocated, or `Automatic` with `confidencePercent: null` | empty |

The header and cells are right aligned, as list numbers are (WEB-001). The column follows the list standard (§12); the 071 approved differences are
unchanged. It updates with the row on every refetch (FR-022).

## Relearn control (FR-040–FR-047)

`RelearnControl`, rendered by `BudgetPage` immediately after `MonthSelector` in the same flex group.

| Status (`GET relearn`) | Shows |
|---|---|
| none, `Completed`, `Cancelled`, `Failed` | `Button` (neutral variant), `RefreshCw` icon and text "Relearn", `aria-label="Relearn: retrain and reallocate all transactions"` (starts with the visible text, WCAG 2.5.3), `Tooltip`: "Retrain and reallocate all transactions" |
| `Waiting` | Status text "Waiting To Start" and Cancel |
| `Running` | Phase name ("Relearning", "Checking", "Reallocating"; "Relearning Skipped" beside it when `mlSkipped`), a `role="progressbar"` bar with `aria-valuenow={done}` `aria-valuemax={total}` (indeterminate while `total` is 0), "{done} of {total}" in Reallocating, and a "Cancel" button |
| `Cancelling` | "Cancelling" text, the bar as above, no Cancel button (FR-045) |

- The phase text sits in an `aria-live="polite"` region; the bar's motion respects reduced motion (§8).
- Pressing Relearn shows `Waiting` from the `POST` response at once (500 ms rule), before any event.
- Status refetches on each `relearn` event (`useCategorisationEvents`) and on page mount (FR-044).
- When a status this page saw as `Waiting`, `Running` or `Cancelling` becomes ended, `useToast().show`
  says "Relearn Completed", "Relearn Cancelled" or "Relearn Did Not Complete", adding
  "{skipped} transactions could not be reallocated." when `skipped` > 0 (FR-047). A page that opens on an
  ended status shows no toast. A `Failed` run interrupted by a restart (FR-049) is ended in the same way.
- After an end, the Budget queries refetch through the normal `categorised` event (FR-047).
- A failed `POST` shows the existing request error toast and keeps the button.
