import { Card, CardTitle } from '@/components/ui/card'
import { tickFormat } from '@/features/dashboard/chartAxis'
import type { BalanceSheetLine } from '@/lib/api/schemas'
import { allocationSegments } from './allocationSegments'

// Whole class names, so each is generated: segment n and its legend dot share colour n (064 research R2).
const SEGMENT_CLASSES = [
  'stroke-chart-category-1',
  'stroke-chart-category-2',
  'stroke-chart-category-3',
  'stroke-chart-category-4',
  'stroke-chart-category-5',
  'stroke-chart-category-6',
]
const DOT_CLASSES = [
  'bg-chart-category-1',
  'bg-chart-category-2',
  'bg-chart-category-3',
  'bg-chart-category-4',
  'bg-chart-category-5',
  'bg-chart-category-6',
]

const RADIUS = 38
const STROKE = 18
const CIRCUMFERENCE = 2 * Math.PI * RADIUS

type AssetAllocationCardProps = {
  /** The asset lines, largest first. */
  lines: BalanceSheetLine[]
  /** Total Assets, in the currency's minor units. */
  total: string
  currencyCode: string
}

/** A ring split by asset with Total Assets in its centre, and a legend of each segment's share (064). */
export function AssetAllocationCard({ lines, total, currencyCode }: AssetAllocationCardProps) {
  const segments = allocationSegments(lines, total)
  const name = `Asset Allocation: ${segments.map((segment) => `${segment.name} ${segment.share}`).join(', ')}`
  let start = 0

  return (
    <Card as="section" className="space-y-3 lg:shrink-0" data-testid="asset-allocation">
      <CardTitle as="h2">Asset Allocation</CardTitle>
      {segments.length === 0 ? (
        <p className="text-fg-secondary">There are no assets with value to show.</p>
      ) : (
        <div className="flex flex-wrap items-center gap-x-6 gap-y-3">
          <svg aria-label={name} className="size-36 shrink-0" role="img" viewBox="0 0 100 100">
            <g transform="rotate(-90 50 50)">
              {segments.map((segment) => {
                const length = segment.fraction * CIRCUMFERENCE
                const offset = -start * CIRCUMFERENCE
                start += segment.fraction
                return (
                  <circle
                    className={SEGMENT_CLASSES[segment.index - 1]}
                    cx="50"
                    cy="50"
                    data-part="segment"
                    fill="none"
                    key={segment.name}
                    r={RADIUS}
                    strokeDasharray={`${length} ${CIRCUMFERENCE - length}`}
                    strokeDashoffset={offset}
                    strokeWidth={STROKE}
                  />
                )
              })}
            </g>
            <g className="fill-fg" data-part="centre" textAnchor="middle">
              <text className="text-[11px] font-semibold" x="50" y="50">
                {tickFormat(currencyCode).format(Number(total))}
              </text>
              <text className="fill-fg-secondary text-[6px]" x="50" y="60">Total Assets</text>
            </g>
          </svg>
          <ul aria-label="Asset Allocation Legend" className="space-y-2 text-sm">
            {segments.map((segment) => (
              <li className="flex items-center gap-2" key={segment.name}>
                <span
                  aria-hidden="true"
                  className={`size-3 shrink-0 rounded-full ${DOT_CLASSES[segment.index - 1]}`}
                  data-part="legend-dot"
                />
                <span className="whitespace-nowrap">{segment.name}</span>
                <span className="ml-auto pl-3 tabular-nums">{segment.share}</span>
              </li>
            ))}
          </ul>
        </div>
      )}
    </Card>
  )
}
