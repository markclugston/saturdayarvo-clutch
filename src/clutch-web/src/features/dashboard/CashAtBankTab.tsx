import { useQuery } from '@tanstack/react-query'
import { useRef, type ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { Card, CardDescription, CardTitle } from '@/components/ui/card'
import { ErrorMessage } from '@/components/ui/error-message'
import { getAccounts } from '@/features/accounts/api'
import type { CashAtBankDelta } from '@/lib/api/schemas'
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
  const noMonths = query.data?.months.length === 0
  // No months means either no accounts or not yet two month ends of data, which read differently.
  const accounts = useQuery({ queryKey: ['accounts'], queryFn: getAccounts, enabled: noMonths })
  // The two plots share the screen's height.
  const plots = query.data?.months.length ? 2 : 0
  const plotHeight = usePlotHeight(content, plots, CASH_PLOT_MIN_HEIGHT)
  const failed = (query.isError && !query.isFetching) || (noMonths && accounts.isError && !accounts.isFetching)
  const ready = query.data && (!noMonths || accounts.data)

  return (
    <div className="space-y-5" ref={content}>
      {failed ? (
        <div className="space-y-3">
          <ErrorMessage>Unable to load the dashboard. Please try again.</ErrorMessage>
          <Button
            onClick={() => {
              void query.refetch()
              if (noMonths) {
                void accounts.refetch()
              }
            }}
            type="button"
            variant="secondary"
          >
            Retry
          </Button>
        </div>
      ) : ready ? (
        <Cards chart={query.data} noAccounts={noMonths && accounts.data?.length === 0} plotHeight={plotHeight} />
      ) : (
        <p className="text-fg-secondary" role="status">Loading dashboard…</p>
      )}
    </div>
  )
}

/** The two Cash at Bank cards. */
function Cards({ chart, noAccounts, plotHeight }: { chart: CashAtBankDelta, noAccounts: boolean, plotHeight: number }) {
  if (noAccounts) {
    return [BALANCE_TITLE, DELTA_TITLE].map((title) => (
      <ChartCard key={title} title={title}>
        <p className="text-fg-secondary">There are no accounts to chart yet.</p>
      </ChartCard>
    ))
  }

  const tooFew = chart.months.length === 0
    && <p className="text-fg-secondary">The chart appears once there are two month ends of data.</p>
  const latest = chart.months.at(-1)
  const asOf = latest && asOfText(latest.month)
  return (
    <>
      <ChartCard asOf={asOf} title={BALANCE_TITLE}>
        <MonthTotals chart={chart} />
        {tooFew || <CashAtBankBalanceChart chart={chart} plotHeight={plotHeight} />}
      </ChartCard>
      <ChartCard asOf={asOf} title={DELTA_TITLE}>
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
