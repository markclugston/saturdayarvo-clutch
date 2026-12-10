import { useCallback, useId, useRef, useState, type CSSProperties } from 'react'
import { Card, CardTitle } from '@/components/ui/card'
import { amountAxis, LEVEL_ROOM, MIN_MONTH_WIDTH, tickFormat } from '@/features/dashboard/chartAxis'
import { ChartHoverPanel, PanelRow, type ShownPoint } from '@/features/dashboard/ChartHoverPanel'
import { monthText } from '@/features/dashboard/monthText'
import type { BalanceSheetCurrency } from '@/lib/api/schemas'
import { formatCurrencyAmount } from '@/lib/formatCurrencyAmount'

// Shorter than the Dashboard's chart, so the whole Balance Sheet fits a 900 px high screen without scrolling.
const PLOT_HEIGHT = 112

type NetPositionTrendChartProps = {
  /** Every month end from the first data (at least 13), oldest first as the API sends them; a null Net Position is a month before the first data. */
  trend: BalanceSheetCurrency['trend']
  currencyCode: string
}

/** Net Position at each month end the data covers, newest on the left, as a line chart on the Cash at Bank chart's axis (064). */
export function NetPositionTrendChart({ trend: oldestFirst, currencyCode }: NetPositionTrendChartProps) {
  const id = useId()
  const [shown, setShown] = useState<ShownPoint | null>(null)
  const frame = useRef<HTMLDivElement>(null)
  const scroller = useRef<HTMLDivElement>(null)
  const dismiss = useCallback(() => setShown(null), [])
  const height = PLOT_HEIGHT + 2 * LEVEL_ROOM
  const trend = [...oldestFirst].reverse()
  const values = trend.map((month) => (month.netPosition === null ? null : Number(month.netPosition)))
  const axis = amountAxis(values.filter((value): value is number => value !== null), LEVEL_ROOM, PLOT_HEIGHT)
  const tickText = tickFormat(currencyCode)
  const zeroY = axis.y(0)
  const x = (index: number) => `${((index + 0.5) * 100) / trend.length}%`
  const first = oldestFirst[0]
  const last = oldestFirst.at(-1)
  const latest = last?.netPosition ? `latest ${formatCurrencyAmount(last.netPosition, currencyCode)}` : 'no data yet'
  const name = first && last
    ? `Net Position from ${monthText(first.month)} to ${monthText(last.month)}, ${latest}`
    : 'Net Position Trend'
  const active = shown ? trend[shown.index] : undefined
  const activeValue = shown ? values[shown.index] : undefined
  const money = (amount: string) => formatCurrencyAmount(amount, currencyCode)

  function show(index: number, column: HTMLElement) {
    const box = frame.current?.getBoundingClientRect()
    setShown({ index, left: column.getBoundingClientRect().left - (box?.left ?? 0) })
  }

  return (
    <Card as="section" className="h-full min-w-0 space-y-3" data-testid="net-position-trend">
      <CardTitle as="h2">Net Position Trend</CardTitle>
      <div className="relative flex" onPointerLeave={dismiss} ref={frame}>
        <svg aria-hidden="true" className="w-16 shrink-0 text-xs text-fg-secondary" data-part="amount-axis" height={height}>
          {axis.ticks.map((tick) => (
            <text dominantBaseline="middle" fill="currentColor" key={tick} textAnchor="end" x="56" y={axis.y(tick)}>
              {tickText.format(tick)}
            </text>
          ))}
        </svg>
        {/* Scrolls sideways on a narrow screen; its month columns are the keyboard stops. */}
        <div
          aria-label="Net Position Trend Chart"
          className="min-w-0 flex-1 overflow-x-auto rounded-control focus-visible:focus-ring"
          data-part="scroller"
          onScroll={(event) => {
            // Focusing a month out of view scrolls to it: its panel moves with it. Any other scroll closes.
            const focused = document.activeElement
            const column = shown && event.currentTarget.querySelectorAll('[data-part="month"]')[shown.index]
            if (shown && column === focused && focused instanceof HTMLElement) {
              show(shown.index, focused)
            } else {
              dismiss()
            }
          }}
          ref={scroller}
          role="region"
          // The month columns are the keyboard stops; with none, the region itself must be reachable to scroll.
          tabIndex={values.some((value) => value !== null) ? undefined : 0}
        >
          <div className="relative" style={{ minWidth: `${trend.length * MIN_MONTH_WIDTH}px` } as CSSProperties}>
            <div aria-label={name} role="img">
              <svg aria-hidden="true" className="w-full text-fg" height={height}>
                {axis.ticks.map((tick) => (
                  <line className="opacity-10" data-part="guide" key={tick} stroke="currentColor" x1="0" x2="100%" y1={axis.y(tick)} y2={axis.y(tick)} />
                ))}
                <line className="opacity-60" data-part="zero" stroke="currentColor" x1="0" x2="100%" y1={zeroY} y2={zeroY} />
                {/* A month with no data draws no point, and the line does not cross it. */}
                {values.map((value, index) => {
                  const next = values[index + 1]
                  return value !== null && next !== null && next !== undefined && (
                    <line
                      className="stroke-primary"
                      data-part="line"
                      key={`line-${trend[index]!.month}`}
                      strokeLinecap="round"
                      strokeWidth="2"
                      x1={x(index)}
                      x2={x(index + 1)}
                      y1={axis.y(value)}
                      y2={axis.y(next)}
                    />
                  )
                })}
                {values.map((value, index) => value !== null && (
                  <circle
                    className="fill-primary"
                    cx={x(index)}
                    cy={axis.y(value)}
                    data-part="point"
                    key={`point-${trend[index]!.month}`}
                    r="4"
                  />
                ))}
              </svg>
              <div className="flex">
                {trend.map((month) => (
                  <p
                    className="flex-1 py-1 text-center text-xs text-fg-secondary"
                    data-part="month-label"
                    key={month.month}
                  >
                    {monthText(month.month)}
                  </p>
                ))}
              </div>
            </div>
            {/* One column per month over the plot and its label, in the labels' order and width. */}
            <div className="absolute inset-0 flex">
              {trend.map((month, index) => {
                const value = values[index]
                if (month.netPosition === null || value === null || value === undefined) {
                  return <div aria-hidden="true" className="flex-1" data-part="month" key={month.month} />
                }
                return (
                  <div
                    aria-describedby={shown?.index === index ? `${id}panel` : undefined}
                    aria-label={`${monthText(month.month)}: Net Position ${money(month.netPosition)}`}
                    className="flex-1 rounded-control focus-visible:focus-ring focus-visible:[outline-offset:-2px]"
                    data-part="month"
                    key={month.month}
                    onBlur={dismiss}
                    onFocus={(event) => show(index, event.currentTarget)}
                    onPointerEnter={(event) => show(index, event.currentTarget)}
                    role="img"
                    tabIndex={0}
                  />
                )
              })}
            </div>
          </div>
        </div>
        {active && shown && activeValue !== null && activeValue !== undefined
          && active.totalAssets !== null && active.totalLiabilities !== null && active.netPosition !== null && (
          <ChartHoverPanel frame={frame} id={`${id}panel`} onDismiss={dismiss} scroller={scroller} shown={shown} y={axis.y(activeValue)}>
            <p className="font-medium">{monthText(active.month)}</p>
            <dl className="tabular-nums">
              <PanelRow label="Total Assets" value={money(active.totalAssets)} />
              <PanelRow label="Total Liabilities" value={money(active.totalLiabilities)} />
              <PanelRow label="Net Position" value={money(active.netPosition)} />
            </dl>
          </ChartHoverPanel>
        )}
      </div>
      {/* The chart is an image, so its values are repeated here for screen readers. */}
      {/* Clipped by a wrapper: an `sr-only` table's rows would spill out of its 1px box and add to the page's scroll. */}
      <div className="sr-only">
      <table>
        <caption>Net Position by month</caption>
        <thead>
          <tr>
            <th scope="col">Month</th>
            <th scope="col">Total Assets</th>
            <th scope="col">Total Liabilities</th>
            <th scope="col">Net Position</th>
          </tr>
        </thead>
        <tbody>
          {trend.map((month) => (
            <tr key={month.month}>
              <td>{monthText(month.month)}</td>
              {[month.totalAssets, month.totalLiabilities, month.netPosition].map((amount, column) => (
                <td className="text-right" key={column}>
                  {amount === null ? 'No data' : money(amount)}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
      </div>
    </Card>
  )
}
