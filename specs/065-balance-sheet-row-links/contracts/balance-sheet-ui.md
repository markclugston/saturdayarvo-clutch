# Contract: Balance Sheet row links (UI)

## Props

```ts
// BalanceSheetPage (App.tsx passes these)
onOpenAsset: (assetId: string) => void      // App: openAssets({ page: 'asset', assetId })
onOpenAccount: (accountId: string) => void  // App: as onAccounts, then setSelectedAccountId(accountId)

// BalanceLinesCard
onOpen: (id: string) => void                // Assets card → onOpenAsset, Liabilities card → onOpenAccount
```

## Clickable row (line with `id`)

| Aspect | Shape |
|---|---|
| Pointer | Click anywhere on the row opens it; `cursor-pointer` on the row. |
| Hover | Row tint with the `hover` token across the row (approved §12 difference, plan Complexity Tracking). |
| Keyboard / AT | The name cell holds a `<button type="button">` showing the name; Tab reaches it, Enter/Space open it, focus ring shown; its accessible name is the asset or account name. One open per click (no double firing between row and button). |
| Other cells | Icon, amount, share and share bar unchanged (FR-007). |

## Not clickable (line with `id: null`: Savings, Other)

Plain row as in 064: no button, no pointer, no hover tint (FR-004).

## Destination state

| Line | Screen | Left navigation current | Address | Back |
|---|---|---|---|---|
| Asset | `AssetPage` for the id | Assets | `/assets/{id}` | Balance Sheet (research R1) |
| Account | `AccountDetails` for the id | Accounts | `/` (unchanged; accounts have no address) | as today |
