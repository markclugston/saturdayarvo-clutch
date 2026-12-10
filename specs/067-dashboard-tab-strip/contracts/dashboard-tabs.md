# UI Contract: Dashboard Tabs

Behaviour is in [spec.md](../spec.md) (FR-001..FR-011). This file holds shapes only.

## Tab value

```ts
export type DashboardTab = 'cash-at-bank' | 'balance-sheet' | 'mortgages'
```

| Value | Label (Title Case) | Content |
|---|---|---|
| `cash-at-bank` | Cash at Bank | `CashAtBankTab` (today's Dashboard body) |
| `balance-sheet` | Balance Sheet | `BalanceSheetPage` |
| `mortgages` | Mortgages | `MortgagesPage` |

Order is the table order. Default and post-sign-out value: `cash-at-bank`.

## `DashboardTabs` (`features/dashboard/DashboardTabs.tsx`)

```ts
type DashboardTabsProps = {
  selected: DashboardTab
  onSelect: (tab: DashboardTab) => void   // called inside useUnsavedChanges().run; not for the current tab
}
```

DOM: `<nav aria-label="Dashboard"><ul>` of `<li><button type="button" aria-current="true"|undefined>`, each an `aria-hidden` icon then its label; same classes and scrolling as `MortgageTabs`. The mortgage strip keeps `aria-label="Mortgages"`.

## `DashboardPage` (`features/dashboard/DashboardPage.tsx`)

```ts
type DashboardPageProps = {
  tab: DashboardTab
  onSelectTab: (tab: DashboardTab) => void
  userId: string                          // passed to MortgagesPage
  onOpenAccount: (accountId: string) => void   // passed to BalanceSheetPage
  onOpenAsset: (assetId: string) => void       // passed to BalanceSheetPage
}
```

DOM: `<section aria-label="Dashboard">` (no `h1`) → `DashboardTabs` → `PageErrorBoundary key={tab}` → tab content. Nothing takes focus on mount.

## `BalanceSheetPage`

Props unchanged. Root becomes `<section aria-label="Balance Sheet">` with no `PageHeading`; "As of" `CardDescription` stays first.

## `App.tsx` state

- Remove `showBalanceSheet`, `showMortgages`; add `dashboardTab: DashboardTab`.
- `PrimaryNavigation` props lose `balanceSheetCurrent`, `mortgagesCurrent`, `onBalanceSheet`, `onMortgages`. Items: Dashboard, Accounts, Assets, Categories.
- `onDashboard` sets `dashboardTab` to `cash-at-bank` (FR-006). `dashboardCurrent` is true whenever the Dashboard shell is shown.
- `openAssets` leaves `showDashboard` and `dashboardTab` as they are (FR-009).
- `pageKey` for the Dashboard is `dashboard`, so tab changes do not remount the shell.
