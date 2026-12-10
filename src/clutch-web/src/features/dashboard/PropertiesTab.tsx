import { useRef } from 'react'
import { Button } from '@/components/ui/button'
import { ErrorMessage } from '@/components/ui/error-message'
import { useProperties } from './api'
import { AssetCard } from './AssetCard'
import { PROPERTIES_PLOT_MIN_HEIGHT } from './chartAxis'
import { usePlotHeight } from './usePlotHeight'

/** The Properties tab: one asset card for each asset with income and expense accounts (068). */
export function PropertiesTab() {
  const query = useProperties()
  const content = useRef<HTMLDivElement>(null)
  const plots = query.data?.assets.filter((asset) => asset.months.length > 0).length ?? 0
  const plotHeight = usePlotHeight(content, plots, PROPERTIES_PLOT_MIN_HEIGHT)

  return (
    <div className="space-y-2" ref={content}>
      {query.isError && !query.isFetching ? (
        <div className="space-y-3">
          <ErrorMessage>Unable to load the properties. Please try again.</ErrorMessage>
          <Button onClick={() => void query.refetch()} type="button" variant="secondary">Retry</Button>
        </div>
      ) : query.data ? (
        query.data.assets.length === 0 ? (
          <p className="text-fg-secondary">There are no properties to show yet.</p>
        ) : (
          query.data.assets.map((asset, index) => (
            <AssetCard asset={asset} key={`${index}:${asset.name}`} plotHeight={plotHeight} />
          ))
        )
      ) : (
        <p className="text-fg-secondary" role="status">Loading properties…</p>
      )}
    </div>
  )
}
