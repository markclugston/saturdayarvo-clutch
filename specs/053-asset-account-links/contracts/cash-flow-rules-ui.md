# Contract: Cash Flow Rules UI

Edit Asset only (`AssetPage.tsx` edit mode); not Add Asset, not the Savings row. Behaviour is in `spec.md`; layout follows the reference image `reference.webp` in this feature folder.

## Placement and structure

```text
[Name / Description card]
Card "Cash Flow Rules"                              (h2, Title Case)
├── Panel "Income"   (icon, heading, helper text)
│   ├── FloatingField select "Income Account"       options: "" (empty) + accounts
│   ├── Label "Income Description(s)" + Tooltip info button
│   └── Tag box (one bordered box, labelled by "Income Description(s)")
│       └── Chips (onRemove, entry order), then text input, placeholder "Add description..."; Enter adds a Chip; input clears
└── Panel "Expenses" (icon, heading, helper text)
    ├── FloatingField select "Expense Account"      options as Income Account
    └── Info note (shown when an expense account is selected)
[Valuations]  (unchanged)
```

- Panels side by side from `sm` up, separated by a vertical divider; stacked below.
- Option text: `{description} ({currencyCode})`, sorted per research R4. Empty option text: "None".
- Tooltip text: a transaction matches when its description contains any entry, ignoring letter case.

Text and icons (exact, from `reference.webp`; icons from `lucide-react`):

| Element | Text | Icon / style |
|---|---|---|
| Card subtitle | "Configure how income and expenses for this asset are identified from your accounts." | muted text under the h2 |
| Income panel header | "Income" / "Select the account that receives income and add description(s) to identify income transactions." | `ArrowUp` in a round badge; success-tinted header band |
| Description helper (under the tag box) | "Transactions containing any of these descriptions will be considered income for this asset." | muted text |
| Add Description placeholder | "Add description..." | chips and text input share one bordered box, chips first |
| Expenses panel header | "Expenses" / "Select the account used for expenses and loan repayments for this asset." | `ArrowDown` in a round badge; danger-tinted header band |
| Expense note | "All repayments or transfers to this account will automatically be treated as expenses for this asset." | `Info` icon; info-tinted box under the select |
| Income Description(s) info button | (tooltip text above) | `Info` icon button |

Tints use theme tokens (style guide §6), not fixed colours.

## States

| State | Behaviour |
|---|---|
| Accounts loading | selects disabled; Save sends stored ids unchanged |
| Accounts failed | `ErrorMessage` in the card; selects disabled; stored ids sent unchanged on Save |
| No accounts | selects offer only "None" |
| Stored id not in loaded list | shows "None", sent as null |
| Adding a description | rule message from `assetCashFlowRules.ts` under the tag box, announced; chip not added |
| Saving | controls disabled with the existing form pending state |
| Server 400 | field errors shown at the select, the tag box (`incomeDescriptions`) or the chip's message (`incomeDescriptions[i]`) |

## Data flow

- `assetDraft.ts` holds `incomeAccountId`, `expenseAccountId`, `incomeDescriptions`, initialised from `EditLease.asset`; Cancel discards the draft (FR-007).
- `saveAsset` sends the three fields with the existing PUT (`contracts/assets-api.md`).

## Accessibility

- Every control has a visible label; chip remove buttons are named "Remove {text}" (`Chip`).
- The info button is focusable, opens the tooltip on focus and hover, and is described by it.
- Validation messages linked by `aria-describedby` and announced as `FloatingField` does.
