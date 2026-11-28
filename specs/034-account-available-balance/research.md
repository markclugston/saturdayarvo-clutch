# Research: Account Available Balances

## R1 Entering a negative amount

- **Unknown**: The spec accepts negative amounts (Edge Cases), but the shared currency field (`src/clutch-web/src/features/mortgages/FormattedNumberField.tsx`) drops every `-` in `clean`, and its `formatCurrency` always shows `$` with 2 decimals.
- **Decision**: Extend the shared field, not a copy (WEB-001 reuse rule): add an opt-in `allowNegative` prop to `FormattedNumberField` and `clean`, keeping one `-` and only as the first character. Existing callers are unchanged (default `false`). The Available Balance field passes `decimals` from the account currency's minor units and a `format` that uses `formatCurrencyAmount` (already sign-aware) for a complete value, showing a partial value (`-`, `12.`) as typed, as `formatCurrency` does.
- **Keyboard**: the iOS decimal keypad has no minus key, so with `allowNegative` the shared field asks for the text keyboard (`inputMode="text"`) and tells `FloatingField` it is `numeric`, which keeps it right aligned. Entry stays restricted by `clean`.
- **Rationale**: A lone leading `-` can form a valid value once negatives are allowed, so the WEB-001 entry rule still holds; one implementation stays shared.
- **Alternatives rejected**: a sign toggle beside the field (extra control not asked for); a separate field component (duplicates the established implementation).
