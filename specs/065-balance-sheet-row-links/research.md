# Research: Balance Sheet Row Links

## R1 Back from an asset opened on the Balance Sheet

- **Finding**: The spec assumes Back already returns to the Balance Sheet. It does not: `openAssets` and the `popstate` handler in `src/clutch-web/src/App.tsx` clear `showBalanceSheet`, so Back to `/` shows Accounts (the Dashboard survives only because `showDashboard` is never cleared there).
- **Decision**: Leave `showBalanceSheet` set when opening Assets and when following Back or Forward to an Assets path, as `showDashboard` already is. The asset route still renders first and `balanceSheetCurrent` is already false while Assets shows. Every other destination clears it in its own handler, as now.
- **Rationale**: Meets US1 scenario 2 with the pattern the Dashboard already uses; no new URL for the Balance Sheet.
- **Alternatives considered**: A `/balance-sheet` URL (adds an unrequested route, ARC-001); a flag only for Balance Sheet opens (two paths to the same screen, and Forward then Back would lose it).
