# Contract: Cash Flow Rules UI

Changes `specs/055-asset-account-links/contracts/cash-flow-rules-ui.md`; card, panel headers, texts, icons, tints, tooltip and states not listed here are unchanged. Edit Asset only.

## Structure

Each panel repeats today's controls once per entry (approved §12 difference, `plan.md` Complexity Tracking):

```text
Panel "Income"   (header unchanged)
├── Entry 1..n (n ≤ 5), in entry order
│   ├── FloatingField select "Income Account N"   + Button (icon, tertiary) "Remove Income Account N"
│   ├── Label "Income Description(s)" + Tooltip info button     (as today)
│   ├── TagField, placeholder "Add description..."              (as today, this entry's descriptions)
│   └── helper text                                             (as today)
├── Button (secondary, Plus icon) "Add Income Account"
└── Limit note (when n = 5): "You can link up to 5 income accounts."
Panel "Expenses" (header unchanged)
├── Entry 1..n (n ≤ 5)
│   └── FloatingField select "Expense Account N" + Button "Remove Expense Account N"
├── Info note (when at least one expense account is selected), text:
│   "All repayments or transfers to these accounts will automatically be treated as expenses for this asset."
├── Button (secondary, Plus icon) "Add Expense Account"
└── Limit note (when n = 5): "You can link up to 5 expense accounts."
```

- Entries are separated by a `hairline` rule; no list header, row lines or delete dialog.
- A new entry starts with no account chosen ("Choose Account" placeholder option, not "None") and, for income, no descriptions; focus moves to its select.
- Remove takes the entry out of the draft at once; focus moves to the previous entry's select, or to the Add button when none is left.
- Add is disabled at 5 entries and described by the limit note (`aria-describedby`).
- Options per select: "Name (Currency Code)" sorted as 055 R4, without accounts chosen in the panel's other entries; the entry's own choice stays listed.
- An entry whose stored account is not in the loaded account list shows the placeholder and fails the missing-account rule on Save.
- With no accounts, or while accounts load or have failed: Add is disabled; stored entries are shown and sent unchanged (055 states).
- Description entry error (as today, per entry): the sixth description shows "Add up to 5 descriptions per account" under that entry's tag box; the chip is not added.

## Ids and field errors

- Element ids carry the entry index: `asset-income-account-{i}`, `asset-income-description-{i}`, `asset-expense-account-{i}`.
- Server and browser keys from `contracts/assets-api.md` show at: the list key under the panel's Add button; `…[i].accountId` at that select; `incomeAccounts[i].descriptions` and `…descriptions[j]` under that entry's tag box (as 055 showed the list and item keys).
- Changing an entry clears that entry's errors; adding or removing an entry clears the list's errors and re-keys by index.

## Data flow

- `assetDraft.ts` holds `incomeAccounts: { accountId: string; descriptions: string[] }[]` and `expenseAccounts: { accountId: string }[]`, from `EditLease.asset`; Cancel discards the draft.
- `saveAsset` sends both lists with the existing PUT.
