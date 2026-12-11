# Contract: Dashboard UI

## Tab strip (`DashboardTabs.tsx`)

`DashboardTab = 'cash-at-bank' | 'balance-sheet' | 'properties' | 'mortgages'` (type unchanged).

Shown in this order (FR-001); labels and icons unchanged from 067 and 068:

| Position | Value | Label |
|---|---|---|
| 1 | `balance-sheet` | Balance Sheet |
| 2 | `cash-at-bank` | Cash at Bank |
| 3 | `properties` | Properties |
| 4 | `mortgages` | Mortgages |

`export const DEFAULT_DASHBOARD_TAB: DashboardTab = 'balance-sheet'`

Look, keyboard, `aria-current`, unsaved-changes check and per-tab error boundary: unchanged.

## Default tab (`App.tsx`)

Every Dashboard reset sets the tab to `DEFAULT_DASHBOARD_TAB` (FR-002, FR-003):

| Reset | Today |
|---|---|
| Initial `dashboardTab` state (first load) | `'cash-at-bank'` |
| Sign-in reset after a session ends | `'cash-at-bank'` |
| Dashboard chosen in the left navigation | `'cash-at-bank'` |

No other `'cash-at-bank'` literal is used as a default.
