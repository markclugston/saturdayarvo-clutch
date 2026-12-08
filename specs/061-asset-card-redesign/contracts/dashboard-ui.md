# Contract: Dashboard Asset Card (061)

Replaces the Asset card section of `specs/058-asset-net-position-chart/contracts/dashboard-ui.md`; placement, order, loading and error states are unchanged. Figures come from `data-model.md`; behaviour from `spec.md`.

## Structure

```text
Card (section)
├── Header                       icon · title (h2) · "As at" subtitle      badge (right)
├── Sections (3 columns ≥ md, stacked below md, dividers between)
│   ├── Total Cash Invested  ⓘ
│   ├── Better Off By / Worse Off By  ⓘ
│   └── Ownership Structure  ⓘ
├── Horizontal divider
└── Chart heading row: "Cash Invested Over Time" ⓘ  ·  "Total As At <Mon YYYY>:" amount (right)
    └── AssetNetPositionChart
```

On narrow screens the badge moves under the header text.

## Parts

| Part (test id) | Content | Style |
|---|---|---|
| Icon | lucide `House` in a tinted circle, `aria-hidden` | solid house, `bg-chart-tint`, `text-chart-navy` |
| Title | asset name, `CardTitle as="h2"` | |
| Subtitle | `As at <last day of newest month>` (`monthEndText`), as in the screenshot; none when no months | `CardDescription` |
| Badge (`asset-badge`) | `You Are Better Off` + `TrendingUp`, or `You Are Worse Off` + `TrendingDown`; absent without a valuation | `StatusChip` `success` / `danger`; icon `aria-hidden` |
| Total Cash Invested (`asset-cash-invested`) | `cashInvested` whole units; note `Total contributed to date` | large figure, note `text-fg-secondary` |
| Better Off By (`asset-better-off`) | title `Better Off By` / `Worse Off By`; signed `betterOffBy`; sentence below; `No valuation yet.` without a valuation | figure `text-success` / `text-danger` |
| Sentence | `If you sold today (after repaying the loan), you would be <amount> ahead of your total cash invested.` (`behind` when worse off) | sentence case, `text-fg-secondary` |
| Ownership Structure (`asset-ownership`) | bar; left `Debt` `<debtShare>%` `<debtAmount>`; right `Your Equity` `<equityShare>%` `<equity>`; `No valuation yet.` without a valuation | debt `bg-chart-primary`, equity `bg-chart-bar`, track `bg-chart-track`; negative equity amount `text-danger` |
| Bar | `div` with `role="img"` and `aria-label` `Debt <n>%, Your Equity <m>%` | chip radius, no border; beneath each side: percentage, label, amount |
| Chart heading row (`asset-chart-total`) | `Cash Invested Over Time`; right `Total As At <monthText>:` + `cashInvested` whole units; total omitted with no months | heading `h3` |

## Information icons (`InfoTip`)

`button` (`type="button"`, `aria-label` `About <heading>`) with lucide `Info`, wrapped in the `Tooltip` primitive; the tooltip text below is its description.

| Heading | Tooltip text |
|---|---|
| Total Cash Invested | `Expenses less income on this asset's accounts, to date.` |
| Better Off By | `The valuation less the debt less the total cash invested.` |
| Ownership Structure | `Debt and equity as shares of the latest valuation.` |
| Cash Invested Over Time | `The running total of cash invested, by month.` |

## Chart changes (`AssetNetPositionChart.tsx`)

- Data, order (newest left), 12-month view, scroll, axis with zero: unchanged.
- Added: one shaded area, spanning all months, between the line and the zero line (`data-part="area"`; primary gradient from `--chart-area-opacity` at the furthest point to transparent at zero); points and faint guides kept, with a vertical guide per month (`data-part="month-guide"`) and a faint zero line.
- Each point: `aria-label` `"{month}: cash invested {amount}"`, amount = −`position` via `signedAmount`.
- Popup rows, in order: month, `Cash Invested` (−`position`), `Income`, `Expense`, full precision.
- Empty state: `No transactions match this asset's income or expense accounts yet.` (unchanged; contains no "outlay").

## Removed

`AssetFigures.tsx` and its test ids `asset-valuation`, `asset-outlay`, `asset-debt`, `asset-net-position`.
