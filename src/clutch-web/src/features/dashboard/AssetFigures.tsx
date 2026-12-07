import type { AssetNetPosition } from '@/lib/api/schemas'
import { formatCurrencyAmount } from '@/lib/formatCurrencyAmount'

const MONTH_NAMES = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']

/** `2026-09-01` -> `1 Sep 2026`. */
function longDate(date: string): string {
  return `${Number(date.slice(8))} ${MONTH_NAMES[Number(date.slice(5, 7)) - 1]} ${date.slice(0, 4)}`
}

const decimals = (amount: string) => amount.split('.')[1]?.length ?? 0

/** The sum of two decimal strings, at the larger number of decimal places; never `-0.00`. */
function sum(first: string, second: string): string {
  const places = Math.max(decimals(first), decimals(second))
  const total = Number(first) + Number(second)
  return (Math.abs(total) < 0.5 * 10 ** -places ? 0 : total).toFixed(places)
}

/**
 * The asset's valuation, its outlay at the latest month of the chart, and what is left of the
 * valuation after that outlay: would a sale cover the costs put in (058 FR-012).
 */
export function AssetFigures({ asset }: { asset: AssetNetPosition }) {
  const { latestValuation, currencyCode, months, debt } = asset
  const position = months.at(-1)?.position ?? '0'
  const net = latestValuation ? sum(sum(latestValuation.value, position), debt) : null
  const covered = net !== null && Number(net) >= 0

  // The tints of the dashboard tiles: blue for the valuation and outlay, green or red for the net position.
  const blue = 'bg-chart-forecast-tint'

  return (
    <div className="flex flex-wrap gap-3">
      {latestValuation ? (
        <Tile
          label="Valuation"
          note={longDate(latestValuation.valuationDate)}
          testId="asset-valuation"
          tint={blue}
          value={formatCurrencyAmount(latestValuation.value, currencyCode)}
        />
      ) : (
        <Tile empty label="Valuation" testId="asset-valuation" tint={blue} value="No valuation yet." />
      )}
      <Tile
        label="Outlay"
        testId="asset-outlay"
        tint={blue}
        value={formatCurrencyAmount(position, currencyCode)}
      />
      <Tile
        label="Debt"
        testId="asset-debt"
        tint={blue}
        value={formatCurrencyAmount(debt, currencyCode)}
      />
      {net !== null && (
        <Tile
          label="Net Position"
          testId="asset-net-position"
          tint={covered ? 'bg-chart-actual-tint' : 'bg-danger-bg'}
          value={formatCurrencyAmount(net, currencyCode)}
        />
      )}
    </div>
  )
}

/** `empty` shows a message in place of an amount, in body text rather than as a figure. */
function Tile({ label, value, note, tint, testId, empty = false }: {
  label: string
  value: string
  note?: string
  tint: string
  testId: string
  empty?: boolean
}) {
  return (
    <div className={`min-w-0 rounded-card px-4 py-3 ${tint}`} data-testid={testId}>
      <dl className="min-w-0">
        <dt className="text-xs font-medium">{label}</dt>
        <dd className={empty ? 'text-sm break-words' : 'text-2xl font-semibold break-words tabular-nums'}>{value}</dd>
        {note && <dd className="text-xs tabular-nums">{note}</dd>}
      </dl>
    </div>
  )
}
