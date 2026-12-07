import { Fragment, useRef, type ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { Card, CardDescription, CardTitle } from '@/components/ui/card'
import { ErrorMessage } from '@/components/ui/error-message'
import { PageHeading } from '@/components/ui/page-heading'
import type { AssetNetPosition, CashDeltaChart, NetPosition } from '@/lib/api/schemas'
import { useCashAtBankDelta } from './api'
import { AssetNetPositionChart } from './AssetNetPositionChart'
import { CashAtBankBalanceChart } from './CashAtBankBalanceChart'
import { CashAtBankDeltaChart } from './CashAtBankDeltaChart'
import { AssetFigures } from './AssetFigures'
import { asOfText } from './monthText'
import { MonthTotals } from './MonthTotals'
import { NetPositionCard } from './NetPositionCard'
import { usePlotHeight } from './usePlotHeight'

const DELTA_TITLE = 'Cash at Bank Delta'
const BALANCE_TITLE = 'Cash at Bank'
const NET_TITLE = 'Net Position'

export function DashboardPage() {
  const query = useCashAtBankDelta()
  const content = useRef<HTMLElement>(null)
  // Each charted currency has two plots to share the screen's height.
  const plots = 2 * (query.data?.charts.filter((chart) => chart.months.length > 0).length ?? 0)
    + (query.data?.assetNetPositions.filter((asset) => asset.months.length > 0).length ?? 0)
  const plotHeight = usePlotHeight(content, plots)

  return (
    <section aria-labelledby="dashboard-heading" className="space-y-5" ref={content}>
      <PageHeading id="dashboard-heading">Dashboard</PageHeading>
      {query.isError && !query.isFetching ? (
        <div className="space-y-3">
          <ErrorMessage>Unable to load the dashboard. Please try again.</ErrorMessage>
          <Button onClick={() => void query.refetch()} type="button" variant="secondary">Retry</Button>
        </div>
      ) : query.data ? (
        <>
          <Cards charts={query.data.charts} netPositions={query.data.netPositions} plotHeight={plotHeight} />
          {query.data.assetNetPositions.map((asset, index) => (
            <AssetRow asset={asset} key={`${index}:${asset.name}`} plotHeight={plotHeight} />
          ))}
        </>
      ) : (
        <p className="text-fg-secondary" role="status">Loading dashboard…</p>
      )}
    </section>
  )
}

/** Each currency's Net Position card, then its Cash at Bank cards if it has accounts. */
function Cards({ charts, netPositions, plotHeight }: {
  charts: CashDeltaChart[]
  netPositions: NetPosition[]
  plotHeight: number
}) {
  const codes = [...new Set([...charts, ...netPositions].map((item) => item.currencyCode))].sort()
  if (codes.length === 0) {
    return (
      <>
        <NetPositionCard position={undefined} title={NET_TITLE} />
        {[BALANCE_TITLE, DELTA_TITLE].map((title) => (
          <ChartCard key={title} title={title}>
            <p className="text-fg-secondary">There are no accounts to chart yet.</p>
          </ChartCard>
        ))}
      </>
    )
  }

  return codes.map((currencyCode) => {
    const chart = charts.find((each) => each.currencyCode === currencyCode)
    return (
      <Fragment key={currencyCode}>
        <NetPositionCard
          position={netPositions.find((each) => each.currencyCode === currencyCode)}
          title={codes.length > 1 ? `${NET_TITLE} (${currencyCode})` : NET_TITLE}
        />
        {chart && <CashCards chart={chart} code={charts.length > 1 ? ` (${currencyCode})` : ''} plotHeight={plotHeight} />}
      </Fragment>
    )
  })
}

function CashCards({ chart, code, plotHeight }: { chart: CashDeltaChart, code: string, plotHeight: number }) {
  const tooFew = chart.months.length === 0
    && <p className="text-fg-secondary">The chart appears once there are two month ends of data.</p>
  const latest = chart.months.at(-1)
  const asOf = latest && asOfText(latest.month)
  return (
    <>
      <ChartCard asOf={asOf} title={`${BALANCE_TITLE}${code}`}>
        <MonthTotals chart={chart} />
        {tooFew || <CashAtBankBalanceChart chart={chart} plotHeight={plotHeight} />}
      </ChartCard>
      <ChartCard asOf={asOf} title={`${DELTA_TITLE}${code}`}>
        {tooFew || <CashAtBankDeltaChart chart={chart} plotHeight={plotHeight} />}
      </ChartCard>
    </>
  )
}

/** One card per asset: its valuation, position and net position above its net position chart (058). */
function AssetRow({ asset, plotHeight }: { asset: AssetNetPosition, plotHeight: number }) {
  const newest = asset.months.at(-1)
  return (
    <ChartCard asOf={newest && asOfText(newest.month)} title={asset.name}>
      <AssetFigures asset={asset} />
      <AssetNetPositionChart asset={asset} plotHeight={plotHeight} />
    </ChartCard>
  )
}

function ChartCard({ asOf, title, children }: { asOf?: string, title: string, children: ReactNode }) {
  return (
    <Card as="section" className="space-y-3">
      <div>
        <CardTitle as="h2">{title}</CardTitle>
        {asOf && <CardDescription>{asOf}</CardDescription>}
      </div>
      {children}
    </Card>
  )
}
