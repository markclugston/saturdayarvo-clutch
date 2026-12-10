import { CreditCard, Ellipsis, Gem, PiggyBank, type LucideIcon } from 'lucide-react'
import { CardTitle } from '@/components/ui/card'
import { ListBody, ListCard, ListCell, ListHead, ListHeaderCell, ListRow, ListTable } from '@/components/ui/list'
import type { BalanceSheetLine } from '@/lib/api/schemas'
import { formatCurrencyAmount } from '@/lib/formatCurrencyAmount'
import { barPercent, shareText } from './shareText'
import { topLines, type ShownLine } from './topLines'

// Assets have no type, so every one has the Total Assets icon (064 research R1).
const ICONS: Record<ShownLine['kind'], LucideIcon> = {
  asset: Gem,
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
}

/**
 * The Assets or Liabilities list of one currency's balance sheet. It follows the list standard (§12)
 * except for the three approved differences in the 064 plan: no visible header row, its Total beside
 * the title, and an empty Liabilities card that states the fact.
 */
export function BalanceLinesCard({ title, lines, total, currencyCode, emptyMessage, testId }: BalanceLinesCardProps) {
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
              return (
                <ListRow key={`${index}:${line.kind}:${line.name}`}>
                  <ListCell className="w-0 pr-0">
                    <Icon aria-hidden="true" className="size-5 text-fg-secondary" />
                  </ListCell>
                  <ListCell className="w-full">
                    <span className="block whitespace-nowrap font-medium">{line.name}</span>
                  </ListCell>
                  <ListCell numeric>{formatCurrencyAmount(line.amount, currencyCode)}</ListCell>
                  <ListCell numeric>{share}</ListCell>
                  <ListCell>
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
