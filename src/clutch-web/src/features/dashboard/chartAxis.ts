import { formatCurrencyAmount } from '@/lib/formatCurrencyAmount'

/** The plot's smallest pixel height (it grows to fill the screen, see usePlotHeight), and the room above and below its range for level amounts. */
export const PLOT_HEIGHT = 152
export const LEVEL_ROOM = 24
/** Cash at Bank's lower floor, so its two cards fit a maximised 1920×1080 window (068 research R1). */
export const CASH_PLOT_MIN_HEIGHT = 112
/** The Properties plots' floor, so two properties in standard cards fit the same window (068). */
export const PROPERTIES_PLOT_MIN_HEIGHT = 48
/** A month is never narrower than its label; 12 fill the plot when there is room. */
export const MIN_MONTH_WIDTH = 64
export const MONTH_WIDTH_CLASS = 'shrink-0 basis-[max(calc(100%/12),var(--month-width))]'
/** About how many steps the amount axis has. */
const TARGET_STEPS = 4

/** `+$50.00`, `−$30.00` or `$0.00`: the direction never depends on colour. */
export function signedAmount(amount: string, currencyCode: string): string {
  const value = Number(amount)
  const unsigned = formatCurrencyAmount(amount.replace(/^-/, ''), currencyCode)
  return value > 0 ? `+${unsigned}` : value < 0 ? `−${unsigned}` : unsigned
}

export type Axis = { ticks: number[], y: (value: number) => number }

/** Round ticks (1, 2 or 5 times a power of ten) covering zero and every value. */
export function amountAxis(values: number[], plotTop: number, plotHeight = PLOT_HEIGHT): Axis {
  const lowest = Math.min(0, ...values)
  const highest = Math.max(0, ...values)
  const rough = (highest - lowest || 1) / TARGET_STEPS
  const magnitude = 10 ** Math.floor(Math.log10(rough))
  const step = ([1, 2, 5, 10].find((factor) => factor * magnitude >= rough) ?? 10) * magnitude
  const first = Math.floor(lowest / step)
  const last = Math.max(Math.ceil(highest / step), first + 1)
  const ticks = Array.from({ length: last - first + 1 }, (_, index) => (first + index) * step)
  const y = (value: number) =>
    plotTop + plotHeight - (plotHeight * (value - first * step)) / ((last - first) * step)
  return { ticks, y }
}

/** Short amounts for the axis: `$1K`. */
export function tickFormat(currencyCode: string): Intl.NumberFormat {
  return new Intl.NumberFormat(undefined, {
    style: 'currency',
    currency: currencyCode,
    currencyDisplay: 'narrowSymbol',
    notation: 'compact',
    minimumFractionDigits: 0,
    maximumFractionDigits: 2,
  })
}
