import type { CSSProperties } from 'react'
import { Card, CardTitle } from '@/components/ui/card'
import { amountAxis, LEVEL_ROOM, MIN_MONTH_WIDTH, tickFormat } from '@/features/dashboard/chartAxis'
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

  return (
    <Card as="section" className="h-full min-w-0 space-y-3" data-testid="net-position-trend">
      <CardTitle as="h2">Net Position Trend</CardTitle>
      <div className="flex">
        <svg aria-hidden="true" className="w-16 shrink-0 text-xs text-fg-secondary" data-part="amount-axis" height={height}>
          {axis.ticks.map((tick) => (
            <text dominantBaseline="middle" fill="currentColor" key={tick} textAnchor="end" x="56" y={axis.y(tick)}>
              {tickText.format(tick)}
            </text>
          ))}
        </svg>
        {/* Scrolls sideways on a narrow screen, so keyboard users can reach it. */}
        <div
          aria-label="Net Position Trend Chart"
          className="min-w-0 flex-1 overflow-x-auto rounded-control focus-visible:focus-ring"
          role="region"
          tabIndex={0}
        >
          <div
            aria-label={name}
            className="relative"
            role="img"
            style={{ minWidth: `${trend.length * MIN_MONTH_WIDTH}px` } as CSSProperties}
          >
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
        </div>
      </div>
      {/* The chart is an image, so its values are repeated here for screen readers. */}
      {/* Clipped by a wrapper: an `sr-only` table's rows would spill out of its 1px box and add to the page's scroll. */}
      <div className="sr-only">
      <table>
        <caption>Net Position by month</caption>
        <thead>
          <tr>
            <th scope="col">Month</th>
            <th scope="col">Net Position</th>
          </tr>
        </thead>
        <tbody>
          {trend.map((month) => (
            <tr key={month.month}>
              <td>{monthText(month.month)}</td>
              <td className="text-right">
                {month.netPosition === null ? 'No data' : formatCurrencyAmount(month.netPosition, currencyCode)}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
      </div>
    </Card>
  )
}
