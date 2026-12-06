# Contract: Cash Flow Rules UI

Changes `specs/056-asset-multiple-accounts/contracts/cash-flow-rules-ui.md`; everything not listed is unchanged. Edit Asset only.

## Structure

The income description field becomes one component, `AccountDescriptions`, rendered under every entry of both panels:

```text
Panel "Expenses"  (header unchanged)
├── Entry 1..n (n ≤ 5)
│   ├── FloatingField select "Expense Account N" + Button "Remove Expense Account N"   (as 056)
│   ├── Label "Expense Description(s)" + Tooltip info button "About Expense Description(s)" (MATCHING_HELP)
│   ├── TagField, placeholder "Add description..."   (this entry's descriptions)
│   └── helper text: "Transactions containing any of these descriptions will be considered expenses for this asset."
├── Info note (as 056: when at least one listed expense account is selected), text EXPENSE_NOTE:
│   "All repayments or transfers to these accounts will automatically be treated as expenses for this asset,
│    except if a description is provided. Then only matching transactions will be treated as expenses."
├── Button "Add Expense Account"                      (as 056)
└── Limit note at 5                                   (as 056)
```

- Income panel: unchanged in output; it renders the same component with its income label, tooltip label and helper text.
- Only these differ between sides (FR-007): label, tooltip button label, helper text, element ids, error keys, and the expense note.
- Sixth description, entry errors, chip removal and focus behave as the income field does today.

## Ids and field errors

- `asset-expense-description-{i}` (with `-help`, `-error`, `-{j}-error` suffixes as income).
- `expenseAccounts[i].descriptions` and `…descriptions[j]` show under that entry's tag box. Re-keying on change, add and remove is as 056 (already list-generic in `AssetPage.tsx`).

## Data flow

- `assetDraft.ts`: one entry type `{ key, accountId, descriptions: string[] }` for both lists; `newExpenseAccount` starts with no descriptions; changing the account keeps the descriptions (spec edge case).
- `draftRules` sends `expenseAccounts[i].descriptions`; change detection includes them; Cancel discards the draft.
