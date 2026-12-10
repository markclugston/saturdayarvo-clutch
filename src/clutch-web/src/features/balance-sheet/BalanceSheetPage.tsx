import { CardDescription, CardTitle } from '@/components/ui/card'
import { ListLoadError, ListLoading } from '@/components/ui/list'
import { PageHeading } from '@/components/ui/page-heading'
import { asOfText } from '@/features/dashboard/monthText'
import { PositionBoxes } from '@/features/dashboard/PositionBoxes'
import type { BalanceSheetCurrency } from '@/lib/api/schemas'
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

/** The month-end assets and liabilities behind the Dashboard Net Position card, per currency (064). */
export function BalanceSheetPage({ onOpenAsset, onOpenAccount }: BalanceSheetPageProps) {
  const query = useBalanceSheet()
  const sheets = query.data?.sheets

  return (
    <section aria-labelledby="balance-sheet-heading" className="space-y-4" data-testid="balance-sheet-page">
      <div>
        <PageHeading id="balance-sheet-heading">Balance Sheet</PageHeading>
        {query.data && !query.isError && <CardDescription>{asOfText(query.data.month)}</CardDescription>}
      </div>
      {query.isError && !query.isFetching ? (
        <ListLoadError onRetry={() => void query.refetch()}>
          Unable to load the Balance Sheet. Please try again.
        </ListLoadError>
      ) : sheets ? (
        sheets.map((sheet) => (
          <SheetSection
            heading={sheets.length > 1}
            key={sheet.currencyCode}
            onOpenAccount={onOpenAccount}
            onOpenAsset={onOpenAsset}
            sheet={sheet}
          />
        ))
      ) : (
        <ListLoading>Loading Balance Sheet…</ListLoading>
      )}
    </section>
  )
}

function SheetSection({ sheet, heading, onOpenAsset, onOpenAccount }: { sheet: BalanceSheetCurrency, heading: boolean } & BalanceSheetPageProps) {
  const { currencyCode, latest } = sheet

  return (
    <div className="space-y-4">
      {heading && <CardTitle as="h2">{currencyCode}</CardTitle>}
      <PositionBoxes position={sheet} />
      <div className="grid gap-4 lg:grid-cols-2">
        <BalanceLinesCard
          currencyCode={currencyCode}
          emptyMessage="Add an account or an asset to see it here."
          lines={sheet.assets}
          onOpen={onOpenAsset}
          testId="balance-assets"
          title="Assets"
          total={latest.totalAssets}
        />
        <BalanceLinesCard
          currencyCode={currencyCode}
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
          <NetPositionTrendChart currencyCode={currencyCode} trend={sheet.trend} />
        </div>
        <AssetAllocationCard currencyCode={currencyCode} lines={sheet.assets} total={latest.totalAssets} />
      </div>
    </div>
  )
}
