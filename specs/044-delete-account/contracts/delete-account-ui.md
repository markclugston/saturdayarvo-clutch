# Contract: Delete Account UI

## Placement

- In `AccountDetailsForm`, in the line that holds Save (`data-testid="available-balance-line"`), last item, pushed to the far right (`ml-auto`). When the line wraps, it stays right aligned on its own row.
- `Button` `variant="danger"`, `type="button"`, `Trash2` icon (`aria-hidden`) before the text `Delete Account`. Not disabled by an unsaved or saving form; disabled while the delete runs.

## Confirmation

Shared `DeleteDialog` (`components/ui/delete-dialog.tsx`), unchanged:

| Prop | Value |
|------|-------|
| `title` | `Delete Account` |
| `description` | `Delete {account description}? This deletes the account and all of its transactions, available balances and import reviews. This cannot be undone.` |
| `busy` | delete request in flight (button reads `Deleting…`, Cancel disabled, no dismissal) |
| `message` | 409 → its `detail`; other failures → `The account could not be deleted. Please try again.` |
| `gone` | 404 → message `This account no longer exists.`; Close returns to the accounts list |

Cancel or Escape closes the dialog with nothing changed and focus back on Delete Account (FR-003).

## On success

- `deleteAccount(accountId)` in `features/accounts/api.ts` (empty response schema, as `deleteAvailableBalance`).
- Remove the `['account', id]`, its transactions and available balances queries; invalidate `['accounts']` and the mortgages queries so the account is gone from every list and picker (FR-009).
- `AccountDetails` calls `onDeleted`; `App.tsx` clears the selected account, showing the accounts list. Unsaved form entries are discarded.
- 401 follows the existing sign-out handling of `apiRequest`.
