import { Wallet } from 'lucide-react'
import type { CashDeltaChart } from '@/lib/api/schemas'
import { formatCurrencyAmount } from '@/lib/formatCurrencyAmount'
import { monthText } from './monthText'

/** `2024-01` -> `2023-12`. */
function monthBefore(month: string): string {
  const date = new Date(Date.UTC(Number(month.slice(0, 4)), Number(month.slice(5)) - 2, 1))
  return date.toISOString().slice(0, 7)
}

/** Cash at bank at the end of the last completed month (the chart's last) and the one before it. */
export function MonthTotals({ chart }: { chart: CashDeltaChart }) {
  const last = chart.months.at(-1)
  if (!last) {
    return null
  }
  // A chart with one month has no earlier entry: its total is the last total less the change.
  const decimals = last.total.split('.')[1]?.length ?? 0
  const prior = chart.months.at(-2)?.total
    ?? (Number(last.total) - Number(last.delta)).toFixed(decimals)

  return (
    <div className="grid gap-3 sm:grid-cols-2">
      <Total amount={last.total} currencyCode={chart.currencyCode} label="Latest Month" month={last.month} testId="last-month-total" />
      <Total amount={prior} currencyCode={chart.currencyCode} label="Prior Month" month={monthBefore(last.month)} testId="prior-month-total" />
    </div>
  )
}

function Total({ amount, currencyCode, label, month, testId }: {
  amount: string
  currencyCode: string
  label: string
  month: string
  testId: string
}) {
  return (
    <div className="flex min-w-0 flex-wrap items-center gap-4 rounded-card bg-chart-panel px-4 py-2" data-testid={testId}>
      <span aria-hidden="true" className="flex size-11 shrink-0 items-center justify-center rounded-full bg-chart-forecast-tint text-chart-forecast">
        <Wallet className="size-6" />
      </span>
      <dl>
        <dt className="text-xs font-medium">{label}</dt>
        <dd className="text-2xl font-semibold whitespace-nowrap tabular-nums">{formatCurrencyAmount(amount, currencyCode)}</dd>
        <dd className="text-xs text-fg-secondary">{monthText(month)}</dd>
      </dl>
    </div>
  )
}
