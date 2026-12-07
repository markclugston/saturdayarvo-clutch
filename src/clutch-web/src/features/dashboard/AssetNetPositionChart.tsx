import { useCallback, useId, useRef, useState, type CSSProperties } from 'react'
import type { AssetNetPosition } from '@/lib/api/schemas'
import { cn } from '@/lib/utils'
import { amountAxis, LEVEL_ROOM, MIN_MONTH_WIDTH, MONTH_WIDTH_CLASS, PLOT_HEIGHT, signedAmount, tickFormat } from './chartAxis'
import { ChartHoverPanel, type ShownPoint } from './ChartHoverPanel'
import { monthText } from './monthText'

export const NO_TRANSACTIONS_TEXT = "No transactions match this asset's income or expense accounts yet."

/** One point per month at the asset's running net position, newest on the left; 12 fill the plot and older months scroll to the right (058). */
export function AssetNetPositionChart({ asset, plotHeight = PLOT_HEIGHT }: { asset: AssetNetPosition, plotHeight?: number }) {
  const { currencyCode } = asset
  const months = [...asset.months].reverse()
  const id = useId()
  const [shown, setShown] = useState<ShownPoint | null>(null)
  const frame = useRef<HTMLDivElement>(null)
  const scroller = useRef<HTMLDivElement>(null)
  const height = plotHeight + 2 * LEVEL_ROOM
  const axis = amountAxis(months.map((month) => Number(month.position)), LEVEL_ROOM, plotHeight)
  const points = months.map((month) => axis.y(Number(month.position)))
  const tickText = tickFormat(currencyCode)
  const zeroY = axis.y(0)
  const active = shown ? months[shown.index] : undefined
  const activeY = shown ? points[shown.index] : undefined
  const dismiss = useCallback(() => setShown(null), [])

  if (months.length === 0) {
    return <p className="text-fg-secondary">{NO_TRANSACTIONS_TEXT}</p>
  }

  function show(index: number, column: HTMLElement) {
    const box = frame.current?.getBoundingClientRect()
    setShown({ index, left: column.getBoundingClientRect().left - (box?.left ?? 0) })
  }

  return (
    <div className="relative flex" onPointerLeave={dismiss} ref={frame}>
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
              dismiss()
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
                aria-label={`${monthText(month.month)}: outlay ${signedAmount(month.position, currencyCode)}`}
                className={cn(
                  MONTH_WIDTH_CLASS,
                  'rounded-control focus-visible:focus-ring focus-visible:[outline-offset:-2px]',
                )}
                data-part="month"
                key={month.month}
                onBlur={dismiss}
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
      {active && shown && activeY !== undefined && (
        <ChartHoverPanel frame={frame} id={`${id}panel`} onDismiss={dismiss} scroller={scroller} shown={shown} y={activeY}>
          <p className="font-medium">{monthText(active.month)}</p>
          <dl className="tabular-nums">
            <PanelRow label="Outlay" value={signedAmount(active.position, currencyCode)} />
            <PanelRow label="Income" value={signedAmount(active.income, currencyCode)} />
            <PanelRow label="Expense" value={signedAmount(active.expense, currencyCode)} />
          </dl>
        </ChartHoverPanel>
      )}
    </div>
  )
}

function PanelRow({ label, value }: { label: string, value: string }) {
  return (
    <div className="flex justify-between gap-4">
      <dt className="text-fg-secondary">{label}</dt>
      <dd>{value}</dd>
    </div>
  )
}
