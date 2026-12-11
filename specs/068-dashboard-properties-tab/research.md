# Research: Dashboard Properties Tab

## R1 Cash at Bank fit at 1920×1080 (FR-011, SC-007)

- **Decision**: Test viewport 1920×913 (maximised Chrome on a 1920×1080 Windows screen at 100% scaling: 48 px taskbar, ~119 px tab strip, toolbar and bookmarks bar). `usePlotHeight` takes an optional minimum; Cash at Bank passes `CASH_PLOT_MIN_HEIGHT = 112` (the Balance Sheet trend plot's height), Properties keeps `PLOT_HEIGHT` (152). Card fixed parts (titles, month totals, spacing) are unchanged. Proven by `e2e/dashboard-fit.spec.ts`: one-currency mock, the content panel `main` has `scrollHeight <= clientHeight` and both cards' bottoms lie inside it.
- **Rationale**: Estimated from the code at xl widths (`app-shell.tsx`, `content-panel.tsx`, `card.tsx`, `MonthTotals.tsx`, `CashAtBankBalanceChart.tsx`): fixed parts ≈ 496 px plus 72 px per chart outside the plot leave ≈ 136 px per plot, below the current 152 px floor, so the page would scroll by ≈ 30 px. A 112 px floor leaves ≈ 48 px spare; `usePlotHeight` still grows plots to fill any extra height. The floor keeps the edge case "page scrolls rather than squashing" on shorter windows.
- **Alternatives considered**: Lowering `PLOT_HEIGHT` for every chart (would shrink asset charts' floor without need); trimming month totals or card padding (changes the look of settled components); testing at 1920×945 without a bookmarks bar (passes with less margin and misses common setups).

## R2 Properties fit at 1920×1080 (FR-012, SC-008)

- **Decision**: Same 1920×913 test viewport as R1. Properties passes `PROPERTIES_PLOT_MIN_HEIGHT` to `usePlotHeight` (72, lowered to 48 when the card standard of 2026-12-11 gave the asset card the standard `Card` padding and `space-y-3`, its icon removed). `AssetCard` is compacted: figures `text-xl`, icon `size-8`/`size-4`, card `space-y-2` with `xl:p-3`, section gaps 3 and 1, chart divider `pt-2`; `AssetNetPositionChart` uses its own `LEVEL_ROOM = 12` and `py-0.5` month labels; `PropertiesTab` spaces cards `space-y-2`. Content, order and behaviour are unchanged. Proven by the second test in `e2e/dashboard-fit.spec.ts`: two charted assets, no content panel scroll, both cards inside.
- **Rationale**: User decision (2026-12-11, at convergence) to keep the compact card built during implementation.
- **Alternatives considered**: Leaving the card unchanged at `PLOT_HEIGHT` (two properties scroll); a side-by-side layout (changes the card's stacked layout).

## R3 Balance Sheet "As of" in each total box (FR-010)

- **Decision**: `PositionBoxes` shows `asOfText(latest.month)` under each box's amount; `BalanceSheetPage` drops its single page-level `CardDescription`. Figures, trend and response unchanged.
- **Rationale**: User decision (2026-12-11, at convergence); each box then reads alone, as the Cash at Bank cards do.
- **Alternatives considered**: Keeping the single line under the page (the original 064 layout).
