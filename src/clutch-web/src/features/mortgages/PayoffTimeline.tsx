import { cn } from '@/lib/utils'
import { earlierText, monthYear, type PayoffSummary } from './payoffSummary'
import { daysBetween } from './repaymentDates'

/**
 * The label column and the time scale beside it, shared by both rows. On a narrow screen each label sits above its
 * scale, which then has the card's width.
 */
const COLUMNS = 'grid grid-cols-1 items-start gap-x-4 sm:grid-cols-[6.5rem_minmax(0,1fr)]'
/** Room right of the scale for the date after the later end. */
const SCALE = 'mr-20 min-w-0 sm:col-start-2 sm:row-start-1'
/** From a bar's end to past its date, where the difference can start. */
const PAST_DATE = '5.5rem'

const BAR_CLASSES = {
  bank: { bar: 'bg-chart-track', dot: 'bg-chart-schedule' },
  forecast: { bar: 'bg-linear-to-r from-chart-bar to-chart-bar/80', dot: 'bg-chart-actual' },
}

type RowProps = {
  row: keyof typeof BAR_CLASSES
  label: string
  /** The payoff date, written after the bar's end. */
  date: string | null | undefined
  /** How far along the time scale the bar ends, in percent; null draws no bar. */
  end: number | null
  /** How much earlier the forecast ends, written between its date and the later end. */
  difference?: string
}

/** A thin dashed upright framing the difference at one side. */
function Upright() {
  return (
    <svg aria-hidden="true" className="h-6 w-px shrink-0 text-chart-schedule" data-part="upright">
      <line stroke="currentColor" strokeDasharray="3 3" x1="0.5" x2="0.5" y1="0" y2="24" />
    </svg>
  )
}

function Row({ row, label, date, end, difference }: RowProps) {
  return (
    <dl className={COLUMNS} data-row={row}>
      <dt className="text-xs/6 font-medium sm:col-start-1 sm:row-start-1">{label}</dt>
      <dd className={cn(SCALE, 'relative h-6')}>
        {end !== null && (
          <span aria-hidden="true">
            <span
              className={cn('absolute top-1.5 left-0 block h-3 rounded-full', BAR_CLASSES[row].bar)}
              data-part="bar"
              style={{ width: `${end}%` }}
            />
            <span
              className={cn('absolute top-1 block size-4 -translate-x-1/2 rounded-full', BAR_CLASSES[row].dot)}
              data-part="end-dot"
              style={{ left: `${end}%` }}
            />
          </span>
        )}
        <span
          className="absolute top-0 text-xs/6 font-medium whitespace-nowrap tabular-nums"
          data-part="end-date"
          style={{ left: end === null ? 0 : `calc(${end}% + 1rem)` }}
        >
          {monthYear(date)}
        </span>
      </dd>
      {difference !== undefined && (
        // Laid over the scale: beside the date where it fits, otherwise on the line below.
        <dd
          className={cn(SCALE, 'flex flex-wrap text-xs/6 font-medium whitespace-nowrap text-chart-actual-text tabular-nums')}
          data-part="difference"
        >
          <span
            aria-hidden="true"
            className="h-6 max-w-full"
            data-part="offset"
            style={{ width: end === null ? '2rem' : `calc(${end}% + ${PAST_DATE})` }}
          />
          <span className="flex flex-1 items-center gap-2">
            <Upright />
            <span aria-hidden="true" className="hairline-t min-w-2 flex-1" data-part="frame" />
            {difference}
            <span aria-hidden="true" className="hairline-t min-w-2 flex-1" data-part="frame" />
            <Upright />
          </span>
        </dd>
      )}
    </dl>
  )
}

/**
 * Bank Schedule against Your Forecast on one time scale from the Disbursal Date to the later payoff date, with
 * how much earlier the forecast ends between the two ends.
 */
export function PayoffTimeline({ summary, disbursalDate }: { summary: PayoffSummary | null, disbursalDate?: string }) {
  const bank = summary?.bankPayoffDate
  const forecast = summary?.forecastPayoffDate
  const latest = forecast && bank && forecast > bank ? forecast : bank
  const along = (date: string | null | undefined) => (date && latest && disbursalDate
    ? (100 * daysBetween(disbursalDate, date)) / Math.max(1, daysBetween(disbursalDate, latest))
    : null)
  return (
    <figure aria-label="Payoff Timeline" className="flex flex-col gap-1">
      <Row date={bank} end={along(bank)} label="Bank Schedule" row="bank" />
      <Row date={forecast} difference={earlierText(summary)} end={along(forecast)} label="Your Forecast" row="forecast" />
    </figure>
  )
}
