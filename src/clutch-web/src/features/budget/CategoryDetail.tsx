import { ChevronRight } from 'lucide-react'
import { Fragment } from 'react'
import { Card } from '@/components/ui/card'
import { ListLoadError, ListLoading } from '@/components/ui/list'
import type { BudgetReview } from '@/lib/api/schemas'
import { useBudgetReview, useBudgetTransactions } from './api'
import { BreakdownCard } from './BreakdownCard'
import { breakdownEntries, categoryPath, findCategory, UNALLOCATED } from './budgetTree'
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

/** One category for the month: its path, then one group of summary, breakdown and transactions (FR-007). */
export function CategoryDetail({ summary, month, categoryKey, onSelect, selected, onSelectedChange }: CategoryDetailProps) {
  const transactions = useBudgetTransactions(month, categoryKey)
  const previous = useBudgetReview(addMonths(month, -1)).data
  const unallocated = categoryKey === UNALLOCATED
  const category = unallocated ? undefined : findCategory(summary, categoryKey)
  const path = unallocated
    ? [{ id: UNALLOCATED, name: 'Unallocated' }]
    : categoryPath(summary, categoryKey) ?? []
  const previousTotal = previous && (unallocated
    ? previous.unallocated.total
    : findCategory(previous, categoryKey)?.total ?? '0.00')
  const breakdown = unallocated ? [] : breakdownEntries(summary, categoryKey)
  const items = transactions.data?.items

  return (
    <div className="space-y-4" data-testid="budget-detail">
      <nav aria-label="Category Path">
        <ol className="flex flex-wrap items-center gap-1 text-sm">
          <li>
            <button
              className="inline-flex min-h-10 min-w-10 items-center justify-center rounded-control px-1 text-primary hover:bg-hover focus-visible:focus-ring"
              onClick={() => onSelect(null)}
              type="button"
            >
              Budget
            </button>
          </li>
          {path.map((part, index) => (
            <Fragment key={part.id}>
              <li aria-hidden="true"><ChevronRight className="size-4 text-fg-secondary" /></li>
              <li>
                {index === path.length - 1 ? (
                  <span aria-current="page" className="px-1 font-medium">{part.name}</span>
                ) : (
                  <button
                    className="inline-flex min-h-10 min-w-10 items-center justify-center rounded-control px-1 text-primary hover:bg-hover focus-visible:focus-ring"
                    onClick={() => onSelect(part.id)}
                    type="button"
                  >
                    {part.name}
                  </button>
                )}
              </li>
            </Fragment>
          ))}
        </ol>
      </nav>
      <Card className="space-y-3" data-testid="budget-group">
        <CategorySummaryBoxes
          budget={category?.budget ?? null}
          categoryId={unallocated ? null : categoryKey}
          previousTotal={previousTotal}
          total={unallocated ? summary.unallocated.total : category?.total ?? '0.00'}
        />
        {breakdown.length > 0 && <BreakdownCard entries={breakdown} onSelect={onSelect} />}
        {transactions.isError && !transactions.isFetching ? (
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
