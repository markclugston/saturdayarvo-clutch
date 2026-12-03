import { useEffect, useId, useLayoutEffect, useRef, useState, type CSSProperties } from 'react'
import type { CashDeltaChart } from '@/lib/api/schemas'
import { formatCurrencyAmount } from '@/lib/formatCurrencyAmount'
import { cn } from '@/lib/utils'
import { amountAxis, LEVEL_ROOM, MIN_MONTH_WIDTH, MONTH_WIDTH_CLASS, PLOT_HEIGHT, signedAmount, tickFormat } from './chartAxis'
import { monthText } from './monthText'

/** `$150.00` or `−$30.00`: a total, so only a negative one is signed. */
function totalText(amount: string, currencyCode: string): string {
  return Number(amount) < 0 ? signedAmount(amount, currencyCode) : formatCurrencyAmount(amount, currencyCode)
}

type Shown = { index: number, left: number }

/** One point per month at its total, newest on the left; 12 fill the plot and older months scroll to the right. */
export function CashAtBankBalanceChart({ chart, plotHeight = PLOT_HEIGHT }: { chart: CashDeltaChart, plotHeight?: number }) {
  const { currencyCode } = chart
  const months = [...chart.months].reverse()
  const id = useId()
  const [shown, setShown] = useState<Shown | null>(null)
  const frame = useRef<HTMLDivElement>(null)
  const scroller = useRef<HTMLDivElement>(null)
  const panel = useRef<HTMLDivElement>(null)
  const height = plotHeight + 2 * LEVEL_ROOM
  const axis = amountAxis(months.map((month) => Number(month.total)), LEVEL_ROOM, plotHeight)
  const points = months.map((month) => axis.y(Number(month.total)))
  const tickText = tickFormat(currencyCode)
  const zeroY = axis.y(0)
  const active = shown ? months[shown.index] : undefined
  const activeY = shown ? points[shown.index] : undefined

  const open = shown !== null
  useEffect(() => {
    if (!open) {
      return
    }
    const dismiss = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        setShown(null)
      }
    }
    document.addEventListener('keydown', dismiss)
    return () => document.removeEventListener('keydown', dismiss)
  }, [open])

  // Beside the point, on whichever side has room, and never outside the chart.
  useLayoutEffect(() => {
    const element = panel.current
    const box = frame.current
    if (!element || !box || !shown || activeY === undefined) {
      return
    }
    const column = scroller.current?.querySelectorAll<HTMLElement>('[data-part="month"]')[shown.index]
    const right = shown.left + (column?.offsetWidth ?? 0)
    const left = right + element.offsetWidth <= box.clientWidth ? right : shown.left - element.offsetWidth
    element.style.left = `${Math.max(0, Math.min(left, box.clientWidth - element.offsetWidth))}px`
    const top = activeY - element.offsetHeight / 2
    element.style.top = `${Math.max(0, Math.min(top, box.clientHeight - element.offsetHeight))}px`
  }, [shown, activeY])

  function show(index: number, column: HTMLElement) {
    const box = frame.current?.getBoundingClientRect()
    setShown({ index, left: column.getBoundingClientRect().left - (box?.left ?? 0) })
  }

  return (
    <div className="relative flex" onPointerLeave={() => setShown(null)} ref={frame}>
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
          onScroll={(event) => {
            // Focusing a month out of view scrolls to it: its panel moves with it. Any other scroll closes.
            const focused = document.activeElement
            const column = shown && event.currentTarget.children[shown.index]
            if (shown && column === focused && focused instanceof HTMLElement) {
              show(shown.index, focused)
            } else {
              setShown(null)
            }
          }}
          ref={scroller}
        >
          {months.map((month, index) => {
            const y = points[index]!
            const newer = points[index - 1]
            const older = points[index + 1]
            return (
              <div
                aria-describedby={shown?.index === index ? `${id}panel` : undefined}
                aria-label={`${monthText(month.month)}: ${totalText(month.total, currencyCode)}`}
                className={cn(
                  MONTH_WIDTH_CLASS,
                  'rounded-control focus-visible:focus-ring focus-visible:[outline-offset:-2px]',
                )}
                data-part="month"
                key={month.month}
                onBlur={() => setShown(null)}
                onFocus={(event) => show(index, event.currentTarget)}
                onPointerEnter={(event) => show(index, event.currentTarget)}
                role="img"
                style={{ '--month-width': `${MIN_MONTH_WIDTH}px` } as CSSProperties}
                tabIndex={0}
              >
                <svg className="w-full" height={height}>
                  {/* Half of each join: neighbouring months meet midway, whatever their width. */}
                  {newer !== undefined && (
                    <line className="stroke-primary" data-part="line" strokeLinecap="round" strokeWidth="2" x1="0" x2="50%" y1={(newer + y) / 2} y2={y} />
                  )}
                  {older !== undefined && (
                    <line className="stroke-primary" data-part="line" strokeLinecap="round" strokeWidth="2" x1="50%" x2="100%" y1={y} y2={(y + older) / 2} />
                  )}
                  <circle className="fill-primary" cx="50%" cy={y} data-part="point" r="4" />
                </svg>
                <p className="py-1 text-center text-xs text-fg-secondary">{monthText(month.month)}</p>
              </div>
            )
          })}
        </div>
      </div>
      {active && (
        <div
          className="absolute top-0 left-0 z-10 w-max max-w-full rounded-control bg-raised px-3 py-2 text-xs text-fg shadow-float"
          id={`${id}panel`}
          ref={panel}
          role="tooltip"
        >
          <p className="font-medium">{monthText(active.month)}</p>
          <p className="tabular-nums">{totalText(active.total, currencyCode)}</p>
        </div>
      )}
    </div>
  )
}
