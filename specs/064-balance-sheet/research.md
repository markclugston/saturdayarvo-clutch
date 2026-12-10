# Research: Balance Sheet Tab

Open items from Technical Context, resolved from the code.

## R1 Line icons

- **Decision**: Every asset line uses Lucide `Gem`, the Savings line `PiggyBank`, every liability line `CreditCard`.
- **Rationale**: `Asset` has no type (`src/Clutch.API/Domain/Assets/Asset.cs`), so the mockup's per-type icons cannot be chosen. `Gem` and `CreditCard` are already the Total Assets and Total Liabilities icons (`features/dashboard/NetPositionCard.tsx`).
- **Alternatives**: Adding an asset type field (unrequested, ARC-001). Icons guessed from the asset name (unreliable).

## R2 Ring colours

- **Decision**: Add `--chart-category-1` to `--chart-category-6` to `src/clutch-web/src/index.css` in both themes, exposed as `chart-category-1..6`. Each must reach 3:1 against the card surface (WCAG 1.4.11) and be distinct from its neighbours. Segment *n* and its legend dot use category *n*; "Other" uses category 6.
- **Rationale**: The existing chart tokens hold only a few distinct hues (forecast, actual, schedule, bar), not six. The style guide requires tokens only, and changes in code first.
- **Alternatives**: Reusing status colours (danger, warning) would make allocation segments read as good or bad.

## R3 No data

- **Decision**: When no currency has data by the month end, the response holds one sheet in the default currency (`AUD`, as `Savings`) with zero totals, no lines, no prior and an empty trend.
- **Rationale**: Spec edge case: "zero totals and empty messages, not an error". `NetPosition` returns no card in that case, and the page still needs a currency to format $0.00.
- **Alternatives**: An empty array with the page inventing zeros (puts a currency rule in the UI).
