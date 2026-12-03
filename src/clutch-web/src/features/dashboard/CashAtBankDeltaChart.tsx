import { useLayoutEffect, useRef, useState, type CSSProperties } from 'react'
import type { CashDeltaChart } from '@/lib/api/schemas'
import { cn } from '@/lib/utils'
import { amountAxis, LEVEL_ROOM, MIN_MONTH_WIDTH, MONTH_WIDTH_CLASS, PLOT_HEIGHT, signedAmount, tickFormat } from './chartAxis'
import { monthText } from './monthText'

/** Amounts are about this wide a character. */
const CHARACTER_WIDTH = 6.6

/** One bar per month, newest on the left; 12 fill the plot and older months scroll to the right. */
export function CashAtBankDeltaChart({ chart, plotHeight = PLOT_HEIGHT }: { chart: CashDeltaChart, plotHeight?: number }) {
  const { currencyCode } = chart
  const months = [...chart.months].reverse()
  const scroller = useRef<HTMLDivElement>(null)
  // Amounts too long for a twelfth of the plot turn upright, so 12 months stay in view.
  const [plotWidth, setPlotWidth] = useState(0)
  const longest = Math.max(
    0,
    ...months.map((month) => signedAmount(month.delta, currencyCode).length * CHARACTER_WIDTH),
  )
  const upright = longest > Math.max(MIN_MONTH_WIDTH, plotWidth / 12)
  const room = upright ? Math.ceil(longest) + 8 : LEVEL_ROOM
  const height = plotHeight + 2 * room
  const axis = amountAxis(months.map((month) => Number(month.delta)), room, plotHeight)
  const tickText = tickFormat(currencyCode)
  const zeroY = axis.y(0)
  // The plot's width decides whether the amounts fit level.
  useLayoutEffect(() => {
    const element = scroller.current
    if (!element) {
      return
    }
    const measure = () => setPlotWidth(element.clientWidth)
    measure()
    if (typeof ResizeObserver === 'undefined') {
      return
    }
    const observer = new ResizeObserver(measure)
    observer.observe(element)
    return () => observer.disconnect()
  }, [])

  return (
    <div className="relative flex">
      <svg aria-hidden="true" className="w-16 shrink-0 text-xs text-fg-secondary" data-part="amount-axis" height={height}>
        {axis.ticks.map((tick) => (
          <text dominantBaseline="middle" fill="currentColor" key={tick} textAnchor="end" x="56" y={axis.y(tick)}>
            {tickText.format(tick)}
          </text>
        ))}
      </svg>
      <div className="relative min-w-0 flex-1">
        {/* Behind the scrolling months: the faint guides and the zero line span the whole plot. */}
        <svg aria-hidden="true" className="absolute inset-x-0 top-0 w-full text-fg" height={height}>
          {axis.ticks.map((tick) => (
            <line className="opacity-10" data-part="guide" key={tick} stroke="currentColor" x1="0" x2="100%" y1={axis.y(tick)} y2={axis.y(tick)} />
          ))}
          <line className="opacity-60" data-part="zero" stroke="currentColor" x1="0" x2="100%" y1={zeroY} y2={zeroY} />
        </svg>
        <div
          className="relative flex overflow-x-auto"
          data-part="scroller"
          ref={scroller}
        >
          {months.map((month) => {
            const value = Number(month.delta)
            const top = Math.min(axis.y(value), zeroY)
            const barHeight = Math.abs(axis.y(value) - zeroY)
            const amount = signedAmount(month.delta, currencyCode)
            return (
              <div
                aria-label={`${monthText(month.month)}: ${amount}`}
                className={cn(
                  MONTH_WIDTH_CLASS,
                  'rounded-control focus-visible:focus-ring focus-visible:[outline-offset:-2px]',
                )}
                data-part="month"
                key={month.month}
                role="img"
                style={{ '--month-width': `${MIN_MONTH_WIDTH}px` } as CSSProperties}
                tabIndex={0}
              >
                <svg className="w-full text-xs text-fg" height={height}>
                  <rect
                    className={value < 0 ? 'fill-accent-navy' : 'fill-primary'}
                    data-part="bar"
                    height={barHeight}
                    width="60%"
                    x="20%"
                    y={top}
                  />
                  {upright ? (
                    // A nested viewport puts the rotation's origin at the middle of the month.
                    <svg className="overflow-visible" x="50%" y={value < 0 ? top + barHeight + 4 : top - 4}>
                      <text
                        dominantBaseline="central"
                        fill="currentColor"
                        textAnchor={value < 0 ? 'end' : 'start'}
                        transform="rotate(-90)"
                      >
                        {amount}
                      </text>
                    </svg>
                  ) : (
                    <text fill="currentColor" textAnchor="middle" x="50%" y={value < 0 ? top + barHeight + 16 : top - 8}>
                      {amount}
                    </text>
                  )}
                </svg>
                <p className="py-1 text-center text-xs text-fg-secondary">{monthText(month.month)}</p>
              </div>
            )
          })}
        </div>
      </div>
    </div>
  )
}
