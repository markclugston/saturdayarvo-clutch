# Contract: Assets API Changes

Changes `specs/057-expense-descriptions/contracts/assets-api.md`; everything else is unchanged.

## Validation added to `PUT /api/assets/{id}` (server; the UI enforces the same rules and messages)

| Field key | Rule | Message |
|---|---|---|
| `incomeAccounts[i].descriptions` | the entry has no descriptions (FR-003) | "Add at least one description" |
| `expenseAccounts[i].descriptions` | the account id is also an income entry's account id on this asset and the entry has no descriptions (FR-013) | "Add a description: this account is also an income account" |

- The FR-003 key is the existing list key; its over-5 message is unchanged and the two cannot both apply.
- FR-013 is checked only when the expense entry's id is otherwise valid and not repeated, and the same account with at least one expense description saves; other assets' links are not checked.
- Messages never echo submitted text. Parity samples (`src/clutch-web/src/test/assetCashFlowRuleSamples.json`) gain cases for both rules.
- Create (`POST`) does not read cash flow rules and is unchanged.
