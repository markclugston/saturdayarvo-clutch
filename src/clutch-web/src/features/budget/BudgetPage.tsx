import { useState } from 'react'
import { ListLoadError, ListLoading } from '@/components/ui/list'
import { PageHeading } from '@/components/ui/page-heading'
import { useBudgetReview } from './api'
import { categoryPath, findCategory, overviewRows, UNALLOCATED } from './budgetTree'
import { CategoryDetail } from './CategoryDetail'
import { CategoryOverviewCard } from './CategoryOverviewCard'
import { CategoryPath } from './CategoryPath'
import { MonthSelector } from './MonthSelector'
import { lastCompleteMonth } from './months'
import { RelearnControl } from './RelearnControl'
import { useCategorisationEvents } from './useCategorisationEvents'

/** The Budget page: one month's outgoing spend by category, drilled down the category tree (071). */
export function BudgetPage() {
  const [month, setMonth] = useState(() => lastCompleteMonth(new Date()))
  const [categoryKey, setCategoryKey] = useState<string | null>(null)
  const [selected, setSelected] = useState<string[]>([])
  const query = useBudgetReview(month)
  const summary = query.data
  // A category deleted since it was opened is no longer in the summary: show the overview.
  const open = summary && categoryKey !== null
    && (categoryKey === UNALLOCATED || findCategory(summary, categoryKey))
    ? categoryKey
    : null
  const path = !summary || open === null
    ? null
    : open === UNALLOCATED ? [{ id: UNALLOCATED, name: 'Unallocated' }] : categoryPath(summary, open)

  useCategorisationEvents(month, selected)

  // The selection belongs to one month and category, so changing either clears it (Story 5).
  function openCategory(key: string | null) {
    setSelected([])
    setCategoryKey(key)
  }

  return (
    <section aria-label="Budget" className="space-y-4" data-testid="budget-page">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <PageHeading>Budget</PageHeading>
          {path && <CategoryPath onSelect={openCategory} path={path} />}
        </div>
        <div className="flex flex-wrap items-center gap-3">
          <MonthSelector
            latest={lastCompleteMonth(new Date())}
            month={month}
            onChange={(next) => {
              setSelected([])
              setMonth(next)
            }}
          />
          <RelearnControl />
        </div>
      </div>
      {query.isError && !query.isFetching && !summary ? (
        <ListLoadError onRetry={() => void query.refetch()}>
          Unable to load the Budget. Please try again.
        </ListLoadError>
      ) : summary && summary.month === month ? (
        open === null ? (
          <CategoryOverviewCard onSelect={openCategory} rows={overviewRows(summary)} />
        ) : (
          <CategoryDetail
            categoryKey={open}
            month={month}
            onSelect={openCategory}
            onSelectedChange={setSelected}
            selected={selected}
            summary={summary}
          />
        )
      ) : (
        <ListLoading>Loading Budget…</ListLoading>
      )}
    </section>
  )
}
