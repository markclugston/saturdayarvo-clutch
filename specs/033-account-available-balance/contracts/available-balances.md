# Contract: Available Balances

New endpoints in `src/Clutch.API/Api/Endpoints/AvailableBalanceEndpoints.cs`, all `RequireAuthorization()`, CSRF as other writes. An account the user does not own looks exactly like an unknown one (404, SEC-001).

## API

| Method and path | Request | Success | Failures |
|---|---|---|---|
| `GET /api/accounts/{accountId}/available-balances` | — | 200 `AvailableBalanceItem[]`, newest `balanceDate` first | 404 account |
| `POST /api/accounts/{accountId}/available-balances` | `{ balanceDate: string, amount: number }` | 201 `AvailableBalanceItem` | 400 validation; 404 account |
| `DELETE /api/accounts/{accountId}/available-balances/{availableBalanceId}` | — | 204 | 404 "Available balance not found." (unknown, foreign or already deleted) |

`AvailableBalanceItem`: `{ id: guid, balanceDate: "yyyy-MM-dd", amount: string }`. `amount` is an invariant decimal string, sign included (`"-12.50"`), as `TransactionListItem.Amount`.

Zod (`src/clutch-web/src/lib/api/schemas.ts`): `amount: z.string().regex(/^-?[0-9]+(\.[0-9]+)?$/)`, `balanceDate: z.iso.date()` (or the existing date pattern in the file).

### Validation (400 ProblemDetails, `errors` keyed by field, one message each)

| Key | Rule | Message |
|---|---|---|
| `balanceDate` | missing or not `yyyy-MM-dd` | Enter a valid date |
| `balanceDate` | later than the latest date (UTC+14) | Enter a date that is not in the future |
| `balanceDate` | account already has an entry for the date (FR-011) | An available balance already exists for this date |
| `amount` | missing | Enter an amount |
| `amount` | outside ±999,999,999,999.99 | Enter an amount between -999,999,999,999.99 and 999,999,999,999.99 |
| `amount` | too many decimal places | Enter at most {n} decimal places; for 0: {code} values have no decimal places |

Title "The available balance is invalid.", detail "Correct the highlighted fields and try again." (as `AssetProblems.Invalid`). No server detail beyond these (SEC-004).

## UI (`src/clutch-web/src/features/accounts/`)

Layout of `AccountDetails.tsx` (FR-003..FR-006, SC-004): the account form card at full width, then the lists row. From `xl` the transactions list fills the row beside the Available Balances list at `w-1/3`; below `xl` they stack in reading order.

**Account form card** (`AccountDetailsForm.tsx`, a `Card as="form"`, `noValidate`):

- Line 1: "Account Description" — `FloatingField`, `maxLength` 200; blank → "Enter an account description".
- Line 2, wrapping on narrow screens: "Available Balance Date" — `FloatingField type="date"`, `max` today's local date; "Available Balance" — `FormattedNumberField`, `allowNegative`, `decimals` from the account currency, right aligned (research R1); primary button "Save" to the right of the amount.
- "Save" sends the description when changed and the available balance when either of its fields is entered, as two requests; disabled when neither applies; while pending "Saving…" and disabled.
- UI validation mirrors the server table; errors show on the field. Server 400 errors map to the same fields (`description`, `balanceDate`, `amount`), keeping what was typed. On available balance success its inputs clear and the list query is invalidated; on description success the account queries are invalidated.

**Available Balances list** (`AvailableBalancesList.tsx`, list standard §12 parts):

- `ListCard`, filling its one-third column, with `CardTitle` "Available Balances", screen-reader caption, columns "Date", "Available Balance" (right aligned, tabular, `formatCurrencyAmount`), sr-only "Actions".
- Row action: `DeleteButton` "Delete available balance {date}", `Trash2` danger.
- Delete dialog from `delete-dialog.tsx`: title "Delete Available Balance", description names the date and amount and says it cannot be undone; already-gone offers "Close". Success toast "Available balance for {date} deleted".
- States: "Loading available balances…"; `ErrorMessage` + "Retry"; empty card "Save an available balance to see it here."
- Date displayed in the same format as the transactions list's date column.
