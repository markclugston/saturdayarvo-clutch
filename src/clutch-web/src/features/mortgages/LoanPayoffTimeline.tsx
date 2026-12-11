import { useId, useMemo } from 'react'
import { RefreshCw } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { Tooltip } from '@/components/ui/tooltip'
import type { LoanPayoffTimelineView } from '@/lib/api/schemas'
import { usePinnedList } from '@/lib/usePinnedList'
import { cn } from '@/lib/utils'
import { NO_BALANCES, useActualBalances, type ActualBalances } from './actualBalances'
import { AmortizationSchedule } from './AmortizationSchedule'
import { BurnDownChart } from './BurnDownChart'
import { PayoffBoxes } from './PayoffBoxes'
import { payoffSummary } from './payoffSummary'
import { PayoffTimeline } from './PayoffTimeline'
import type { PaymentFrequency } from './repaymentDates'
import { calculateSchedule, type ScheduledPeriod, type ScheduleInputs } from './scheduleCalculation'

const SWITCH_LABEL: Record<LoanPayoffTimelineView, string> = {
  Burndown: 'Show Amortization Schedule',
  Schedule: 'Show Burndown Chart',
}

const SHOWING: Record<LoanPayoffTimelineView, string> = {
  Burndown: 'Showing Burndown Chart',
  Schedule: 'Showing Amortization Schedule',
}

type LoanPayoffTimelineProps = {
  /** The card heading; defaults to "Amortization Schedule". */
  title?: string
  view: LoanPayoffTimelineView
  /** The switch button was activated; the parent changes `view`. */
  onSwitch: () => void
  /** True for a saved mortgage; a new, unsaved one shows the enter-details prompt. */
  saved: boolean
  /** Saved Duration of the selected mortgage; undefined for a new, unsaved one. */
  duration?: number
  /** Saved Disbursal Date and Payment Frequency of the selected mortgage. */
  disbursalDate?: string
  paymentFrequency?: PaymentFrequency
  /** The Mortgage Account drop-down's current selection; none when undefined. */
  accountId?: string
  /** The form's valid calculation inputs; the Bank Schedule is calculated from them. */
  calculation?: ScheduleInputs
  /** The form's valid interest rate changes, for the table's Forecast Balance. */
  rateChanges?: ScheduleInputs['rateChanges']
  /** The rate in force today, as the mortgage details hold it; shown on the Burndown. */
  currentRate?: string
}

/**
 * One card showing the burndown or the amortization schedule, with a switch at its top right.
 * With the schedule, the card stops at the top of the page while its rows scroll.
 */
export function LoanPayoffTimeline({
  title = 'Amortization Schedule',
  view,
  onSwitch,
  saved,
  duration,
  disbursalDate,
  paymentFrequency,
  accountId,
  calculation,
  rateChanges,
  currentRate,
}: LoanPayoffTimelineProps) {
  const schedule = useMemo(
    () => (calculation ? calculateSchedule(calculation) ?? undefined : undefined),
    [calculation],
  )
  const label = SWITCH_LABEL[view]
  const { trackRef, listRef, spacerRef } = usePinnedList()
  const burndown = { calculation, currentRate, saved, schedule }
  // Several cards can share a page, so each heading has an id of its own.
  const headingId = useId()

  return (
    <div className="flex min-w-0 flex-1 flex-col [overflow-anchor:none]" ref={trackRef}>
      <section
        aria-labelledby={headingId}
        data-slot="amortization-card"
        className={cn(
          'flex min-w-0 flex-1 flex-col rounded-card bg-card p-4 xl:p-5',
          view === 'Schedule' && 'sticky top-0',
        )}
      >
        <div className="mb-3">
          {/* The switch stays level with the heading, whatever follows beneath it. */}
          <div className="flex items-center justify-between gap-3">
            <h2
              className={cn('font-semibold', view === 'Burndown' ? 'text-xl' : 'text-base')}
              id={headingId}
            >
              {title}
            </h2>
            <Tooltip content={label}>
              <Button aria-label={label} onClick={onSwitch} size="icon" type="button" variant="icon">
                <RefreshCw aria-hidden="true" className="size-4" />
              </Button>
            </Tooltip>
          </div>
          {view === 'Burndown' && <p className="text-sm text-fg-secondary">Your Mortgage Balance Over Time</p>}
        </div>
        <p className="sr-only" role="status">{SHOWING[view]}</p>
        {view === 'Burndown'
          ? (accountId === undefined
              ? <Burndown {...burndown} balances={NO_BALANCES} />
              : <AccountBurndown {...burndown} accountId={accountId} />)
          : (
            <AmortizationSchedule
              accountId={accountId}
              disbursalDate={disbursalDate}
              duration={duration}
              listRef={listRef}
              paymentFrequency={paymentFrequency}
              rateChanges={rateChanges}
              schedule={schedule}
            />
          )}
      </section>
      <div aria-hidden="true" className="shrink-0" ref={spacerRef} />
    </div>
  )
}

type BurndownProps = Pick<LoanPayoffTimelineProps, 'calculation' | 'currentRate' | 'saved'> & {
  schedule?: ScheduledPeriod[]
}

/** Reads the account's balances once, through the schedule table's own request. */
function AccountBurndown({ accountId, ...props }: BurndownProps & { accountId: string }) {
  const { calculation } = props
  const balances = useActualBalances(accountId, {
    duration: calculation?.duration,
    disbursalDate: calculation?.disbursalDate,
    paymentFrequency: calculation?.paymentFrequency,
    rateChanges: calculation?.rateChanges,
  })
  return <Burndown {...props} balances={balances} />
}

/** The information boxes, the balance chart and the payoff timeline, all from one Payoff Summary. */
function Burndown({ balances, calculation, currentRate, saved, schedule }: BurndownProps & { balances: ActualBalances }) {
  const { status, balances: actual, forecast } = balances
  const summary = useMemo(
    () => (calculation && schedule
      ? payoffSummary({ ...calculation, schedule, actual: { status, balances: actual, forecast } })
      : null),
    [calculation, schedule, status, actual, forecast],
  )
  const chart = (
    <BurnDownChart
      balances={balances}
      currentRate={currentRate}
      disbursalDate={calculation?.disbursalDate}
      openingBalanceCents={calculation?.openingBalanceCents}
      saved={saved}
      schedule={schedule}
      summary={summary}
    />
  )
  // A new mortgage without details shows only the chart's prompt.
  if (!saved && !schedule) {
    return chart
  }
  return (
    <div className="flex min-h-0 min-w-0 flex-1 flex-col gap-4">
      <PayoffBoxes
        currencyCode={balances.currencyCode}
        summary={summary}
        // A paid off mortgage has no forecast (043 FR-015).
        terms={summary?.paidOff ? null : balances.terms ?? null}
      />
      {chart}
      <PayoffTimeline disbursalDate={calculation?.disbursalDate} summary={summary} />
    </div>
  )
}
