# UI Contract Changes: Single Currency

## Amount display

- `formatCurrencyAmount(amount: string, locale?: string)`: the `currencyCode` parameter is removed. Always `$`, always 2 decimal places, existing grouping by locale; more than 2 decimals throws as today. `$` is a literal prefix on a plain number format, not `Intl` currency style, so no currency code appears anywhere in the code either.
- `chartAxis.signedAmount(amount)` and `chartAxis.tickFormat()`: no currency parameter; `$` prefixed the same way.
- `FormattedNumberField` currency entry: `decimals` is always 2.

## Removed from screens

| Screen | Removed | Becomes |
|---|---|---|
| Accounts: add form | Currency select | Description only |
| Accounts list rows | `{name} ({code})` text | — |
| Accounts page intro | "own currency" wording | wording without currency |
| Account details | `Currency: {name} ({code})` | — |
| Asset form (add, edit) | Currency select; fixed `Currency:` text | — |
| Assets list | `Total {code}` rows, per-currency Savings rows, caption "by currency" | one `Total` row, one Savings row |
| Dashboard Cash At Bank | per-currency card repeats and ` ({code})` titles | one set of cards |
| Balance Sheet | per-currency sections and code headings | one section, no heading |
| Shared balance-sheet text | any code | `$` amounts only |
| Error texts | "has a currency that is not supported" | — (no currency check) |

Labels that remain keep Title Case. No list or card changes its structure (§12, card standard).
