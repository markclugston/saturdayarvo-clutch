# Contract: Assets UI Changes

Base: `specs/029-asset-register/contracts/assets-ui.md`, list standard (`clutch-ui-style` §12).

## Assets list (`AssetsPage.tsx`)

| Element | Savings row | User rows |
|---|---|---|
| Position | first, one per currency | after Savings, unchanged order |
| Name cell | "Savings" plus a `System` chip; the chip's accessible text is "System asset calculated from your accounts" (FR-005) | unchanged |
| Description cell | "Calculated from your accounts" (secondary text) | unchanged |
| Valuation cell | amount as other rows; date line only when `valuationDate` is not null | unchanged |
| Actions cell | present and empty: no Edit, no Delete (FR-006) | Edit, Delete |
| Key | `savings-{currencyCode}` | asset id |

- The empty state (`EMPTY_MESSAGE`, `ListEmpty`) is removed: the list always has a Savings row.
- Totals rows unchanged; they now include Savings.
- Deviation from §12 limited to the actions cell, the chip and the fixed first position, approved by the user (plan Complexity Tracking).

## Asset form (`AssetPage.tsx`, `assetDraft.ts`)

- `validateAssetDraft` gains the names of the user's other assets (from `useQuery({ queryKey: assetsQueryKey, queryFn: listAssets })`, user rows only, excluding the asset being edited). The query uses the cache when present and fetches the list when the page is opened directly (`/assets/new`, `/assets/{id}`), so the duplicate rule always runs in the browser (SEC-004). Save stays disabled until the list has loaded.
- Shows the reserved and duplicate name errors on the Name field with the messages in [data-model.md](../data-model.md), compared with `nameKey` after trimming. A server 400 on `name` shows on the same field, as today.
