import { ListLoadError, ListLoading } from '@/components/ui/list'
import { PositionBoxes } from '@/features/dashboard/PositionBoxes'
import type { BalanceSheet } from '@/lib/api/schemas'
import { useBalanceSheet } from './api'
import { AssetAllocationCard } from './AssetAllocationCard'
import { BalanceLinesCard } from './BalanceLinesCard'
import { NetPositionTrendChart } from './NetPositionTrendChart'

type BalanceSheetPageProps = {
  /** Opens the edit screen of an asset line's asset (065). */
  onOpenAsset: (assetId: string) => void
  /** Opens the edit screen of a liability line's account (065). */
  onOpenAccount: (accountId: string) => void
}

/** The month-end assets and liabilities behind the Dashboard Net Position card (064). */
export function BalanceSheetPage({ onOpenAsset, onOpenAccount }: BalanceSheetPageProps) {
  const query = useBalanceSheet()

  return (
    <section aria-label="Balance Sheet" className="space-y-4" data-testid="balance-sheet-page">
      {query.isError && !query.isFetching ? (
        <ListLoadError onRetry={() => void query.refetch()}>
          Unable to load the Balance Sheet. Please try again.
        </ListLoadError>
      ) : query.data ? (
        <Sheet onOpenAccount={onOpenAccount} onOpenAsset={onOpenAsset} sheet={query.data} />
      ) : (
        <ListLoading>Loading Balance Sheet…</ListLoading>
      )}
    </section>
  )
}

function Sheet({ sheet, onOpenAsset, onOpenAccount }: { sheet: BalanceSheet } & BalanceSheetPageProps) {
  const { latest } = sheet

  return (
    <div className="space-y-4">
      <PositionBoxes position={sheet} />
      <div className="grid gap-4 lg:grid-cols-2">
        <BalanceLinesCard
          emptyMessage="Add an account or an asset to see it here."
          lines={sheet.assets}
          onOpen={onOpenAsset}
          testId="balance-assets"
          title="Assets"
          total={latest.totalAssets}
        />
        <BalanceLinesCard
          emptyMessage="There are no liabilities at this month end."
          lines={sheet.liabilities}
          onOpen={onOpenAccount}
          testId="balance-liabilities"
          title="Liabilities"
          total={latest.totalLiabilities}
        />
      </div>
      {/* The allocation is as wide as its ring and legend need, and the trend takes the rest of the row. */}
      <div className="flex flex-col gap-4 lg:flex-row">
        <div className="min-w-0 lg:flex-1">
          <NetPositionTrendChart trend={sheet.trend} />
        </div>
        <AssetAllocationCard lines={sheet.assets} total={latest.totalAssets} />
      </div>
    </div>
  )
}
