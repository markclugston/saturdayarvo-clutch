import { CreditCard, Ellipsis, PiggyBank, TrendingUp, type LucideIcon } from 'lucide-react'
import { CardTitle } from '@/components/ui/card'
import { ListBody, ListCard, ListCell, ListHead, ListHeaderCell, ListRow, ListTable } from '@/components/ui/list'
import type { BalanceSheetLine } from '@/lib/api/schemas'
import { cn } from '@/lib/utils'
import { formatCurrencyAmount } from '@/lib/formatCurrencyAmount'
import { barPercent, shareText } from './shareText'
import { topLines, type ShownLine } from './topLines'

// Assets have no type, so every one has the Total Assets icon (064 research R1).
const ICONS: Record<ShownLine['kind'], LucideIcon> = {
  asset: TrendingUp,
  savings: PiggyBank,
  account: CreditCard,
  other: Ellipsis,
}

type BalanceLinesCardProps = {
  title: 'Assets' | 'Liabilities'
  /** Every line, largest first; the list shows the 5 largest and an Other holding the rest. */
  lines: BalanceSheetLine[]
  /** The Total of the lines, in the currency's minor units. */
  total: string
  currencyCode: string
  emptyMessage: string
  testId: string
  /** Opens the asset or account of a line with an id; Savings and Other have none, so they are not clickable (065). */
  onOpen: (id: string) => void
}

/**
 * The Assets or Liabilities list of one currency's balance sheet. It follows the list standard (§12)
 * except for the three approved differences in the 064 plan (no visible header row, its Total beside
 * the title, and an empty Liabilities card that states the fact) and the 065 clickable row.
 */
export function BalanceLinesCard({
  title,
  lines,
  total,
  currencyCode,
  emptyMessage,
  testId,
  onOpen,
}: BalanceLinesCardProps) {
  return (
    <div className="h-full min-w-0" data-testid={testId}>
      {/* The Assets and Liabilities cards are as tall as each other, whatever their content. */}
      <ListCard
        as="section"
        className="h-full"
        trackClassName="h-full"
        empty={lines.length === 0 ? <p className="text-fg-secondary">{emptyMessage}</p> : undefined}
        label={title}
        title={(
          <div className="flex flex-wrap items-baseline justify-between gap-x-3">
            <CardTitle as="h2">{title}</CardTitle>
            <p className="text-sm">
              <span className="text-fg-secondary">Total </span>
              <span className="font-semibold tabular-nums">{formatCurrencyAmount(total, currencyCode)}</span>
            </p>
          </div>
        )}
      >
        <ListTable caption={title}>
          {/* No visible header row (approved difference): the column headers are for screen readers only, and the
              header stays in the table's flow with no height, so the list's scrolling works as it does elsewhere. */}
          <ListHead>
            <tr>
              <ListHeaderCell className="p-0"><span className="sr-only">Type</span></ListHeaderCell>
              <ListHeaderCell className="p-0"><span className="sr-only">Name</span></ListHeaderCell>
              <ListHeaderCell className="p-0" numeric><span className="sr-only">Amount</span></ListHeaderCell>
              <ListHeaderCell className="p-0" numeric><span className="sr-only">Share</span></ListHeaderCell>
              <ListHeaderCell className="p-0"><span className="sr-only">Share Bar</span></ListHeaderCell>
            </tr>
          </ListHead>
          <ListBody>
            {topLines(lines).map((line, index) => {
              const Icon = ICONS[line.kind]
              const share = shareText(line.amount, total)
              const id = line.id
              // The hover tint is on the cells, rounded at the row's ends like the navigation tabs (a row cannot round).
              const tint = id === null ? undefined : 'group-hover:bg-hover'
              const first = id === null ? undefined : 'rounded-l-control group-hover:bg-hover'
              const last = id === null ? undefined : 'rounded-r-control group-hover:bg-hover'
              return (
                // The row's click also receives the button's, so Enter and Space open it once (065 approved difference).
                <ListRow
                  className={id === null ? undefined : 'group cursor-pointer'}
                  key={`${index}:${line.kind}:${line.name}`}
                  onClick={id === null ? undefined : () => onOpen(id)}
                >
                  <ListCell className={cn('w-0 pr-0', first)}>
                    <Icon aria-hidden="true" className="size-5 text-fg-secondary" />
                  </ListCell>
                  <ListCell className={cn('w-full', tint)}>
                    {id === null ? (
                      <span className="block whitespace-nowrap font-medium">{line.name}</span>
                    ) : (
                      <button
                        className="block whitespace-nowrap rounded-control text-left font-medium focus-visible:focus-ring"
                        type="button"
                      >
                        {line.name}
                      </button>
                    )}
                  </ListCell>
                  <ListCell className={tint} numeric>{formatCurrencyAmount(line.amount, currencyCode)}</ListCell>
                  <ListCell className={tint} numeric>{share}</ListCell>
                  <ListCell className={last}>
                    <div
                      aria-label={`${line.name} ${share} of Total ${title}`}
                      className="h-2 w-24 overflow-hidden rounded-full bg-chart-track"
                      role="img"
                    >
                      <div
                        className={`h-full rounded-full ${title === 'Assets' ? 'bg-chart-forecast' : 'bg-danger'}`}
                        style={{ width: `${barPercent(line.amount, total)}%` }}
                      />
                    </div>
                  </ListCell>
                </ListRow>
              )
            })}
          </ListBody>
        </ListTable>
      </ListCard>
    </div>
  )
}
