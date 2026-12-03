import { useEffect, useId, useLayoutEffect, useMemo, useRef, useState, type KeyboardEvent, type PointerEvent, type RefObject } from 'react'
import { formatCurrencyAmount } from '@/lib/formatCurrencyAmount'
import { cn } from '@/lib/utils'
import { balancePoints, type ActualBalances, type BalancePoint } from './actualBalances'
import { ENTER_DETAILS_MESSAGE } from './AmortizationSchedule'
import {
  addYears,
  areaPath,
  clientXToViewBox,
  labelPosition,
  leaderEnd,
  monotonePath,
  nearestIndex,
  placeBelow,
  placeBetween,
  placeCallouts,
  yAt,
  yearStepIndex,
  type ChartBox,
  type ChartPoint,
} from './chartGeometry'
import { formatCents } from './formatCents'
import { formatPercent } from './FormattedNumberField'
import { formatDisplayDate } from './loanDraft'
import { monthsText, monthYear, savedAmountText, wholeDollars, yearsText, type PayoffSummary } from './payoffSummary'
import { daysBetween } from './repaymentDates'
import type { ScheduledPeriod } from './scheduleCalculation'

export const NOT_CALCULATED_CHART_MESSAGE = 'The burn down will appear once the schedule is calculated.'

type BurnDownChartProps = {
  /** True for a saved mortgage; a new, unsaved one shows the enter-details prompt instead. */
  saved: boolean
  /** The calculated Bank Schedule with its start; absent draws the empty frame. */
  schedule?: ScheduledPeriod[]
  openingBalanceCents?: number
  disbursalDate?: string
  /** The Mortgage Account's balances, plotted when there is a schedule. */
  balances: ActualBalances
  /** Payoff dates and savings of the plotted schedule and balances; null without a schedule. */
  summary: PayoffSummary | null
  /** The Current Interest Rate shown at Today, as the mortgage details hold it. */
  currentRate?: string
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

const PLOT_LEFT = 70
/** Space right of the plot, in viewBox units, for the Bank Payoff callout. */
const PLOT_RIGHT_MARGIN = 60
/** Leaves room above the highest tick for the legend and the start callout. */
const PLOT_TOP = 52
const PLOT_BOTTOM = 260
/** Most steps from $0 to the top of the balance axis. */
const MAX_Y_INTERVALS = 7
/** Most year labels on the date axis. */
const MAX_X_TICKS = 7
/** Horizontal guides of the empty frame. */
const EMPTY_GUIDES = [52, 104, 156, 208, 260]
const LEGEND_HEIGHT = 24
/** The viewBox is always 300 units tall; its width follows the chart box, never narrower than 2:1. */
const VIEW_HEIGHT = 300
const MIN_VIEW_WIDTH = 600
/** Hover band width in viewBox units (at least 6, R5). */
const BAND_WIDTH = 8
const KEY_INSTRUCTIONS = 'Use the arrow keys, Home, End, Page Up and Page Down to read values; Escape hides them.'
/** Callout and annotation sizes are in viewBox units. A character is estimated at this share of its font size. */
const CHARACTER_WIDTH = 0.6
const CALLOUT_LINE = 14
const CALLOUT_PADDING = 8
const SAVED_FONT = 13.5
const SAVED_CAPTION_FONT = 12.5
const SAVED_CAPTION = 'Interest Saved'
const SAVED_HEIGHT = 32
/** How far down the gap between the lines the interest saved sits, as in the reference image. */
const SAVED_SHARE = 0.38
const DOT_RADIUS = 4.5
/** Axis and legend text in viewBox units. */
const AXIS_FONT = 9.5
/** How far past the Forecast Payoff, as a share of the plot, the savings tint takes to fade out. */
const SAVINGS_FADE = 0.3
/** Spacing of the line samples that callouts keep off where they can. */
const AVOID_STEP = 6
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
  ticks: number[]
  /** Y of a balance in dollars. */
  y: (value: number) => number
}

/**
 * The balance axis in dollars: $0 to the first nice step covering the Opening Balance and every point, extended below
 * $0 for negative Actual Balances.
 */
function balanceAxis(openingBalanceCents: number, points: BalancePoint[]): BalanceAxis {
  let largest = openingBalanceCents / 100
  let smallest = 0
  for (const point of points) {
    largest = Math.max(largest, point.value)
    smallest = Math.min(smallest, point.value)
  }
  const step = niceMaximum(largest / MAX_Y_INTERVALS)
  const above = Math.ceil(largest / step)
  const below = smallest < 0 ? Math.ceil(-smallest / step) : 0
  const upper = above * step
  const lower = -below * step
  const ticks = Array.from({ length: above + below + 1 }, (_, index) => (index - below) * step)
  const y = (value: number) => PLOT_BOTTOM - ((PLOT_BOTTOM - PLOT_TOP) * (value - lower)) / (upper - lower)
  return { ticks, y }
}

/**
 * The dates of the year labels: the Disbursal Date, then every 1, 2, 5, 10 (and so on) years after it up to the final
 * date, as many as fit.
 */
function yearTicks(disbursalDate: string, finalDate: string): string[] {
  let years = Number(finalDate.slice(0, 4)) - Number(disbursalDate.slice(0, 4))
  if (years > 0 && addYears(disbursalDate, years) > finalDate) {
    years -= 1
  }
  let step = 1
  for (let index = 1; Math.floor(years / step) >= MAX_X_TICKS; index += 1) {
    step = ([1, 2, 5][index % 3] ?? 1) * 10 ** Math.floor(index / 3)
  }
  return Array.from({ length: Math.floor(years / step) + 1 }, (_, index) =>
    (index === 0 ? disbursalDate : addYears(disbursalDate, index * step)))
}

type Series = 'schedule' | 'actual' | 'forecast'

/** The areas: under the Bank Schedule, and one under the Actual Balance and its forecast together. */
type Area = 'schedule' | 'actual'

/** Element ids for one chart's area gradients (unique per chart, R2). */
type ChartIds = Record<Area | 'savings', string>

const SERIES_NAMES: Record<Series, string> = {
  schedule: 'Bank Schedule',
  actual: 'Actual Balance',
  forecast: 'Forecast Balance',
}

/** Written out in full: Tailwind only generates class names it can read in the source. */
const STROKE_CLASSES: Record<Series, string> = {
  schedule: 'stroke-chart-schedule',
  actual: 'stroke-chart-actual',
  forecast: 'stroke-chart-forecast',
}
/** Each area's colour and strength furthest from $0. */
const AREA_CLASSES: Record<Area, string> = {
  schedule: 'text-chart-schedule-area [stop-opacity:var(--chart-area-opacity)]',
  actual: 'text-chart-actual [stop-opacity:var(--chart-area-opacity)]',
}
/** Each area's colour where it meets $0. */
const FADE_CLASSES: Record<Area, string> = {
  schedule: 'text-chart-schedule-area [stop-opacity:var(--chart-area-fade-opacity)]',
  actual: 'text-chart-actual [stop-opacity:var(--chart-area-fade-opacity)]',
}
const DASH: Partial<Record<Series, string>> = { forecast: '9 5' }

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

/** The Y range an area's line covers, highest point first. */
type Span = { from: number, to: number }

/** Each area's range; null where it is not drawn. */
type Spans = Record<Area, Span | null>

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

type GradientsProps = {
  ids: ChartIds
  spans: Spans
  zeroY: number
  /** When ahead, how far along the plot the Forecast Payoff is (0 to 1); null for no savings tint. */
  savings: number | null
  layout: Layout
}

/**
 * Each area is strongest furthest from $0 and fades towards $0, from above it or below it. The savings tint runs
 * across: green up to the Forecast Payoff, then fading into the Bank Schedule's grey-blue.
 */
function Gradients({ ids, spans, zeroY, savings, layout }: GradientsProps) {
  const tint = 'text-chart-actual [stop-opacity:var(--chart-area-fade-opacity)]'
  return (
    <defs>
      {savings !== null && (
        <linearGradient
          data-series="savings"
          gradientUnits="userSpaceOnUse"
          id={ids.savings}
          x1={PLOT_LEFT}
          x2={layout.plotRight}
          y1="0"
          y2="0"
        >
          <stop className={tint} offset="0" stopColor="currentColor" />
          <stop className={tint} offset={savings} stopColor="currentColor" />
          <stop className={tint} offset={Math.min(1, savings + SAVINGS_FADE)} stopColor="currentColor" style={{ stopOpacity: 0 }} />
        </linearGradient>
      )}
      {(['schedule', 'actual'] as const).map((series) => {
        const span = spans[series]
        if (!span) {
          return null
        }
        const from = Math.min(span.from, zeroY)
        const to = Math.max(span.to, zeroY)
        const zero = to === from ? 1 : (zeroY - from) / (to - from)
        return (
          <linearGradient
            data-series={series}
            gradientUnits="userSpaceOnUse"
            id={ids[series]}
            key={series}
            x1="0"
            x2="0"
            y1={from}
            y2={to}
          >
            {from < zeroY && <stop className={AREA_CLASSES[series]} offset="0" stopColor="currentColor" />}
            <stop className={FADE_CLASSES[series]} offset={zero} stopColor="currentColor" />
            {to > zeroY && <stop className={AREA_CLASSES[series]} offset="1" stopColor="currentColor" />}
          </linearGradient>
        )
      })}
    </defs>
  )
}

/** Light dashed guides: across at each balance tick and down at each year label. */
function Guides({ across, down, layout }: { across: number[], down: number[], layout: Layout }) {
  const guide = (series: 'x' | 'y', at: number, ends: { x1: number, x2: number, y1: number, y2: number }) => (
    <line
      {...ends}
      className="opacity-20"
      data-part="guide"
      data-series={series}
      key={`${series}${at}`}
      stroke="currentColor"
      strokeDasharray="3 4"
      strokeWidth="1"
    />
  )
  return (
    <>
      {across.map((y) => guide('y', y, { x1: PLOT_LEFT, x2: layout.plotRight, y1: y, y2: y }))}
      {down.map((x) => guide('x', x, { x1: x, x2: x, y1: PLOT_TOP, y2: PLOT_BOTTOM }))}
    </>
  )
}

/** The two axis lines, the left one and the one at $0, the axis titles and the legend. */
function Frame({ listed, layout, zeroY }: { listed: Listed, layout: Layout, zeroY: number }) {
  const positions = legendPositions(layout.width, listed)
  const series: Series[] = [
    'schedule',
    ...(listed.withActual ? ['actual' as const] : []),
    ...(listed.withForecast ? ['forecast' as const] : []),
  ]
  return (
    <>
      <line
        className="opacity-60"
        data-part="axis"
        data-series="y"
        stroke="currentColor"
        x1={PLOT_LEFT}
        x2={PLOT_LEFT}
        y1={PLOT_TOP}
        y2={PLOT_BOTTOM}
      />
      <line
        className="opacity-60"
        data-part="axis"
        data-series="x"
        stroke="currentColor"
        x1={PLOT_LEFT}
        x2={layout.width - 6}
        y1={zeroY}
        y2={zeroY}
      />
      <text
        data-part="axis-title"
        data-series="y"
        fill="currentColor"
        fontSize={AXIS_FONT}
        textAnchor="middle"
        transform="rotate(-90 20 156)"
        x="20"
        y="156"
      >
        Balance ($)
      </text>
      <text
        data-part="axis-title"
        data-series="x"
        fill="currentColor"
        fontSize={AXIS_FONT}
        textAnchor="middle"
        x={(PLOT_LEFT + layout.plotRight) / 2}
        y="294"
      >
        Year
      </text>
      {series.map((name) => (
        <g data-part="legend" data-series={name} key={name}>
          <line
            className={STROKE_CLASSES[name]}
            strokeDasharray={DASH[name]}
            strokeWidth="3"
            x1={positions[name]}
            x2={positions[name] + 24}
            y1="15"
            y2="15"
          />
          <text className="text-fg-secondary" fill="currentColor" fontSize={AXIS_FONT} x={positions[name] + 30} y="18.5">
            {SERIES_NAMES[name]}
          </text>
        </g>
      ))}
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
  /** Under the Actual Balance line and on under the forecast: one area. */
  actualArea: string
  /** Starts at the last Actual Balance; empty without a forecast. */
  forecastLine: string
  spans: Spans
  zeroY: number
  /** The Bank Schedule's vertices. */
  bank: ChartPoint[]
  /** The vertices of the Actual Balance line and the forecast after it. */
  other: ChartPoint[]
  /** The last Actual Balance. */
  today: (ChartPoint & { point: BalancePoint }) | null
  /** The one Actual Balance, drawn as a dot. */
  single: ChartPoint | null
  yTicks: { value: number, y: number }[]
  xTicks: { date: string, x: number }[]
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

  // The forecast continues from the last Actual Balance point.
  const lastActual = actual[actual.length - 1]
  const lastPoint = actualPoints[actualPoints.length - 1]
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
  const other = [...actualDrawn, ...forecastDrawn.slice(1)]

  return {
    dates: plottedDates,
    xs,
    scheduleLine: monotonePath(bank),
    scheduleArea: areaPath(bank, zeroY),
    actualLine: actualDrawn.length >= 2 ? monotonePath(actualDrawn) : '',
    actualArea: areaPath(actualDrawn, zeroY, forecastDrawn),
    forecastLine: forecastDrawn.length >= 2 ? monotonePath(forecastDrawn) : '',
    spans: { schedule: spanOf(bank), actual: actualDrawn.length >= 2 ? spanOf(other) : null },
    zeroY,
    bank,
    other,
    today: lastActual && lastPoint ? { ...lastActual, point: lastPoint } : null,
    single: actual.length === 1 ? actual[0] ?? null : null,
    yTicks: axis.ticks.map((value) => ({ value, y: y(value) })),
    xTicks: yearTicks(disbursalDate, finalDate).map((date) => ({ date, x: x(date) })),
  }
}

function AxisLabels({ plot }: { plot: Plot }) {
  return (
    <>
      {plot.yTicks.map((tick) => (
        <text fill="currentColor" fontSize={AXIS_FONT} key={tick.value} textAnchor="end" x={PLOT_LEFT - 6} y={tick.y + 4}>
          {tickLabel(tick.value)}
        </text>
      ))}
      {plot.xTicks.map((tick) => (
        <text fill="currentColor" fontSize={AXIS_FONT} key={tick.date} textAnchor="middle" x={tick.x} y="276">
          {tick.date.slice(0, 4)}
        </text>
      ))}
    </>
  )
}

function Areas({ plot, ids, tinted }: { plot: Plot, ids: ChartIds, tinted: boolean }) {
  const area = (series: keyof ChartIds, d: string) => d && (
    <path d={d} data-part="area" data-series={series} fill={`url(#${ids[series]})`} />
  )
  return (
    <>
      {area('schedule', plot.scheduleArea)}
      {tinted && area('savings', plot.scheduleArea)}
      {area('actual', plot.actualArea)}
    </>
  )
}

function Lines({ plot }: { plot: Plot }) {
  const line = (series: Series, d: string) => d && (
    <path
      className={STROKE_CLASSES[series]}
      d={d}
      data-part="line"
      data-series={series}
      fill="none"
      strokeDasharray={DASH[series]}
      strokeLinejoin="round"
      strokeWidth="2"
    />
  )
  return (
    <>
      {line('schedule', plot.scheduleLine)}
      {line('actual', plot.actualLine)}
      {plot.single && (
        <circle
          className="fill-chart-actual"
          cx={plot.single.x}
          cy={plot.single.y}
          data-part="dot"
          data-series="actual"
          r="3"
        />
      )}
      {line('forecast', plot.forecastLine)}
    </>
  )
}

type Marker = 'start' | 'today' | 'forecast-payoff' | 'bank-payoff'

/** Each dot, leader line and label takes its series' colour. */
const MARKER_CLASSES: Record<Marker, { text: string, dot: string, label: string }> = {
  start: { text: 'text-chart-schedule-strong', dot: 'fill-chart-schedule-strong', label: 'fill-chart-panel stroke-chart-schedule' },
  today: { text: 'text-chart-actual', dot: 'fill-chart-actual', label: 'fill-chart-actual-tint stroke-chart-actual' },
  'forecast-payoff': { text: 'text-chart-forecast', dot: 'fill-chart-forecast', label: 'fill-chart-panel stroke-chart-forecast' },
  'bank-payoff': { text: 'text-chart-schedule-strong', dot: 'fill-chart-schedule-strong', label: 'fill-chart-panel stroke-chart-schedule' },
}

/** One line of a callout, in viewBox font units. */
type CalloutLine = { text: string, size: number, weight: number, className: string }

/** A callout's headline figure or date. */
const strong = (text: string): CalloutLine => ({ text, size: 11, weight: 700, className: 'fill-fg' })
/** The words naming or qualifying it. */
const named = (text: string, className = 'fill-fg', weight = 600): CalloutLine => ({ text, size: 10, weight, className })

type Callout = ChartPoint & { series: Marker, lines: CalloutLine[], box: ChartBox }

/** The interest saved written between the lines, and where. */
type Saved = ChartPoint & { amount: string }

type Annotations = { callouts: Callout[], saved: Saved | null }

/** `412345.67` -> `$412,346`, in the account's currency. */
function wholeAmount(amount: string, currencyCode: string): string {
  return new Intl.NumberFormat(undefined, {
    style: 'currency',
    currency: currencyCode,
    currencyDisplay: 'narrowSymbol',
    minimumFractionDigits: 0,
    maximumFractionDigits: 0,
  }).format(Number(amount))
}

/** Points along the lines, for callouts to keep off. */
function samplesOf(lines: ChartPoint[][], layout: Layout): ChartPoint[] {
  const samples: ChartPoint[] = []
  for (let x = PLOT_LEFT; x <= layout.plotRight; x += AVOID_STEP) {
    for (const line of lines) {
      const y = yAt(line, x)
      if (y !== null) {
        samples.push({ x, y })
      }
    }
  }
  return samples
}

type AnnotationInputs = {
  plot: Plot
  layout: Layout
  listed: Listed
  summary: PayoffSummary | null
  openingBalanceCents: number
  currencyCode: string
  currentRate?: string
}

/**
 * The interest saved, where the Bank Schedule and the other lines are furthest apart and clear of the callouts and
 * dots; none without those lines.
 */
function savedAnnotation({ plot, layout, summary }: AnnotationInputs, taken: ChartBox[]): Saved | null {
  const end = plot.bank[plot.bank.length - 1]
  const last = plot.other[plot.other.length - 1]
  if (!end || !last) {
    return null
  }
  const amount = savedAmountText(summary?.interestSavedCents)
  const width = Math.max(amount.length * SAVED_FONT, SAVED_CAPTION.length * SAVED_CAPTION_FONT) * CHARACTER_WIDTH
    + 2 * CALLOUT_PADDING
  const size = { width, height: SAVED_HEIGHT }
  // After a payoff the balance stays at $0, so the area runs on to the end of the Bank Schedule.
  const lower = summary?.forecastPayoffDate && last.x < end.x
    ? [...plot.other, { x: end.x, y: plot.zeroY }]
    : plot.other
  const between = placeBetween(plot.bank, lower, size, taken, SAVED_SHARE)
  // Where the lines are too short or too close together to hold it between them, it goes under them.
  const floor = { from: PLOT_LEFT, to: layout.plotRight, y: plot.zeroY }
  const spot = between?.fits ? between : placeBelow([plot.bank, plot.other], floor, size, taken, SAVED_SHARE)
  if (!spot) {
    return null
  }
  const y = Math.min(Math.max(spot.y, PLOT_TOP + size.height / 2), PLOT_BOTTOM - size.height / 2)
  return { x: spot.x, y, amount }
}

/**
 * The dots with their callouts placed clear of the legend, the chart's edges and each other, then the interest saved
 * between the lines, clear of them (043 FR-006, FR-007).
 */
function annotate(inputs: AnnotationInputs): Annotations {
  const { plot, layout, listed, summary, openingBalanceCents, currencyCode, currentRate } = inputs
  const start = plot.dates[0]
  const end = plot.dates[plot.dates.length - 1]
  if (!start || !end) {
    return { callouts: [], saved: null }
  }
  const markers: Omit<Callout, 'box'>[] = [
    {
      series: 'start',
      x: start.x,
      y: start.bankY,
      lines: [strong(formatDisplayDate(start.date)), strong(wholeDollars(openingBalanceCents))],
    },
  ]
  if (plot.today) {
    const rate = currentRate === undefined ? [] : [named(`(${formatPercent(currentRate)} p.a.)`, 'fill-fg', 500)]
    markers.push({
      series: 'today',
      x: plot.today.x,
      y: plot.today.y,
      lines: [
        named('Today', 'fill-chart-actual-text'),
        strong(wholeAmount(plot.today.point.amount, currencyCode)),
        ...rate,
      ],
    })
  }
  const payoff = plot.dates.find((date) => date.date === summary?.forecastPayoffDate)
  // A paid off mortgage ends at its Actual Balance, otherwise the forecast ends at $0.
  const payoffY = payoff?.actual?.y ?? payoff?.forecast?.y
  if (payoff && payoffY !== undefined) {
    markers.push({
      series: 'forecast-payoff',
      x: payoff.x,
      y: payoffY,
      lines: [named('Forecast Payoff', 'fill-chart-forecast'), strong(monthYear(payoff.date))],
    })
  }
  markers.push({
    series: 'bank-payoff',
    x: end.x,
    y: end.bankY,
    lines: [named('Bank Payoff', 'fill-fg', 500), strong(monthYear(end.date))],
  })

  const legendLeft = legendPositions(layout.width, listed).schedule - 4
  const legend = { left: legendLeft, top: 0, width: layout.width - legendLeft, height: LEGEND_HEIGHT }
  const boxes = placeCallouts(
    markers.map(({ x, y, lines }) => ({
      x,
      y,
      width: Math.ceil(Math.max(...lines.map(({ text, size }) => text.length * size)) * CHARACTER_WIDTH)
        + 2 * CALLOUT_PADDING,
      height: lines.length * CALLOUT_LINE + CALLOUT_PADDING,
    })),
    // Clear of the axis labels left of and below the plot.
    { left: PLOT_LEFT + 2, top: 2, width: layout.width - PLOT_LEFT - 4, height: PLOT_BOTTOM - 4 },
    [legend],
    samplesOf([plot.bank, plot.other], layout),
  )
  const dots = markers.map(({ x, y }) => (
    { left: x - DOT_RADIUS, top: y - DOT_RADIUS, width: 2 * DOT_RADIUS, height: 2 * DOT_RADIUS }
  ))
  return {
    callouts: markers.flatMap((marker, index) => {
      const box = boxes[index]
      return box ? [{ ...marker, box }] : []
    }),
    saved: savedAnnotation(inputs, [...boxes, ...dots]),
  }
}

/** The annotation, the callouts with their leader lines, then the dots on top. */
function Markers({ annotations }: { annotations: Annotations }) {
  const { callouts, saved } = annotations
  return (
    <>
      {saved && (
        <g className="fill-chart-actual-text" data-part="interest-saved" textAnchor="middle">
          <text fontSize={SAVED_FONT} fontWeight="700" x={saved.x} y={saved.y - 1}>{saved.amount}</text>
          <text fontSize={SAVED_CAPTION_FONT} fontWeight="600" x={saved.x} y={saved.y + 13}>{SAVED_CAPTION}</text>
        </g>
      )}
      {callouts.map(({ series, x, y, lines, box }) => {
        const end = leaderEnd({ x, y }, box)
        return (
          <g className={MARKER_CLASSES[series].text} data-part="callout" data-series={series} key={series}>
            <line stroke="currentColor" strokeWidth="1" x1={x} x2={end.x} y1={y} y2={end.y} />
            <rect
              className={cn('drop-float', MARKER_CLASSES[series].label)}
              height={box.height}
              rx="6"
              strokeOpacity="0.25"
              width={box.width}
              x={box.left}
              y={box.top}
            />
            {/* Left aligned as in the 043 reference image; displayed values may be (WEB-001). */}
            <text>
              {lines.map((line, index) => (
                <tspan
                  className={line.className}
                  fontSize={line.size}
                  fontWeight={line.weight}
                  key={line.text}
                  x={box.left + CALLOUT_PADDING}
                  y={box.top + CALLOUT_PADDING / 2 + CALLOUT_LINE * (index + 1) - 3}
                >
                  {line.text}
                </tspan>
              ))}
            </text>
          </g>
        )
      })}
      {callouts.map(({ series, x, y }) => (
        <circle
          className={cn('stroke-card', MARKER_CLASSES[series].dot)}
          cx={x}
          cy={y}
          data-part="point"
          data-series={series}
          key={series}
          r={DOT_RADIUS}
          strokeWidth="1.5"
        />
      ))}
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

/** A ring on each series' point at the hovered date, in that series' colour. */
function Rings({ date }: { date: PlottedDate }) {
  const ring = (series: Series, y: number) => (
    <circle
      className={cn('pointer-events-none fill-card', STROKE_CLASSES[series])}
      cx={date.x}
      cy={y}
      data-part="ring"
      data-series={series}
      key={series}
      r="4.5"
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
      { name: SERIES_NAMES.schedule, amount: formatCents(date.bankCents) },
      ...row(SERIES_NAMES.actual, date.actual),
      ...row(SERIES_NAMES.forecast, date.forecast),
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
  return seriesSentence(SERIES_NAMES.actual, points, currencyCode)
    + seriesSentence(SERIES_NAMES.forecast, forecast, currencyCode)
}

/** The payoff dates and savings, or that savings are not available (043 FR-013). */
function payoffDescription(summary: PayoffSummary | null): string {
  if (!summary) {
    return ''
  }
  const payoff = summary.forecastPayoffDate ? monthYear(summary.forecastPayoffDate) : 'not available'
  const savings = summary.interestSavedCents === null
    ? ' Savings are not available.'
    : ` Estimated interest saved: ${savedAmountText(summary.interestSavedCents)}.`
      + ` Time saved: ${yearsText(summary.yearsSaved)} (${monthsText(summary.monthsSaved)}).`
  return ` Bank Payoff: ${monthYear(summary.bankPayoffDate)}. Forecast Payoff: ${payoff}.${savings}`
}

/** Balance-over-time chart: the Bank Schedule line when calculated, otherwise the empty frame. */
export function BurnDownChart(props: BurnDownChartProps) {
  const { balances, schedule, summary } = props
  const plotted = schedule !== undefined && schedule.length > 0
    && props.openingBalanceCents !== undefined && props.disbursalDate !== undefined
  const points = useMemo(
    () => (balances.status === 'ready' && schedule ? balancePoints(balances.balances, schedule) : []),
    [balances.status, balances.balances, schedule],
  )
  const paidOff = summary?.paidOff ?? false
  const forecast = useMemo(
    // A paid off mortgage has no forecast (043 FR-015).
    () => (balances.status === 'ready' && schedule && !paidOff ? balancePoints(balances.forecast, schedule) : []),
    [balances.status, balances.forecast, schedule, paidOff],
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

/** Holds the hover state, so a pointer move redraws nothing above it. */
function Chart({
  saved,
  schedule,
  openingBalanceCents,
  disbursalDate,
  summary,
  currentRate,
  actual,
}: BurnDownChartProps & { actual: Actual }) {
  const id = useId()
  const ids = useMemo<ChartIds>(() => ({
    schedule: `${id}schedule`,
    actual: `${id}actual`,
    savings: `${id}savings`,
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
  // Ahead of schedule, the area under the Bank Schedule is tinted green as far as the Forecast Payoff.
  const savings = useMemo(() => {
    const payoff = summary?.status === 'ahead'
      ? plot?.dates.find((date) => date.date === summary.forecastPayoffDate)
      : undefined
    return payoff ? (payoff.x - PLOT_LEFT) / (layout.plotRight - PLOT_LEFT) : null
  }, [plot, summary, layout])
  const tinted = savings !== null
  const areas = useMemo(() => plot && <Areas ids={ids} plot={plot} tinted={tinted} />, [plot, ids, tinted])
  const frame = useMemo(() => (
    <>
      <Guides
        across={plot ? plot.yTicks.map((tick) => tick.y) : EMPTY_GUIDES}
        down={plot ? plot.xTicks.map((tick) => tick.x) : []}
        layout={layout}
      />
      <Frame layout={layout} listed={listed} zeroY={plot?.zeroY ?? PLOT_BOTTOM} />
      {plot && <AxisLabels plot={plot} />}
    </>
  ), [listed, plot, layout])
  const lines = useMemo(() => plot && <Lines plot={plot} />, [plot])
  const { currencyCode } = actual
  const markers = useMemo(
    () => plot && openingBalanceCents !== undefined && (
      <Markers
        annotations={annotate({ plot, layout, listed, summary, openingBalanceCents, currencyCode, currentRate })}
      />
    ),
    [plot, layout, listed, summary, openingBalanceCents, currencyCode, currentRate],
  )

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
    ? `Line chart of the mortgage balance over time for the Bank Schedule, falling from ${formatCents(openingBalanceCents)} on ${formatDisplayDate(disbursalDate)} to $0.00 on ${formatDisplayDate(finalDate ?? disbursalDate)}.${accountDescription(actual)}${payoffDescription(summary)}`
    : 'Line chart of the mortgage balance over time for the Bank schedule. The values have not been calculated yet.'

  return (
    <div className="flex min-h-0 min-w-0 flex-1 flex-col">
      <div className="relative min-h-64 flex-1 lg:min-h-96" ref={boxRef}>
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
                  <Gradients ids={ids} layout={layout} savings={savings} spans={plot.spans} zeroY={plot.zeroY} />
                  {areas}
                  {hovered && <Band date={hovered} />}
                  {frame}
                  {lines}
                  {markers}
                  {hovered && <Rings date={hovered} />}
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
                {frame}
              </svg>
            )}
      </div>
      {!plotted && <p className="mt-2 text-sm text-fg-secondary">{NOT_CALCULATED_CHART_MESSAGE}</p>}
    </div>
  )
}
