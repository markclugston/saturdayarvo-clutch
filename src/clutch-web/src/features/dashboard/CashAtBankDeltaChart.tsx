import { useEffect, useId, useLayoutEffect, useRef, useState, type CSSProperties, type RefObject } from 'react'
import type { CashDeltaChart, CashDeltaMonth } from '@/lib/api/schemas'
import { formatCurrencyAmount } from '@/lib/formatCurrencyAmount'
import { cn } from '@/lib/utils'
import { monthText } from './monthText'

/** Pixel heights: the plot, and the room above and below its range for level amounts. */
const PLOT_HEIGHT = 216
const LEVEL_ROOM = 24
/** About how many steps the amount axis has. */
const TARGET_STEPS = 4
/** A month is never narrower than its label. Amounts are about this wide a character. */
const CHARACTER_WIDTH = 6.6
const MIN_MONTH_WIDTH = 64
/** `+$50.00`, `−$30.00` or `$0.00`: the direction never depends on colour. */
function signedAmount(amount: string, currencyCode: string): string {
  const value = Number(amount)
  const unsigned = formatCurrencyAmount(amount.replace(/^-/, ''), currencyCode)
  return value > 0 ? `+${unsigned}` : value < 0 ? `−${unsigned}` : unsigned
}

type Axis = { ticks: number[], y: (value: number) => number }

/** Round ticks (1, 2 or 5 times a power of ten) covering zero and every delta. */
function amountAxis(values: number[], plotTop: number): Axis {
  const lowest = Math.min(0, ...values)
  const highest = Math.max(0, ...values)
  const rough = (highest - lowest || 1) / TARGET_STEPS
  const magnitude = 10 ** Math.floor(Math.log10(rough))
  const step = ([1, 2, 5, 10].find((factor) => factor * magnitude >= rough) ?? 10) * magnitude
  const first = Math.floor(lowest / step)
  const last = Math.max(Math.ceil(highest / step), first + 1)
  const ticks = Array.from({ length: last - first + 1 }, (_, index) => (first + index) * step)
  const y = (value: number) =>
    plotTop + PLOT_HEIGHT - (PLOT_HEIGHT * (value - first * step)) / ((last - first) * step)
  return { ticks, y }
}

type Shown = { index: number, left: number }

/** One bar per month, newest on the left; 12 fill the plot and older months scroll to the right. */
export function CashAtBankDeltaChart({ chart }: { chart: CashDeltaChart }) {
  const { currencyCode } = chart
  const months = [...chart.months].reverse()
  const id = useId()
  const [shown, setShown] = useState<Shown | null>(null)
  const frame = useRef<HTMLDivElement>(null)
  const scroller = useRef<HTMLDivElement>(null)
  const panel = useRef<HTMLDivElement>(null)
  // Amounts too long for a twelfth of the plot turn upright, so 12 months stay in view.
  const [plotWidth, setPlotWidth] = useState(0)
  const longest = Math.max(
    0,
    ...months.map((month) => signedAmount(month.delta, currencyCode).length * CHARACTER_WIDTH),
  )
  const upright = longest > Math.max(MIN_MONTH_WIDTH, plotWidth / 12)
  const room = upright ? Math.ceil(longest) + 8 : LEVEL_ROOM
  const height = PLOT_HEIGHT + 2 * room
  const axis = amountAxis(months.map((month) => Number(month.delta)), room)
  const tickText = new Intl.NumberFormat(undefined, {
    style: 'currency',
    currency: currencyCode,
    currencyDisplay: 'narrowSymbol',
    notation: 'compact',
    minimumFractionDigits: 0,
    maximumFractionDigits: 2,
  })
  const zeroY = axis.y(0)
  const active = shown ? months[shown.index] : undefined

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

  const open = shown !== null
  useEffect(() => {
    if (!open) {
      return
    }
    const dismiss = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        // Focus inside the panel goes back to its bar rather than being lost with it.
        if (document.activeElement === panel.current) {
          scroller.current?.querySelector<HTMLElement>(`[aria-describedby="${id}panel"]`)?.focus()
        }
        setShown(null)
      }
    }
    document.addEventListener('keydown', dismiss)
    return () => document.removeEventListener('keydown', dismiss)
  }, [open, id])

  // Beside the bar, on whichever side has room, and never outside the chart.
  useLayoutEffect(() => {
    const element = panel.current
    const box = frame.current
    if (!element || !box || !shown) {
      return
    }
    // A panel that scrolls must be reachable by keyboard (axe scrollable-region-focusable).
    if (element.scrollHeight > element.clientHeight) {
      element.tabIndex = 0
    } else {
      element.removeAttribute('tabindex')
    }
    const column = scroller.current?.querySelectorAll<HTMLElement>('[data-part="month"]')[shown.index]
    const columnWidth = column?.offsetWidth ?? 0
    const right = shown.left + columnWidth
    const left = right + element.offsetWidth <= box.clientWidth ? right : shown.left - element.offsetWidth
    element.style.left = `${Math.max(0, Math.min(left, box.clientWidth - element.offsetWidth))}px`
  }, [shown])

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
            const value = Number(month.delta)
            const top = Math.min(axis.y(value), zeroY)
            const barHeight = Math.abs(axis.y(value) - zeroY)
            const amount = signedAmount(month.delta, currencyCode)
            return (
              <div
                aria-describedby={shown?.index === index ? `${id}panel` : undefined}
                aria-label={`${monthText(month.month)}: ${amount}`}
                className={cn(
                  'shrink-0 basis-[max(calc(100%/12),var(--month-width))] rounded-control focus-visible:focus-ring focus-visible:[outline-offset:-2px]',
                )}
                data-part="month"
                key={month.month}
                onBlur={(event) => {
                  if (event.relatedTarget !== panel.current) {
                    setShown(null)
                  }
                }}
                onFocus={(event) => show(index, event.currentTarget)}
                onKeyDown={(event) => {
                  // A panel with many accounts scrolls; the bar keeps focus, so its arrow keys move it.
                  const step = event.key === 'ArrowDown' ? 40 : event.key === 'ArrowUp' ? -40 : 0
                  if (step !== 0 && panel.current) {
                    event.preventDefault()
                    panel.current.scrollTop += step
                  }
                }}
                onPointerEnter={(event) => show(index, event.currentTarget)}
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
      {active && (
        <HoverPanel chart={chart} id={`${id}panel`} month={active} onBlur={() => setShown(null)} panelRef={panel} />
      )}
    </div>
  )
}

function HoverPanel({ chart, id, month, onBlur, panelRef }: {
  chart: CashDeltaChart
  id: string
  month: CashDeltaMonth
  onBlur: () => void
  panelRef: RefObject<HTMLDivElement | null>
}) {
  const value = (amount: string | null | undefined) =>
    (amount == null ? '-' : formatCurrencyAmount(amount, chart.currencyCode))
  return (
    <div
      className="absolute top-0 left-0 z-10 max-h-full w-max max-w-full overflow-y-auto rounded-control bg-raised px-3 py-2 text-xs text-fg shadow-float focus-visible:focus-ring"
      id={id}
      onBlur={onBlur}
      ref={panelRef}
      role="tooltip"
    >
      <p className="font-medium">{monthText(month.month)}</p>
      <p className="tabular-nums">{signedAmount(month.delta, chart.currencyCode)}</p>
      {chart.accounts.map((account, index) => (
        // One line each; it wraps only where the chart is too narrow for it.
        <p aria-label={account.description} className="mt-1 flex flex-wrap items-baseline gap-x-3" key={account.id} role="group">
          <span className="font-medium break-words">{account.description}</span>{' '}
          <span className="whitespace-nowrap">
            <span className="text-fg-secondary">Available Balance</span>{' '}
            <span className="tabular-nums">{value(month.accounts[index]?.availableBalance)}</span>
          </span>{' '}
          <span className="whitespace-nowrap">
            <span className="text-fg-secondary">Balance</span>{' '}
            <span className="tabular-nums">{value(month.accounts[index]?.balance)}</span>
          </span>
        </p>
      ))}
    </div>
  )
}
