import { Search } from 'lucide-react'
import { useId, useMemo, useState, type KeyboardEvent } from 'react'
import { ErrorMessage } from '@/components/ui/error-message'
import { useToast } from '@/components/ui/toast'
import { ApiError } from '@/lib/api/client'
import type { BudgetReview, BudgetTransaction } from '@/lib/api/schemas'
import { cn } from '@/lib/utils'
import { useAllocateTransactions } from './api'
import { filterPickerOptions } from './budgetTree'

type CategoryPickerProps = {
  summary: BudgetReview
  month: string
  /** The transactions to move; one or many. */
  transactions: BudgetTransaction[]
  /** Called once the transactions have moved. */
  onDone: () => void
  /** Called when the picker is busy, so its container can refuse to close. */
  onPendingChange?: (pending: boolean) => void
}

/**
 * Chooses the destination of one or more transactions (FR-014, FR-015): a search box over a listbox of
 * every category in tree order with Unallocated first. Shown in a popover from a category pill, on a
 * row or in the bulk bar.
 */
export function CategoryPicker({ summary, month, transactions, onDone, onPendingChange }: CategoryPickerProps) {
  const [filter, setFilter] = useState('')
  /** The option the arrow keys moved to; null until they are used after a filter change. */
  const [active, setActive] = useState<number | null>(null)
  const listId = useId()
  const toast = useToast()
  const allocate = useAllocateTransactions(month, (result, { destination }) => {
    const moved = result.changed + result.unchanged
    toast.show(`Moved ${moved} ${moved === 1 ? 'transaction' : 'transactions'} to ${destination}`)
    onDone()
  })
  const options = useMemo(() => filterPickerOptions(summary, filter), [summary, filter])
  // The current allocation is marked when every transaction shares it.
  const current = new Set(transactions.map((transaction) => transaction.categoryId)).size === 1
    ? transactions[0]?.categoryId ?? null
    : undefined
  // The highlight starts on the first match, not on a parent listed above it (076 FR-005).
  const start = active ?? options.findIndex((option) => option.match)
  const activeIndex = Math.min(Math.max(start, 0), Math.max(options.length - 1, 0))
  const pending = allocate.isPending

  function choose(categoryId: string | null, name: string) {
    if (pending) {
      return
    }
    onPendingChange?.(true)
    allocate.mutate(
      { transactionIds: transactions.map((transaction) => transaction.id), categoryId, destination: name },
      { onSettled: () => onPendingChange?.(false) },
    )
  }

  function onKeyDown(event: KeyboardEvent<HTMLInputElement>) {
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault()
      const step = event.key === 'ArrowDown' ? 1 : -1
      const next = Math.min(Math.max(activeIndex + step, 0), options.length - 1)
      setActive(next)
      // Focus stays in the filter box, so the list does not scroll by itself.
      document.getElementById(`${listId}-${next}`)?.scrollIntoView?.({ block: 'nearest' })
    } else if (event.key === 'Enter') {
      event.preventDefault()
      const option = options[activeIndex]
      if (option) {
        choose(option.id, option.name)
      }
    }
  }

  return (
    <div className="space-y-2">
      <div className="relative">
        <Search aria-hidden="true" className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-fg-secondary" />
        <input
          aria-activedescendant={options[activeIndex] ? `${listId}-${activeIndex}` : undefined}
          aria-controls={listId}
          aria-expanded="true"
          aria-label="Filter Categories"
          autoComplete="off"
          autoFocus
          className="h-10 w-full rounded-control bg-raised pl-9 pr-3 text-sm text-fg placeholder:text-fg-secondary focus-visible:focus-ring"
          disabled={pending}
          onChange={(event) => {
            setFilter(event.currentTarget.value)
            setActive(null)
          }}
          onKeyDown={onKeyDown}
          placeholder="Search categories…"
          role="combobox"
          value={filter}
        />
      </div>
      <div
        aria-busy={pending}
        aria-label="Categories"
        className="max-h-64 overflow-auto rounded-control p-1"
        id={listId}
        role="listbox"
      >
        {options.map((option, index) => (
          <div
            aria-disabled={pending || undefined}
            aria-selected={option.id === current}
            className={cn(
              'cursor-pointer rounded-control px-3 py-2.5 text-sm',
              option.id === current && 'bg-selected font-medium',
              index === activeIndex && 'bg-hover',
              pending && 'cursor-not-allowed opacity-50',
            )}
            id={`${listId}-${index}`}
            key={option.id ?? 'unallocated'}
            onClick={() => choose(option.id, option.name)}
            role="option"
            style={{ paddingLeft: `${0.75 + option.depth * 1.25}rem` }}
          >
            {option.name}
          </div>
        ))}
        {options.length === 0 && <p className="px-3 py-2 text-sm text-fg-secondary">No categories match.</p>}
      </div>
      {pending && <p className="text-sm text-fg-secondary" role="status">Moving transactions…</p>}
      {allocate.isError && <ErrorMessage>{failureText(allocate.error, transactions)}</ErrorMessage>}
    </div>
  )
}

/** Names each transaction that failed by its description, or the destination problem (FR-022). */
function failureText(error: Error, transactions: BudgetTransaction[]): string {
  if (!(error instanceof ApiError)) {
    return 'The transactions could not be moved. Please try again.'
  }
  const { errors } = error.problem
  const failing = errors?.transactionIds
  if (failing && failing.length > 0) {
    const names = failing.map((message) => {
      const id = /^Transaction (\S+) /.exec(message)?.[1]
      return transactions.find((transaction) => transaction.id === id)?.description ?? 'A transaction'
    })
    return `No transactions were moved. These could not be found: ${names.join(', ')}.`
  }
  return errors?.categoryId?.[0]
    ?? errors?.transactionIds?.[0]
    ?? error.problem.detail
    ?? 'The transactions could not be moved. Please try again.'
}
