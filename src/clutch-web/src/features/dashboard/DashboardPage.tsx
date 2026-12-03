import { Fragment, useRef, type ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { Card, CardTitle } from '@/components/ui/card'
import { ErrorMessage } from '@/components/ui/error-message'
import { PageHeading } from '@/components/ui/page-heading'
import type { CashDeltaChart } from '@/lib/api/schemas'
import { useCashAtBankDelta } from './api'
import { CashAtBankBalanceChart } from './CashAtBankBalanceChart'
import { CashAtBankDeltaChart } from './CashAtBankDeltaChart'
import { MonthTotals } from './MonthTotals'
import { usePlotHeight } from './usePlotHeight'

const DELTA_TITLE = 'Cash at Bank Delta (End of Month)'
const BALANCE_TITLE = 'Cash at Bank (End of Month)'

export function DashboardPage() {
  const query = useCashAtBankDelta()
  const content = useRef<HTMLElement>(null)
  // Each charted currency has two plots to share the screen's height.
  const plots = 2 * (query.data?.charts.filter((chart) => chart.months.length > 0).length ?? 0)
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
        <Charts charts={query.data.charts} plotHeight={plotHeight} />
      ) : (
        <p className="text-fg-secondary" role="status">Loading dashboard…</p>
      )}
    </section>
  )
}

function Charts({ charts, plotHeight }: { charts: CashDeltaChart[], plotHeight: number }) {
  if (charts.length === 0) {
    return [BALANCE_TITLE, DELTA_TITLE].map((title) => (
      <ChartCard key={title} title={title}>
        <p className="text-fg-secondary">There are no accounts to chart yet.</p>
      </ChartCard>
    ))
  }

  return charts.map((chart) => {
    const code = charts.length > 1 ? ` (${chart.currencyCode})` : ''
    const tooFew = chart.months.length === 0
      && <p className="text-fg-secondary">The chart appears once there are two month ends of data.</p>
    return (
      <Fragment key={chart.currencyCode}>
        <ChartCard title={`${BALANCE_TITLE}${code}`}>
          <MonthTotals chart={chart} />
          {tooFew || <CashAtBankBalanceChart chart={chart} plotHeight={plotHeight} />}
        </ChartCard>
        <ChartCard title={`${DELTA_TITLE}${code}`}>
          {tooFew || <CashAtBankDeltaChart chart={chart} plotHeight={plotHeight} />}
        </ChartCard>
      </Fragment>
    )
  })
}

function ChartCard({ title, children }: { title: string, children: ReactNode }) {
  return (
    <Card as="section" className="space-y-3">
      <CardTitle as="h2">{title}</CardTitle>
      {children}
    </Card>
  )
}
