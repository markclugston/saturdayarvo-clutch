import { useState, type ReactNode } from 'react'
import { ArrowDown, ArrowUp } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { ErrorMessage } from '@/components/ui/error-message'
import { EditButton } from '@/components/ui/list'
import { ApiError } from '@/lib/api/client'
import { cn } from '@/lib/utils'
import { formatCurrency, FormattedNumberField } from '@/features/mortgages/FormattedNumberField'
import { useClearCategoryBudget, useSetCategoryBudget } from './api'
import { cents, money, variance } from './format'
import { validateBudgetAmount } from './budgetValidation'

const NOT_AVAILABLE = '-'

/** Divides the columns once they sit side by side. */
const DIVIDED = 'lg:hairline-l lg:pl-5'

/** `part / whole` as a whole percentage; 0 when there is nothing to divide by. */
function percentOf(part: bigint, whole: bigint): number {
  return whole > 0n ? Number((part * 200n + whole) / (whole * 2n)) : 0
}

type ColumnProps = {
  label: string
  value: string
  testId: string
  tone?: string
  className?: string
  /** Sits beside the figure, such as the change badge or the budget's edit button. */
  aside?: ReactNode
  detail?: string
}

function Column({ label, value, testId, tone, className, aside, detail }: ColumnProps) {
  return (
    <div className={cn('min-w-0 space-y-1', className)} data-testid={testId}>
      <p className="text-sm text-fg-secondary">{label}</p>
      <div className="flex min-h-10 flex-wrap items-center gap-2">
        <p className={cn('text-2xl font-bold break-words tabular-nums', tone)}>{value}</p>
        {aside}
      </div>
      {detail !== undefined && <p className="text-sm text-fg-secondary">{detail}</p>}
    </div>
  )
}

/** Total Spent, with how it compares with the month before. */
function SpentColumn({ total, previousTotal }: { total: string, previousTotal: string | undefined }) {
  if (previousTotal === undefined) {
    return <Column label="Total Spent" testId="budget-total-spend" value={money(total)} />
  }
  const change = cents(total) - cents(previousTotal)
  const less = change < 0n
  const size = less ? -change : change
  const percent = percentOf(size, cents(previousTotal))
  const Arrow = less ? ArrowDown : ArrowUp
  const difference = variance(total, previousTotal).replace('-', '')
  return (
    <Column
      aside={change !== 0n && cents(previousTotal) > 0n && (
        <span
          className={cn(
            'inline-flex items-center gap-1 rounded-chip px-2 py-0.5 text-sm font-medium tabular-nums',
            less ? 'bg-success-bg text-success' : 'bg-danger-bg text-danger',
          )}
        >
          <Arrow aria-hidden="true" className="size-4" />
          <span className="sr-only">{less ? 'Down' : 'Up'} </span>
          {percent}%
        </span>
      )}
      detail={change === 0n ? 'Same as last month' : `${money(difference)} ${less ? 'less' : 'more'} than last month`}
      label="Total Spent"
      testId="budget-total-spend"
      value={money(total)}
    />
  )
}

type CategorySummaryBoxesProps = {
  /** The category's id; null for Unallocated, which cannot be given a budget (FR-008a). */
  categoryId: string | null
  total: string
  /** The month before's total; left out while it is not known. */
  previousTotal?: string
  budget: string | null
}

/** Total Spent, Budgeted, Remaining and Variance over a bar of how much of the budget is used (FR-008). */
export function CategorySummaryBoxes({ categoryId, total, previousTotal, budget }: CategorySummaryBoxesProps) {
  const remaining = budget === null ? null : variance(budget, total)
  const over = remaining?.startsWith('-') ?? false
  const used = budget === null ? 0 : percentOf(cents(total), cents(budget))
  const tone = remaining === null ? undefined : over ? 'text-danger' : 'text-success'
  const budgetable = budget !== null && cents(budget) > 0n
  return (
    <div className="hairline space-y-4 rounded-card p-5">
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <SpentColumn previousTotal={previousTotal} total={total} />
        {categoryId === null ? (
          <Column className={DIVIDED} label="Budgeted" testId="budget-budget" value={money('0.00')} />
        ) : (
          <BudgetColumn budget={budget} categoryId={categoryId} />
        )}
        <Column
          className={DIVIDED}
          label="Remaining"
          testId="budget-remaining"
          tone={tone}
          value={remaining === null ? NOT_AVAILABLE : money(remaining)}
        />
        <Column
          className={DIVIDED}
          detail={remaining === null ? undefined
            : budgetable ? `${Math.abs(100 - used)}% ${over ? 'over' : 'under'} budget`
              : `${over ? 'Over' : 'Under'} budget`}
          label="Variance"
          testId="budget-variance"
          tone={tone}
          value={remaining === null ? NOT_AVAILABLE : overSpendText(remaining)}
        />
      </div>
      <div className="flex items-center gap-4">
        <div
          aria-label="Budget Used"
          aria-valuemax={100}
          aria-valuemin={0}
          aria-valuenow={Math.min(used, 100)}
          aria-valuetext={`${used}% of budget`}
          className="h-4 min-w-0 flex-1 overflow-hidden rounded-full bg-raised"
          role="progressbar"
        >
          <div
            className={cn('h-full rounded-full', over ? 'bg-danger' : 'bg-chart-bar')}
            style={{ width: `${Math.min(used, 100)}%` }}
          />
        </div>
        <p className="shrink-0 text-sm text-fg-secondary tabular-nums">{used}% of budget</p>
      </div>
    </div>
  )
}

/** Spend less budget: below zero while there is budget left, `+` once over it. */
function overSpendText(remaining: string): string {
  if (remaining.startsWith('-')) {
    return `+${money(remaining.slice(1))}`
  }
  return money(remaining === '0.00' ? remaining : `-${remaining}`)
}

function BudgetColumn({ categoryId, budget }: { categoryId: string, budget: string | null }) {
  const [draft, setDraft] = useState<string | null>(null)
  const [error, setError] = useState<string | undefined>()
  const setBudget = useSetCategoryBudget(categoryId)
  const clearBudget = useClearCategoryBudget(categoryId)
  const pending = setBudget.isPending || clearBudget.isPending
  const editing = draft !== null

  function close() {
    setDraft(null)
    setError(undefined)
    setBudget.reset()
    clearBudget.reset()
  }

  function save() {
    const message = validateBudgetAmount(draft)
    if (message) {
      setError(message)
      return
    }
    setError(undefined)
    setBudget.mutate(draft ?? '', {
      onSuccess: close,
      onError: (failure) => setError(
        failure instanceof ApiError
          ? failure.problem.errors?.amount?.[0] ?? failure.problem.detail ?? 'The budget could not be saved.'
          : 'The budget could not be saved.',
      ),
    })
  }

  function clear() {
    setError(undefined)
    clearBudget.mutate(undefined, {
      onSuccess: close,
      onError: () => setError('The budget could not be cleared.'),
    })
  }

  return (
    <>
      <Column
        aside={!editing && (
          <EditButton
            label={budget === null ? 'Set Budget' : 'Edit Budget'}
            onClick={() => setDraft(budget ?? '')}
          />
        )}
        className={DIVIDED}
        label="Budgeted"
        testId="budget-budget"
        value={money(budget ?? '0.00')}
      />
      {editing && (
        <form
          className="order-last col-span-full max-w-md space-y-2"
          noValidate
          onSubmit={(event) => {
            event.preventDefault()
            save()
          }}
        >
          <FormattedNumberField
            autoFocus
            error={error}
            format={formatCurrency}
            id="category-budget"
            inputMode="decimal"
            label="Monthly Budget"
            onPanel
            onValueChange={(value) => {
              setDraft(value)
              setError(undefined)
            }}
            value={draft}
          />
          <div className="flex flex-wrap gap-2">
            <Button disabled={pending} type="submit">
              {setBudget.isPending ? 'Saving…' : 'Save Budget'}
            </Button>
            <Button disabled={pending} onClick={close} type="button" variant="secondary">Cancel</Button>
            {budget !== null && (
              <Button disabled={pending} onClick={clear} type="button" variant="secondary">
                {clearBudget.isPending ? 'Clearing…' : 'Clear Budget'}
              </Button>
            )}
          </div>
        </form>
      )}
      {error !== undefined && !editing && <ErrorMessage>{error}</ErrorMessage>}
    </>
  )
}
