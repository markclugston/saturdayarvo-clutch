import { ArrowDown, ArrowUp, Minus, Wallet } from 'lucide-react'
import { StatusChip } from '@/components/ui/status-chip'
import type { CashDeltaChart } from '@/lib/api/schemas'
import { formatCurrencyAmount } from '@/lib/formatCurrencyAmount'
import { signedAmount } from './chartAxis'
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
  const previous = chart.months.at(-2)
  const prior = previous?.total ?? (Number(last.total) - Number(last.delta)).toFixed(decimals)

  return (
    <div className="flex flex-wrap gap-3">
      <Total amount={last.total} change={last.delta} currencyCode={chart.currencyCode} label="Latest Month" month={last.month} testId="last-month-total" />
      <Total amount={prior} change={previous?.delta} currencyCode={chart.currencyCode} label="Prior Month" month={monthBefore(last.month)} testId="prior-month-total" />
    </div>
  )
}

function Total({ amount, change, currencyCode, label, month, testId }: {
  amount: string
  /** This month's total less the month before's; absent when there is no earlier month to compare. */
  change: string | undefined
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
      <dl className="flex min-w-0 flex-wrap items-center gap-x-4 gap-y-1">
        <div>
          <dt className="text-xs font-medium">{label}</dt>
          <dd className="text-2xl font-semibold whitespace-nowrap tabular-nums">{formatCurrencyAmount(amount, currencyCode)}</dd>
          <dd className="text-xs text-fg-secondary">{monthText(month)}</dd>
        </div>
        {change !== undefined && (
          <div>
            <dt className="sr-only">Change</dt>
            <dd className="flex flex-col items-start gap-1" data-testid="month-change">
              <ChangeBadge change={change} currencyCode={currencyCode} />
              <span className="text-xs text-fg-secondary">vs {monthText(monthBefore(month))}</span>
            </dd>
          </div>
        )}
      </dl>
    </div>
  )
}

/** The direction is carried by the icon, the sign and the screen-reader word, not the colour alone. */
function ChangeBadge({ change, currencyCode }: { change: string, currencyCode: string }) {
  const value = Number(change)
  const { status, Icon, direction } = value > 0
    ? { status: 'success', Icon: ArrowUp, direction: 'Increase' } as const
    : value < 0
      ? { status: 'danger', Icon: ArrowDown, direction: 'Decrease' } as const
      : { status: 'warning', Icon: Minus, direction: 'No change' } as const

  return (
    <StatusChip className="whitespace-nowrap tabular-nums" icon={<Icon className="size-3.5" />} status={status}>
      <span className="sr-only">{direction} </span>
      {signedAmount(change, currencyCode)}
    </StatusChip>
  )
}
