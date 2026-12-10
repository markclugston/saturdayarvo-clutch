import { useRef, type ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { Card, CardDescription, CardTitle } from '@/components/ui/card'
import { ErrorMessage } from '@/components/ui/error-message'
import type { CashDeltaChart } from '@/lib/api/schemas'
import { useCashAtBankDelta } from './api'
import { CashAtBankBalanceChart } from './CashAtBankBalanceChart'
import { CashAtBankDeltaChart } from './CashAtBankDeltaChart'
import { CASH_PLOT_MIN_HEIGHT } from './chartAxis'
import { asOfText } from './monthText'
import { MonthTotals } from './MonthTotals'
import { usePlotHeight } from './usePlotHeight'

const DELTA_TITLE = 'Cash at Bank Delta'
const BALANCE_TITLE = 'Cash at Bank'

export function CashAtBankTab() {
  const query = useCashAtBankDelta()
  const content = useRef<HTMLDivElement>(null)
  // Each charted currency has two plots to share the screen's height.
  const plots = 2 * (query.data?.charts.filter((chart) => chart.months.length > 0).length ?? 0)
  const plotHeight = usePlotHeight(content, plots, CASH_PLOT_MIN_HEIGHT)

  return (
    <div className="space-y-5" ref={content}>
      {query.isError && !query.isFetching ? (
        <div className="space-y-3">
          <ErrorMessage>Unable to load the dashboard. Please try again.</ErrorMessage>
          <Button onClick={() => void query.refetch()} type="button" variant="secondary">Retry</Button>
        </div>
      ) : query.data ? (
        <Cards charts={query.data.charts} plotHeight={plotHeight} />
      ) : (
        <p className="text-fg-secondary" role="status">Loading dashboard…</p>
      )}
    </div>
  )
}

/** Each currency's Cash at Bank cards. */
function Cards({ charts, plotHeight }: { charts: CashDeltaChart[], plotHeight: number }) {
  if (charts.length === 0) {
    return [BALANCE_TITLE, DELTA_TITLE].map((title) => (
      <ChartCard key={title} title={title}>
        <p className="text-fg-secondary">There are no accounts to chart yet.</p>
      </ChartCard>
    ))
  }

  return [...charts]
    .sort((left, right) => left.currencyCode.localeCompare(right.currencyCode))
    .map((chart) => (
      <CashCards
        chart={chart}
        code={charts.length > 1 ? ` (${chart.currencyCode})` : ''}
        key={chart.currencyCode}
        plotHeight={plotHeight}
      />
    ))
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
