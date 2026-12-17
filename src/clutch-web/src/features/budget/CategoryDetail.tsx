import { Card } from '@/components/ui/card'
import { ListLoadError, ListLoading } from '@/components/ui/list'
import type { BudgetReview } from '@/lib/api/schemas'
import { useBudgetReview, useBudgetTransactions } from './api'
import { BreakdownCard } from './BreakdownCard'
import { breakdownEntries, findCategory, UNALLOCATED } from './budgetTree'
import { BudgetTransactionsCard } from './BudgetTransactionsCard'
import { CategorySummaryBoxes } from './CategorySummaryBoxes'
import { addMonths } from './months'

type CategoryDetailProps = {
  summary: BudgetReview
  month: string
  /** A category id, or `unallocated`. */
  categoryKey: string
  /** Opens a category; null returns to the overview. */
  onSelect: (key: string | null) => void
  selected: string[]
  onSelectedChange: (ids: string[]) => void
}

/** One category for the month: one group of summary, breakdown and transactions (FR-007). Its path is in the page header. */
export function CategoryDetail({ summary, month, categoryKey, onSelect, selected, onSelectedChange }: CategoryDetailProps) {
  const transactions = useBudgetTransactions(month, categoryKey)
  const previous = useBudgetReview(addMonths(month, -1)).data
  const unallocated = categoryKey === UNALLOCATED
  const category = unallocated ? undefined : findCategory(summary, categoryKey)
  const previousTotal = previous && (unallocated
    ? previous.unallocated.total
    : findCategory(previous, categoryKey)?.total ?? '0.00')
  const breakdown = unallocated ? [] : breakdownEntries(summary, categoryKey)
  const items = transactions.data?.items

  return (
    <div className="space-y-4" data-testid="budget-detail">
      <Card className="space-y-3" data-testid="budget-group">
        <CategorySummaryBoxes
          budget={category?.budget ?? null}
          categoryId={unallocated ? null : categoryKey}
          previousTotal={previousTotal}
          total={unallocated ? summary.unallocated.total : category?.total ?? '0.00'}
        />
        {breakdown.length > 0 && <BreakdownCard entries={breakdown} onSelect={onSelect} />}
        {transactions.isError && !transactions.isFetching && !items ? (
          <ListLoadError onRetry={() => void transactions.refetch()}>
            Unable to load the transactions. Please try again.
          </ListLoadError>
        ) : items ? (
          <BudgetTransactionsCard
            items={items}
            month={month}
            onSelectedChange={onSelectedChange}
            selected={selected.filter((id) => items.some((item) => item.id === id))}
            summary={summary}
          />
        ) : (
          <ListLoading>Loading transactions…</ListLoading>
        )}
      </Card>
    </div>
  )
}
