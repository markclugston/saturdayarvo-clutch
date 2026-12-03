# UI Contract: Month Change Badges

Behaviour is in [spec.md](../spec.md) (FR-001..FR-008). This file fixes the shapes.

## Box Row (`MonthTotals`)

- Container: wrapping flex row, left aligned, gap as today (`gap-3`); no grid columns.
- Each box (`last-month-total`, `prior-month-total`): content width, never stretched; icon, `dl` and badge stay as today's box pattern.
- Inside each box, amount and badge group share a wrapping row: badge group to the right of the amount, below it when space runs out.

## Badge Data

| Box | Change (`delta`) | Compared month |
|-----|------------------|----------------|
| Latest Month | `months.at(-1).delta` | month before the latest month |
| Prior Month | `months.at(-2).delta`; absent when `months.length < 2` | month before the prior month |

## Badge

| Direction | `delta` | `StatusChip` status | Icon (Lucide, `aria-hidden`) | Text | Screen-reader prefix |
|-----------|---------|---------------------|------------------------------|------|----------------------|
| Increase | > 0 | `success` | `ArrowUp` | `+$28.00` | `Increase ` |
| Decrease | < 0 | `danger` | `ArrowDown` | `−$30.00` (U+2212) | `Decrease ` |
| No change | = 0 | `warning` | `Minus` | `$0.00` | `No change ` |

- Text from `signedAmount(delta, currencyCode)` in the card's currency.
- Below the badge: `vs {monthText(compared)}`, e.g. `vs Oct 2026`, secondary text, `text-xs`.
- Exposed in the box's `dl` as `<dt class="sr-only">Change</dt>` and a `dd` holding the badge (`data-testid="month-change"`) and the "vs" line, so a screen reader reads e.g. "Change, Increase +$28.00, vs Oct 2026".
- No badge and no "vs" line when the change is absent.
