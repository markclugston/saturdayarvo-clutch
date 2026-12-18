import { CardHeader } from '@/components/ui/card'
import { Checkbox } from '@/components/ui/checkbox'
import {
  ListBody, ListCard, ListCell, ListHead, ListHeaderCell, ListRow, ListTable,
} from '@/components/ui/list'
import type { BudgetReview, BudgetTransaction } from '@/lib/api/schemas'
import { AllocationConfidence } from './AllocationConfidence'
import { CategoryPill } from './CategoryPill'
import { dateText, money } from './format'
import { monthLabel } from './months'

/** The most transactions one request moves (data-model.md allocation rules). */
export const MAXIMUM_SELECTION = 500

type BudgetTransactionsCardProps = {
  summary: BudgetReview
  month: string
  items: BudgetTransaction[]
  /** The ids of the selected transactions. */
  selected: string[]
  onSelectedChange: (ids: string[]) => void
}

/**
 * The month's transactions in the category. A list per §12 except for the approved differences in
 * the 071 plan: a selection column with a bulk bar, and the category shown as a pill that opens the picker
 * (no row action column).
 */
export function BudgetTransactionsCard({ summary, month, items, selected, onSelectedChange }: BudgetTransactionsCardProps) {
  const chosen = items.filter((item) => selected.includes(item.id))
  const allSelected = items.length > 0 && chosen.length === items.length
  const tooMany = chosen.length > MAXIMUM_SELECTION

  if (items.length === 0) {
    return (
      <section aria-label="Transactions" className="space-y-3">
        <CardHeader as="h2" description={`0 transactions in ${monthLabel(month)}`} title="Transactions" />
        <p className="text-fg-secondary">Choose another month or category to review its transactions.</p>
      </section>
    )
  }

  function toggle(id: string) {
    onSelectedChange(selected.includes(id) ? selected.filter((item) => item !== id) : [...selected, id])
  }

  return (
    <ListCard
      label="Transactions"
      nested
      title={(
        <CardHeader
          action={chosen.length > 0 ? (
            <div className="flex flex-wrap items-center justify-end gap-3" data-testid="budget-bulk-bar">
              <p className="text-sm font-medium">{chosen.length} Selected</p>
              <CategoryPill disabled={tooMany} month={month} summary={summary} transactions={chosen} />
            </div>
          ) : undefined}
          as="h2"
          description={`${items.length} ${items.length === 1 ? 'transaction' : 'transactions'} in ${monthLabel(month)}`}
          title="Transactions"
        >
          {tooMany && <p className="text-sm text-danger" role="alert">Select 500 or fewer transactions.</p>}
        </CardHeader>
      )}
    >
      <ListTable caption="Transactions">
        <ListHead>
          <tr>
            <ListHeaderCell className="w-0">
              <Checkbox
                aria-label="Select All Transactions"
                // Its 40px target takes the header cell's padding, so the header keeps its height.
                className="-my-2"
                checked={allSelected}
                indeterminate={!allSelected && chosen.length > 0}
                onCheckedChange={() => onSelectedChange(allSelected ? [] : items.map((item) => item.id))}
              />
            </ListHeaderCell>
            <ListHeaderCell>Date</ListHeaderCell>
            <ListHeaderCell>Description</ListHeaderCell>
            <ListHeaderCell>Category</ListHeaderCell>
            <ListHeaderCell numeric>Confidence</ListHeaderCell>
            <ListHeaderCell numeric>Amount</ListHeaderCell>
          </tr>
        </ListHead>
        <ListBody>
          {items.map((item) => (
            <ListRow key={item.id}>
              <ListCell>
                <Checkbox
                  aria-label={`Select ${item.description}`}
                  checked={selected.includes(item.id)}
                  onCheckedChange={() => toggle(item.id)}
                />
              </ListCell>
              <ListCell className="whitespace-nowrap">{dateText(item.transactionDate)}</ListCell>
              <ListCell>
                <span className="block max-w-72 truncate font-medium" title={item.description}>{item.description}</span>
                <span className="block max-w-72 truncate text-xs text-fg-secondary" title={item.accountDescription}>
                  {item.accountDescription}
                </span>
              </ListCell>
              <ListCell><CategoryPill month={month} summary={summary} transactions={[item]} /></ListCell>
              <ListCell numeric><AllocationConfidence allocation={item.allocation} confidencePercent={item.confidencePercent} /></ListCell>
              <ListCell numeric>{money(item.amount)}</ListCell>
            </ListRow>
          ))}
        </ListBody>
      </ListTable>
    </ListCard>
  )
}
