# Contract: Balance Sheet UI

Layout and behaviour are in [spec.md](../spec.md) (FR-001–FR-013) and the mockup. This file fixes
names, structure and the browser-side calculations.

## Navigation (`App.tsx`)

- `SideNavItem` label "Balance Sheet", Lucide `Scale` icon, between Dashboard and Accounts; `current` when the page is open. Opening it follows how Mortgages and Categories are opened.

## Page (`features/balance-sheet/BalanceSheetPage.tsx`)

- `h1` "Balance Sheet"; `CardDescription`-style subtitle `asOfText(month)` (`features/dashboard/monthText.ts`).
- Data: `useBalanceSheet()` (`api.ts`), `refetchOnMount: 'always'`, `asOf` = browser local date, as `useCashAtBankDelta`.
- States: loading spinner with status "Loading Balance Sheet…" (motion-safe); failure `ErrorMessage` with secondary "Retry".
- One section per sheet, in response order. With more than one sheet each section is headed by its currency code (`h2`), as the Dashboard does for its Net Position cards.

## Total boxes (`features/dashboard/PositionBoxes.tsx`)

- The three boxes of `NetPositionCard` moved into a shared component, unchanged in look and test ids; both the Dashboard card and this page render it (FR-007, FR-008).

## Assets and Liabilities (`BalanceLinesCard.tsx`)

- Card title `h2` "Assets" / "Liabilities"; beside it "Total" and the total amount (approved §12 difference).
- `ListCard` (not a pinned list: it never scrolls), a `table` with sr-only `caption` ("Assets" / "Liabilities") and sr-only `th scope="col"` headers: Icon (empty, sr-only "Type"), Name, Amount, Share, Share Bar (sr-only) — approved §12 difference: no visible header row.
- Lines (`topLines.ts`): every line up to 6; above 6, the 5 largest then one "Other" line (Lucide `Ellipsis`) whose amount adds up the rest, so a list never has an "Other" of one line (approved §12 difference).
- Row: icon (`aria-hidden`, research R1), name (medium weight, shown in full, never cut off or wrapped), amount (right aligned, tabular, no wrap), share text (right aligned), bar.
- Bar: track `bg-chart-track`, fill `bg-chart-forecast` (assets) / `bg-danger` (liabilities); `role="img"` with `aria-label="{name} {share} of Total {Assets|Liabilities}"`.
- Empty: the card keeps its title and "Total $0.00", and shows one secondary sentence: "Add an account or an asset to see it here." (Assets; only the no-data sheet, research R3, as Savings is otherwise always listed) / "There are no liabilities at this month end." (Liabilities; approved §12 difference: states the fact, as there is nothing to do next).

## Shares (`shareText.ts`)

- `share(amount, total)` from minor units with `BigInt`, as `netPositionChange.ts`.
- Text: whole percent, rounded half up; `"<1%"` when above 0 and rounding to 0; `"0%"` when 0 or total is 0.
- Bar width: exact percentage, with a minimum visible width when the share is above 0 (spec edge cases); 0 shows no fill.

## Net Position Trend (`NetPositionTrendChart.tsx`)

- Card `h2` "Net Position Trend". Every month the API sends (at least 13), newest on the left; the plot scrolls sideways in a focusable named region when it does not fit. SVG line with points, following `CashAtBankBalanceChart.tsx`, axis from `chartAxis.ts` including $0; month labels via `monthText`. Null months draw no point and break the line.
- `role="img"` with an accessible name stating the period and latest Net Position; values also available to screen readers (sr-only list or table, as the sibling chart does).

## Asset Allocation (`AssetAllocationCard.tsx`, `allocationSegments.ts`)

- Card `h2` "Asset Allocation". Segments: asset lines with amount > 0, largest first; with more than 6, the 5 largest and one "Other" holding the rest (FR-011).
- Ring: SVG, segment *n* in `chart-category-n` (research R2), "Other" in `chart-category-6`; centre shows Total Assets (compact, e.g. "$3.77M") and "Total Assets". `role="img"` with an accessible name listing each segment and share.
- Legend: dot in the same colour, name, share (`shareText`), in segment order. Not a list under §12.
- Empty (no segment): secondary sentence "There are no assets with value to show." and no ring.

## Test ids

`balance-sheet-page`, `balance-assets`, `balance-liabilities`, `net-position-trend`, `asset-allocation`; the box ids already used by `NetPositionCard`.
