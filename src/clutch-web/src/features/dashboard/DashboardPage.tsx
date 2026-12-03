import { Button } from '@/components/ui/button'
import { Card, CardTitle } from '@/components/ui/card'
import { ErrorMessage } from '@/components/ui/error-message'
import { PageHeading } from '@/components/ui/page-heading'
import type { CashDeltaChart } from '@/lib/api/schemas'
import { useCashAtBankDelta } from './api'
import { CashAtBankDeltaChart } from './CashAtBankDeltaChart'
import { MonthTotals } from './MonthTotals'

const TITLE = 'Cash at Bank (End of Month)'

export function DashboardPage() {
  const query = useCashAtBankDelta()

  return (
    <section aria-labelledby="dashboard-heading" className="space-y-5">
      <PageHeading id="dashboard-heading">Dashboard</PageHeading>
      {query.isError && !query.isFetching ? (
        <div className="space-y-3">
          <ErrorMessage>Unable to load the dashboard. Please try again.</ErrorMessage>
          <Button onClick={() => void query.refetch()} type="button" variant="secondary">Retry</Button>
        </div>
      ) : query.data ? (
        <Charts charts={query.data.charts} />
      ) : (
        <p className="text-fg-secondary" role="status">Loading dashboard…</p>
      )}
    </section>
  )
}

function Charts({ charts }: { charts: CashDeltaChart[] }) {
  if (charts.length === 0) {
    return (
      <Card as="section" className="space-y-3">
        <CardTitle as="h2">{TITLE}</CardTitle>
        <p className="text-fg-secondary">There are no accounts to chart yet.</p>
      </Card>
    )
  }

  return charts.map((chart) => (
    <Card as="section" className="space-y-3" key={chart.currencyCode}>
      <CardTitle as="h2">
        {charts.length > 1 ? `${TITLE} (${chart.currencyCode})` : TITLE}
      </CardTitle>
      <MonthTotals chart={chart} />
      {chart.months.length > 0
        ? <CashAtBankDeltaChart chart={chart} />
        : <p className="text-fg-secondary">The chart appears once there are two month ends of data.</p>}
    </Card>
  ))
}
