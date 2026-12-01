import { useEffect, useId, useLayoutEffect, useMemo, useRef, useState, type KeyboardEvent, type PointerEvent, type RefObject } from 'react'
import { formatCurrencyAmount } from '@/lib/formatCurrencyAmount'
import { balancePoints, useActualBalances, type BalancePoint } from './actualBalances'
import { ENTER_DETAILS_MESSAGE } from './AmortizationSchedule'
import {
  areaPath,
  clientXToViewBox,
  labelPosition,
  monotonePath,
  nearestIndex,
  yearStepIndex,
  type ChartPoint,
} from './chartGeometry'
import { formatCents } from './formatCents'
import { formatDisplayDate } from './loanDraft'
import { daysBetween, type PaymentFrequency } from './repaymentDates'
import type { ScheduleInputs, ScheduledPeriod } from './scheduleCalculation'

export const NOT_CALCULATED_CHART_MESSAGE = 'The burn down will appear once the schedule is calculated.'

type BurnDownChartProps = {
  /** True for a saved mortgage; a new, unsaved one shows the enter-details prompt instead. */
  saved: boolean
  /** The calculated Bank Schedule with its start; absent draws the empty frame. */
  schedule?: ScheduledPeriod[]
  openingBalanceCents?: number
  disbursalDate?: string
  /** With the Disbursal Date, build the same balances request as the schedule table. */
  paymentFrequency?: PaymentFrequency
  duration?: number
  /** The form's valid interest rate changes, for the Forecast Balance. */
  rateChanges?: ScheduleInputs['rateChanges']
  /** The Mortgage Account selection, saved or not; its Actual Balances are plotted when there is a schedule. */
  accountId?: string
}

/** What the chart knows about the Actual Balance series. */
type Actual = {
  /** The account resolves: the legend lists Actual Balance. */
  selected: boolean
  /** Ready balances with a schedule row each; empty while loading, after a failure or with none. */
  ready: boolean
  points: BalancePoint[]
  /** Forecast Balances after the last Actual Balance, each with a schedule row; empty without a forecast. */
  forecast: BalancePoint[]
  currencyCode: string
}

const NO_ACTUAL: Actual = { selected: false, ready: false, points: [], forecast: [], currencyCode: '' }

const GUIDES = [60, 110, 160, 210]
const PLOT_LEFT = 70
/** Space right of the plot, in viewBox units. */
const PLOT_RIGHT_MARGIN = 20
const PLOT_TOP = 30
const PLOT_BOTTOM = 260
const Y_INTERVALS = 4
const X_TICKS = 5
/** The Actual Balance area is a solid fill of its three-colour gradient, not hatched. */
const ACTUAL_FILL_OPACITY = 0.5
/** The forecast area is fainter than the Actual Balance it continues. */
const FORECAST_FILL_OPACITY = 0.25
/** Diagonal hatch: tile size in viewBox units. Line width and strength are theme tokens in index.css. */
const HATCH_SPACING = 5
/** The viewBox is always 300 units tall; its width follows the chart box, never narrower than 2:1. */
const VIEW_HEIGHT = 300
const MIN_VIEW_WIDTH = 600
/** Hover band width in viewBox units (at least 6, R5). */
const BAND_WIDTH = 8
const KEY_INSTRUCTIONS = 'Use the arrow keys, Home, End, Page Up and Page Down to read values; Escape hides them.'
const compactDollars = new Intl.NumberFormat('en-US', { notation: 'compact', maximumFractionDigits: 1 })

/** The viewBox width and where the plot ends in it. */
type Layout = { width: number, plotRight: number }

function layoutFor(width: number): Layout {
  return { width, plotRight: width - PLOT_RIGHT_MARGIN }
}

/** A viewBox width that fills the observed box at the fixed height, so the chart spans the card's width. */
function useViewWidth(): [(element: HTMLElement | null) => void, number] {
  const [width, setWidth] = useState(MIN_VIEW_WIDTH)
  const [element, setElement] = useState<HTMLElement | null>(null)
  useEffect(() => {
    if (element === null || typeof ResizeObserver === 'undefined') {
      return
    }
    const measure = () => {
      const { clientWidth, clientHeight } = element
      setWidth(clientWidth > 0 && clientHeight > 0
        ? Math.max(MIN_VIEW_WIDTH, Math.round((VIEW_HEIGHT * clientWidth) / clientHeight))
        : MIN_VIEW_WIDTH)
    }
    const observer = new ResizeObserver(measure)
    observer.observe(element)
    measure()
    return () => observer.disconnect()
  }, [element])
  return [setElement, width]
}

/** Smallest 1, 2, 2.5 or 5 times a power of ten that is at least `value`. */
function niceMaximum(value: number): number {
  const magnitude = 10 ** Math.floor(Math.log10(value))
  return [1, 2, 2.5, 5, 10].map((step) => step * magnitude).find((candidate) => candidate >= value) ?? value
}

/** "$125K", or "-$125K" below zero. */
function tickLabel(value: number): string {
  return value < 0 ? `-$${compactDollars.format(-value)}` : `$${compactDollars.format(value)}`
}

type BalanceAxis = {
  upper: number
  lower: number
  ticks: number[]
  /** Y of a balance in dollars. */
  y: (value: number) => number
  /** Horizontal guide positions: the fixed four, or one per tick once the axis goes below $0. */
  guides: number[]
}

/**
 * The balance axis in dollars: $0 to a nice maximum covering the Opening Balance and every point, extended below $0
 * for negative Actual Balances.
 */
function balanceAxis(openingBalanceCents: number, points: BalancePoint[]): BalanceAxis {
  let largest = openingBalanceCents / 100
  let smallest = 0
  for (const point of points) {
    largest = Math.max(largest, point.value)
    smallest = Math.min(smallest, point.value)
  }
  const upper = niceMaximum(largest)
  const step = upper / Y_INTERVALS
  const below = smallest < 0 ? Math.ceil(-smallest / step) : 0
  const lower = -below * step
  const ticks = Array.from({ length: Y_INTERVALS + below + 1 }, (_, index) =>
    below === 0 ? (upper * index) / Y_INTERVALS : (index - below) * step)
  const y = (value: number) => PLOT_BOTTOM - ((PLOT_BOTTOM - PLOT_TOP) * (value - lower)) / (upper - lower)
  return { upper, lower, ticks, y, guides: below === 0 ? GUIDES : ticks.map(y) }
}

type Series = 'schedule' | 'actual' | 'forecast'

/** Element ids for one chart's gradients and clip path (unique per chart, R2). */
type ChartIds = { schedule: string, actual: string, forecast: string, legendSchedule: string, legendActual: string, legendForecast: string, hatch: string, hatchMask: string, fade: string, fadeMask: string }

/** Written out in full: Tailwind only generates class names it can read in the source. */
const STOP_CLASSES: Record<Series, [string, string, string]> = {
  schedule: ['text-chart-schedule-start', 'text-chart-schedule-mid', 'text-chart-schedule-end'],
  actual: ['text-chart-actual-start', 'text-chart-actual-mid', 'text-chart-actual-end'],
  forecast: ['text-chart-forecast-start', 'text-chart-forecast-mid', 'text-chart-forecast-end'],
}

function GradientStops({ series }: { series: Series }) {
  const [start, mid, end] = STOP_CLASSES[series]
  return (
    <>
      <stop className={start} offset="0" stopColor="currentColor" />
      <stop className={mid} offset="0.5" stopColor="currentColor" />
      <stop className={end} offset="1" stopColor="currentColor" />
    </>
  )
}

/** Which series the legend lists besides Bank Schedule. */
type Listed = { withActual: boolean, withForecast: boolean }

/** Where each legend sample starts; the legend keeps its place relative to the right edge. */
function legendPositions(width: number, { withActual, withForecast }: Listed): Record<Series, number> {
  if (withForecast) {
    return { schedule: width - 410, actual: width - 280, forecast: width - 150 }
  }
  const last = width - 200
  return { schedule: withActual ? width - 330 : last, actual: last, forecast: last }
}

/** The Y range a series' line covers, highest point first. */
type Span = { from: number, to: number }

/** Each series' line range; null where it has no line. */
type Spans = Record<Series, Span | null>

const NO_SPANS: Spans = { schedule: null, actual: null, forecast: null }

/** One pass rather than `Math.min(...ys)`: a long schedule has more points than a call can take as arguments. */
function spanOf(points: ChartPoint[]): Span | null {
  let from = Number.POSITIVE_INFINITY
  let to = Number.NEGATIVE_INFINITY
  for (const { y } of points) {
    from = Math.min(from, y)
    to = Math.max(to, y)
  }
  return points.length > 0 ? { from, to } : null
}

/**
 * Each series gradient runs top to bottom over its own line, so all three colours show along every line and the area
 * beneath matches it at each height. Legend gradients span each sample.
 */
function Gradients({ ids, layout, spans }: { ids: ChartIds, layout: Layout, spans: Spans }) {
  const listed: Series[] = spans.forecast ? ['schedule', 'actual', 'forecast'] : ['schedule', 'actual']
  const legendIds: Record<Series, string> = { schedule: ids.legendSchedule, actual: ids.legendActual, forecast: ids.legendForecast }
  return (
    <defs>
      {listed.map((series) => (
        <linearGradient
          data-series={series}
          gradientUnits="userSpaceOnUse"
          id={ids[series]}
          key={series}
          x1="0"
          x2="0"
          y1={spans[series]?.from ?? PLOT_TOP}
          y2={spans[series]?.to ?? PLOT_BOTTOM}
        >
          <GradientStops series={series} />
        </linearGradient>
      ))}
      {listed.map((series) => (
        <linearGradient
          data-part="legend-gradient"
          data-series={series}
          gradientUnits="objectBoundingBox"
          id={legendIds[series]}
          key={`legend-${series}`}
          x1="0"
          x2="1"
          y1="0"
          y2="0"
        >
          <GradientStops series={series} />
        </linearGradient>
      ))}
      {/* The areas are filled with the series gradient, then masked to diagonal lines so the colours follow the line. */}
      <pattern
        height={HATCH_SPACING}
        id={ids.hatch}
        patternTransform="rotate(45)"
        patternUnits="userSpaceOnUse"
        width={HATCH_SPACING}
      >
        <line className="[stroke-width:var(--chart-hatch-width)]" stroke="white" x1="0" x2="0" y1="0" y2={HATCH_SPACING} />
      </pattern>
      <mask height={VIEW_HEIGHT} id={ids.hatchMask} maskUnits="userSpaceOnUse" width={layout.width} x="0" y="0">
        <rect fill={`url(#${ids.hatch})`} height={VIEW_HEIGHT} width={layout.width} x="0" y="0" />
      </mask>
      {/* Each area fades from its own top edge to transparent at its bottom (bounding-box units). */}
      <linearGradient id={ids.fade} x1="0" x2="0" y1="0" y2="1">
        <stop offset="0" stopColor="white" stopOpacity="1" />
        <stop offset="1" stopColor="white" stopOpacity="0" />
      </linearGradient>
      {/* Wider than the area, so the mask never thins the edge two areas share. */}
      <mask id={ids.fadeMask} maskContentUnits="objectBoundingBox">
        <rect fill={`url(#${ids.fade})`} height="1" width="2" x="-0.5" y="0" />
      </mask>
    </defs>
  )
}

function Guides({ guides, layout }: { guides: number[], layout: Layout }) {
  return (
    <>
      {guides.map((y) => (
        <line className="opacity-30" key={y} stroke="currentColor" strokeWidth="1" x1={PLOT_LEFT} x2={layout.plotRight} y1={y} y2={y} />
      ))}
    </>
  )
}

function Frame({ listed, ids, layout }: { listed: Listed, ids: ChartIds, layout: Layout }) {
  const { schedule: scheduleLegendX, actual: actualLegendX, forecast: forecastLegendX } = legendPositions(layout.width, listed)
  return (
    <>
      <line stroke="currentColor" strokeWidth="1.5" x1={PLOT_LEFT} x2={layout.plotRight} y1={PLOT_BOTTOM} y2={PLOT_BOTTOM} />
      <line stroke="currentColor" strokeWidth="1.5" x1="70" x2="70" y1="30" y2="260" />
      <text fill="currentColor" fontSize="12" textAnchor="middle" transform="rotate(-90 20 145)" x="20" y="145">
        Balance ($)
      </text>
      <text fill="currentColor" fontSize="12" textAnchor="middle" x={(PLOT_LEFT + layout.plotRight) / 2} y="294">
        Repayment Date
      </text>
      <g data-part="legend" data-series="schedule">
        <rect fill={`url(#${ids.legendSchedule})`} height="3" width="24" x={scheduleLegendX} y="13.5" />
        <text className="text-fg-secondary" fill="currentColor" fontSize="12" x={scheduleLegendX + 30} y="19">
          Bank Schedule
        </text>
      </g>
      {listed.withActual && (
        <g data-part="legend" data-series="actual">
          <rect fill={`url(#${ids.legendActual})`} height="3" width="24" x={actualLegendX} y="13.5" />
          <text className="text-fg-secondary" fill="currentColor" fontSize="12" x={actualLegendX + 30} y="19">
            Actual Balance
          </text>
        </g>
      )}
      {listed.withForecast && (
        <g data-part="legend" data-series="forecast">
          <rect fill={`url(#${ids.legendForecast})`} height="3" width="24" x={forecastLegendX} y="13.5" />
          <text className="text-fg-secondary" fill="currentColor" fontSize="12" x={forecastLegendX + 30} y="19">
            Forecast Balance
          </text>
        </g>
      )}
    </>
  )
}

/** One date the hover label can show: the Disbursal Date, then each schedule row (data-model.md). */
type PlottedDate = {
  date: string
  x: number
  /** The Opening Balance at the Disbursal Date, else the row's closing balance. */
  bankCents: number
  bankY: number
  /** The row's Actual Balance; never at the Disbursal Date. */
  actual?: { point: BalancePoint, y: number }
  /** The row's Forecast Balance; never at the Disbursal Date or on an Actual Balance row. */
  forecast?: { point: BalancePoint, y: number }
}

/** Who moved the label last decides whether the pointer leaving hides it (FR-009a). */
type HoverState = {
  index: number
  source: 'pointer' | 'keyboard'
} | null

/** Everything the plotted chart draws that does not change while hovering (memoised, SC-003). */
type Plot = {
  dates: PlottedDate[]
  /** Ascending x of every plotted date. */
  xs: number[]
  scheduleLine: string
  scheduleArea: string
  actualLine: string
  actualArea: string
  /** Both start at the last Actual Balance; empty without a forecast. */
  forecastLine: string
  forecastArea: string
  spans: Spans
  /** The one Actual Balance, drawn as a dot. */
  single: ChartPoint | null
  yTicks: { value: number, y: number }[]
  xTicks: { date: string, year: string, x: number }[]
}

function plotGeometry(
  schedule: ScheduledPeriod[],
  openingBalanceCents: number,
  disbursalDate: string,
  axis: BalanceAxis,
  actualPoints: BalancePoint[],
  forecastPoints: BalancePoint[],
  plotRight: number,
): Plot {
  const finalDate = schedule[schedule.length - 1]?.date ?? disbursalDate
  const totalDays = Math.max(1, daysBetween(disbursalDate, finalDate))
  const x = (date: string) => PLOT_LEFT + ((plotRight - PLOT_LEFT) * daysBetween(disbursalDate, date)) / totalDays
  const { y } = axis
  const zeroY = y(0)

  const dates = [disbursalDate, ...schedule.map((period) => period.date)]
  const xs = dates.map(x)
  const bank: ChartPoint[] = [
    { x: xs[0] ?? PLOT_LEFT, y: y(openingBalanceCents / 100) },
    ...schedule.map((period, index) => ({ x: xs[index + 1] ?? PLOT_LEFT, y: y(period.closingCents / 100) })),
  ]
  const actual = actualPoints.map((point) => ({ x: x(point.date), y: y(point.value) }))
  // The Actual Balance line begins at the starting balance on the Disbursal Date, then moves to its first value.
  const actualDrawn: ChartPoint[] = actual.length > 0
    ? [{ x: xs[0] ?? PLOT_LEFT, y: y(openingBalanceCents / 100) }, ...actual]
    : []

  const xTicks: Plot['xTicks'] = []
  for (let index = 0; index < X_TICKS; index += 1) {
    const date = dates[Math.round((index * (dates.length - 1)) / (X_TICKS - 1))] ?? disbursalDate
    const year = date.slice(0, 4)
    if (xTicks[xTicks.length - 1]?.year !== year) {
      xTicks.push({ date, year, x: x(date) })
    }
  }

  // The forecast continues from the last Actual Balance point.
  const lastActual = actual[actual.length - 1]
  const forecast = forecastPoints.map((point) => ({ x: x(point.date), y: y(point.value) }))
  const forecastDrawn: ChartPoint[] = lastActual && forecast.length > 0 ? [lastActual, ...forecast] : []

  const byDate = (points: BalancePoint[], drawn: ChartPoint[]) =>
    new Map(points.map((point, index) => [point.date, { point, y: drawn[index]?.y ?? 0 }]))
  const actualByDate = byDate(actualPoints, actual)
  const forecastByDate = byDate(forecastPoints, forecast)
  const plottedDates: PlottedDate[] = dates.map((date, index) => ({
    date,
    x: xs[index] ?? PLOT_LEFT,
    bankCents: index === 0 ? openingBalanceCents : schedule[index - 1]?.closingCents ?? 0,
    bankY: bank[index]?.y ?? PLOT_BOTTOM,
    actual: index === 0 ? undefined : actualByDate.get(date),
    forecast: index === 0 ? undefined : forecastByDate.get(date),
  }))

  return {
    dates: plottedDates,
    xs,
    scheduleLine: monotonePath(bank),
    scheduleArea: areaPath(bank, zeroY),
    actualLine: actualDrawn.length >= 2 ? monotonePath(actualDrawn) : '',
    actualArea: areaPath(actualDrawn, zeroY),
    forecastLine: forecastDrawn.length >= 2 ? monotonePath(forecastDrawn) : '',
    forecastArea: areaPath(forecastDrawn, zeroY),
    spans: { schedule: spanOf(bank), actual: spanOf(actualDrawn), forecast: spanOf(forecastDrawn) },
    single: actual.length === 1 ? actual[0] ?? null : null,
    yTicks: axis.ticks.map((value) => ({ value, y: y(value) })),
    xTicks,
  }
}

function AxisLabels({ plot }: { plot: Plot }) {
  return (
    <>
      {plot.yTicks.map((tick) => (
        <text fill="currentColor" fontSize="11" key={tick.value} textAnchor="end" x={PLOT_LEFT - 6} y={tick.y + 4}>
          {tickLabel(tick.value)}
        </text>
      ))}
      {plot.xTicks.map((tick) => (
        <text fill="currentColor" fontSize="11" key={tick.date} textAnchor="middle" x={tick.x} y="278">
          {tick.year}
        </text>
      ))}
    </>
  )
}

function Areas({ plot, ids }: { plot: Plot, ids: ChartIds }) {
  return (
    <>
      <g mask={`url(#${ids.fadeMask})`}>
        <path
          className="[fill-opacity:var(--chart-hatch-opacity)]"
          d={plot.scheduleArea}
          data-part="area"
          data-series="schedule"
          fill={`url(#${ids.schedule})`}
          mask={`url(#${ids.hatchMask})`}
        />
      </g>
      {plot.actualArea && (
        <g mask={`url(#${ids.fadeMask})`}>
          <path
            d={plot.actualArea}
            data-part="area"
            data-series="actual"
            fill={`url(#${ids.actual})`}
            fillOpacity={ACTUAL_FILL_OPACITY}
            // No antialiasing where it meets the forecast area, or the card shows through the join.
            shapeRendering="crispEdges"
          />
        </g>
      )}
      {plot.forecastArea && (
        <g mask={`url(#${ids.fadeMask})`}>
          <path
            d={plot.forecastArea}
            data-part="area"
            data-series="forecast"
            fill={`url(#${ids.forecast})`}
            fillOpacity={FORECAST_FILL_OPACITY}
            shapeRendering="crispEdges"
          />
        </g>
      )}
    </>
  )
}

function Lines({ plot, ids }: { plot: Plot, ids: ChartIds }) {
  return (
    <>
      <path
        d={plot.scheduleLine}
        data-part="line"
        data-series="schedule"
        fill="none"
        stroke={`url(#${ids.schedule})`}
        strokeLinejoin="round"
        strokeWidth="2"
      />
      {plot.actualLine && (
        <path
          d={plot.actualLine}
          data-part="line"
          data-series="actual"
          fill="none"
          stroke={`url(#${ids.actual})`}
          strokeLinejoin="round"
          strokeWidth="2"
        />
      )}
      {plot.single && (
        <circle
          cx={plot.single.x}
          cy={plot.single.y}
          data-part="dot"
          data-series="actual"
          fill={`url(#${ids.actual})`}
          r="3"
        />
      )}
      {plot.forecastLine && (
        <path
          d={plot.forecastLine}
          data-part="line"
          data-series="forecast"
          fill="none"
          stroke={`url(#${ids.forecast})`}
          strokeLinejoin="round"
          strokeWidth="2"
        />
      )}
    </>
  )
}

/** The hovered date's highlight, drawn above the fills and below the guides (R3, R5). */
function Band({ date }: { date: PlottedDate }) {
  return (
    <rect
      className="pointer-events-none fill-fg"
      data-part="band"
      fillOpacity={0.05}
      height={PLOT_BOTTOM - PLOT_TOP}
      width={BAND_WIDTH}
      x={date.x - BAND_WIDTH / 2}
      y={PLOT_TOP}
    />
  )
}

/** A ring on each series' point at the hovered date, in that series' gradient. */
function Rings({ date, ids }: { date: PlottedDate, ids: ChartIds }) {
  const ring = (series: Series, y: number) => (
    <circle
      className="pointer-events-none fill-card"
      cx={date.x}
      cy={y}
      data-part="ring"
      data-series={series}
      key={series}
      r="4.5"
      stroke={`url(#${ids[series]})`}
      strokeWidth="2"
    />
  )
  return (
    <>
      {ring('schedule', date.bankY)}
      {date.actual && ring('actual', date.actual.y)}
      {date.forecast && ring('forecast', date.forecast.y)}
    </>
  )
}

/** The hovered date's values as the label shows them and the announcer reads them (FR-007, FR-008). */
function labelValues(date: PlottedDate, currencyCode: string) {
  const row = (name: string, value: PlottedDate['actual']) =>
    (value ? [{ name, amount: formatCurrencyAmount(value.point.amount, currencyCode) }] : [])
  return {
    date: formatDisplayDate(date.date),
    rows: [
      { name: 'Bank Schedule', amount: formatCents(date.bankCents) },
      ...row('Actual Balance', date.actual),
      ...row('Forecast Balance', date.forecast),
    ],
  }
}

function announcementFor(date: PlottedDate, currencyCode: string): string {
  const values = labelValues(date, currencyCode)
  return `${values.date}. ${values.rows.map((row) => `${row.name} ${row.amount}.`).join(' ')}`
}

/**
 * The visible label, an in-chart overlay styled like the tooltip popup. It follows the hovered date: measured before
 * paint and placed beside the band at the rings' height, inside the chart (FR-010, R5).
 */
function HoverLabel({ date, currencyCode, svgRef, viewWidth }: {
  date: PlottedDate
  currencyCode: string
  svgRef: RefObject<SVGSVGElement | null>
  viewWidth: number
}) {
  const values = labelValues(date, currencyCode)
  const ref = useRef<HTMLDivElement>(null)
  useLayoutEffect(() => {
    const element = ref.current
    const rect = svgRef.current?.getBoundingClientRect()
    if (!element || !rect) {
      return
    }
    // The SVG fills the label's container, letterboxed by `xMidYMid meet`.
    const scale = rect.width > 0 && rect.height > 0
      ? Math.min(rect.width / viewWidth, rect.height / VIEW_HEIGHT)
      : 0
    const offsetX = (rect.width - viewWidth * scale) / 2
    const offsetY = (rect.height - VIEW_HEIGHT * scale) / 2
    const ringYs = [date.bankY, date.actual?.y, date.forecast?.y].filter((y) => y !== undefined)
    const ys = ringYs.map((y) => offsetY + y * scale)
    const position = labelPosition(
      { width: rect.width, height: rect.height },
      { width: element.offsetWidth, height: element.offsetHeight },
      offsetX + date.x * scale,
      ys,
    )
    element.style.left = `${position.left}px`
    element.style.top = `${position.top}px`
    element.dataset.side = position.side
  }, [date, svgRef, viewWidth])
  return (
    <div
      aria-hidden="true"
      className="pointer-events-none absolute top-0 left-0 w-max max-w-full rounded-control bg-raised px-2.5 py-1.5 text-xs text-fg shadow-float"
      data-slot="burndown-label"
      ref={ref}
    >
      <p className="font-medium">{values.date}</p>
      <dl className="mt-1 grid grid-cols-[auto_auto] gap-x-3 gap-y-0.5">
        {values.rows.map((row) => (
          <div className="contents" key={row.name}>
            <dt className="text-fg-secondary">{row.name}</dt>
            <dd className="text-right tabular-nums">{row.amount}</dd>
          </div>
        ))}
      </dl>
    </div>
  )
}

/** " Name: from {amount} on {date} to {amount} on {date}.", or one value; '' without points. */
function seriesSentence(name: string, points: BalancePoint[], currencyCode: string): string {
  const first = points[0]
  const last = points[points.length - 1]
  if (!first || !last) {
    return ''
  }
  const value = (point: BalancePoint) =>
    `${formatCurrencyAmount(point.amount, currencyCode)} on ${formatDisplayDate(point.date)}`
  return first === last ? ` ${name}: ${value(first)}.` : ` ${name}: from ${value(first)} to ${value(last)}.`
}

/** Text alternative sentences for the account's series; '' when nothing is to be said. */
function accountDescription({ ready, points, forecast, currencyCode }: Actual): string {
  if (!ready) {
    return ''
  }
  if (points.length === 0) {
    return ' Actual Balance: there are no actual balances to plot.'
  }
  return seriesSentence('Actual Balance', points, currencyCode)
    + seriesSentence('Forecast Balance', forecast, currencyCode)
}

/** Balance-over-time chart: the Bank Schedule line when calculated, otherwise the empty frame. */
export function BurnDownChart(props: BurnDownChartProps) {
  return props.accountId === undefined
    ? <Chart {...props} actual={NO_ACTUAL} />
    : <AccountChart {...props} accountId={props.accountId} />
}

/** Reads the account's balances through the schedule table's own request, then draws the chart. */
function AccountChart({ accountId, ...props }: BurnDownChartProps & { accountId: string }) {
  const { schedule, duration, disbursalDate, paymentFrequency, rateChanges } = props
  const balances = useActualBalances(accountId, { duration, disbursalDate, paymentFrequency, rateChanges })
  const plotted = schedule !== undefined && schedule.length > 0
    && props.openingBalanceCents !== undefined && disbursalDate !== undefined
  const points = useMemo(
    () => (balances.status === 'ready' && schedule ? balancePoints(balances.balances, schedule) : []),
    [balances.status, balances.balances, schedule],
  )
  const forecast = useMemo(
    () => (balances.status === 'ready' && schedule ? balancePoints(balances.forecast, schedule) : []),
    [balances.status, balances.forecast, schedule],
  )
  const actual: Actual = {
    // The Bank Schedule must be plotted for Actual Balance to appear (FR-005).
    selected: plotted && balances.status !== 'none',
    ready: plotted && balances.status === 'ready',
    points: plotted ? points : [],
    forecast: plotted ? forecast : [],
    currencyCode: balances.currencyCode ?? '',
  }
  return <Chart {...props} actual={actual} />
}

function Chart({
  saved,
  schedule,
  openingBalanceCents,
  disbursalDate,
  actual,
}: BurnDownChartProps & { actual: Actual }) {
  const id = useId()
  const ids = useMemo<ChartIds>(() => ({
    schedule: `${id}schedule`,
    actual: `${id}actual`,
    forecast: `${id}forecast`,
    legendSchedule: `${id}legend-schedule`,
    legendActual: `${id}legend-actual`,
    legendForecast: `${id}legend-forecast`,
    hatch: `${id}hatch`,
    hatchMask: `${id}hatch-mask`,
    fade: `${id}fade`,
    fadeMask: `${id}fade-mask`,
  }), [id])
  const plotted = schedule !== undefined && schedule.length > 0
    && openingBalanceCents !== undefined && disbursalDate !== undefined
  const finalDate = schedule?.[schedule.length - 1]?.date
  const axis = useMemo(
    // A later rate rise can take the forecast above every other balance.
    () => (openingBalanceCents === undefined
      ? null
      : balanceAxis(openingBalanceCents, [...actual.points, ...actual.forecast])),
    [openingBalanceCents, actual.points, actual.forecast],
  )
  const [boxRef, viewWidth] = useViewWidth()
  const layout = useMemo(() => layoutFor(viewWidth), [viewWidth])
  const plot = useMemo(
    () => (plotted && axis
      ? plotGeometry(schedule, openingBalanceCents, disbursalDate, axis, actual.points, actual.forecast, layout.plotRight)
      : null),
    [plotted, schedule, openingBalanceCents, disbursalDate, axis, actual.points, actual.forecast, layout],
  )
  const [hover, setHover] = useState<HoverState>(null)
  const [announcement, setAnnouncement] = useState('')
  const svgRef = useRef<SVGSVGElement>(null)
  // Derived, not synced: a schedule that shrinks under the label simply hides it (R8).
  const hovered = hover && plot ? plot.dates[hover.index] : undefined

  // The parts that do not move while hovering are memoised, so a pointer move redraws only the overlay (SC-003).
  const withActual = actual.selected
  const withForecast = actual.forecast.length > 0
  const listed = useMemo<Listed>(() => ({ withActual, withForecast }), [withActual, withForecast])
  const guides = plotted && axis ? axis.guides : GUIDES
  const areas = useMemo(() => plot && <Areas ids={ids} plot={plot} />, [plot, ids])
  const frame = useMemo(() => (
    <>
      <Guides guides={guides} layout={layout} />
      <Frame ids={ids} layout={layout} listed={listed} />
      {plot && <AxisLabels plot={plot} />}
    </>
  ), [guides, ids, listed, plot, layout])
  const lines = useMemo(() => plot && <Lines ids={ids} plot={plot} />, [plot, ids])

  function handlePointerMove(event: PointerEvent<SVGRectElement>) {
    const rect = svgRef.current?.getBoundingClientRect()
    if (!plot || !rect || rect.width === 0 || rect.height === 0) {
      return
    }
    const index = nearestIndex(plot.xs, clientXToViewBox(event.clientX, rect, { width: layout.width, height: VIEW_HEIGHT }))
    if (index < 0) {
      return
    }
    setHover((previous) => (previous?.index === index && previous.source === 'pointer'
      ? previous
      : { index, source: 'pointer' }))
    setAnnouncement('')
  }

  function handlePointerLeave() {
    setHover((previous) => (previous?.source === 'pointer' ? null : previous))
  }

  function hide() {
    setHover(null)
    setAnnouncement('')
  }

  function handleKeyDown(event: KeyboardEvent<HTMLDivElement>) {
    if (!plot) {
      return
    }
    const last = plot.dates.length - 1
    const current = hovered ? hover?.index : undefined
    if (event.key === 'Escape') {
      if (current !== undefined) {
        event.preventDefault()
        hide()
      }
      return
    }
    const dateStrings = plot.dates.map((date) => date.date)
    const targets: Record<string, () => number> = {
      ArrowRight: () => (current === undefined ? 0 : Math.min(last, current + 1)),
      ArrowLeft: () => (current === undefined ? last : Math.max(0, current - 1)),
      Home: () => 0,
      End: () => last,
      PageDown: () => (current === undefined ? 0 : yearStepIndex(dateStrings, current, 1)),
      PageUp: () => (current === undefined ? last : yearStepIndex(dateStrings, current, -1)),
    }
    const target = targets[event.key]
    if (!target) {
      return
    }
    event.preventDefault()
    const index = target()
    const date = plot.dates[index]
    if (!date) {
      return
    }
    setHover({ index, source: 'keyboard' })
    setAnnouncement(announcementFor(date, actual.currencyCode))
  }

  if (!saved && !plotted) {
    return (
      <div className="flex min-h-0 min-w-0 flex-1 flex-col">
        <p className="text-sm text-fg-secondary">{ENTER_DETAILS_MESSAGE}</p>
      </div>
    )
  }

  const label = plotted
    ? `Line chart of the mortgage balance over time for the Bank Schedule, falling from ${formatCents(openingBalanceCents)} on ${formatDisplayDate(disbursalDate)} to $0.00 on ${formatDisplayDate(finalDate ?? disbursalDate)}.${accountDescription(actual)}`
    : 'Line chart of the mortgage balance over time for the Bank schedule. The values have not been calculated yet.'

  return (
    <div className="flex min-h-0 min-w-0 flex-1 flex-col">
      <div className="relative min-h-64 flex-1" ref={boxRef}>
        {plot
          ? (
              <div
                aria-describedby={`${id}keys`}
                aria-label="Burndown Values"
                className="absolute inset-0 rounded-control focus-visible:focus-ring"
                onBlur={hide}
                onKeyDown={handleKeyDown}
                role="group"
                tabIndex={0}
              >
                <svg aria-label={label} className="absolute inset-0 size-full text-fg-secondary" ref={svgRef} role="img" viewBox={`0 0 ${layout.width} ${VIEW_HEIGHT}`}>
                  <Gradients ids={ids} layout={layout} spans={plot.spans} />
                  {areas}
                  {hovered && <Band date={hovered} />}
                  {frame}
                  {lines}
                  {hovered && <Rings date={hovered} ids={ids} />}
                  {/* Drawn last and transparent: the only element that takes the pointer (FR-010). */}
                  <rect
                    className="fill-transparent"
                    data-part="pointer-area"
                    height={PLOT_BOTTOM - PLOT_TOP}
                    onPointerLeave={handlePointerLeave}
                    onPointerMove={handlePointerMove}
                    width={layout.plotRight - PLOT_LEFT}
                    x={PLOT_LEFT}
                    y={PLOT_TOP}
                  />
                </svg>
                {hovered && <HoverLabel currencyCode={actual.currencyCode} date={hovered} svgRef={svgRef} viewWidth={layout.width} />}
                <span className="sr-only" id={`${id}keys`}>{KEY_INSTRUCTIONS}</span>
                <div aria-live="polite" className="sr-only" role="status">{announcement}</div>
              </div>
            )
          : (
              <svg aria-label={label} className="absolute inset-0 size-full text-fg-secondary" role="img" viewBox={`0 0 ${layout.width} ${VIEW_HEIGHT}`}>
                <Gradients ids={ids} layout={layout} spans={NO_SPANS} />
                {frame}
              </svg>
            )}
      </div>
      {!plotted && <p className="mt-2 text-sm text-fg-secondary">{NOT_CALCULATED_CHART_MESSAGE}</p>}
    </div>
  )
}
