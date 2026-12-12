import { ChevronDown } from 'lucide-react'
import { useState } from 'react'
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover'
import type { BudgetReview, BudgetTransaction } from '@/lib/api/schemas'
import { cn } from '@/lib/utils'
import { allocationText, categoryTone, type CategoryTone } from './budgetTree'
import { CategoryPicker } from './CategoryPicker'

const TONES: Record<CategoryTone, string> = {
  success: 'bg-success-bg text-success',
  info: 'bg-info-bg text-info',
  warning: 'bg-warning-bg text-warning',
  neutral: 'bg-neutral-bg text-neutral',
}

type CategoryPillProps = {
  summary: BudgetReview
  month: string
  /** The transactions it moves: one row's, or every selected one. */
  transactions: BudgetTransaction[]
  disabled?: boolean
}

/**
 * The category as a colour-coded pill that opens the category picker (FR-014, FR-015): on a row for its
 * transaction, and in the bulk bar for the selected ones, which share the category being viewed. There is
 * no separate change button: the pill is the control. A category's colour follows its top-level category.
 */
export function CategoryPill({ summary, month, transactions, disabled }: CategoryPillProps) {
  const [open, setOpen] = useState(false)
  const [pending, setPending] = useState(false)
  const categoryId = transactions[0]?.categoryId ?? null
  const path = allocationText(summary, categoryId)
  const subject = transactions.length === 1
    ? transactions[0]?.description ?? ''
    : `${transactions.length} Selected Transactions`
  const name = path.split(' > ').at(-1) ?? path

  return (
    <Popover
      onOpenChange={(next) => {
        if (!next && pending) {
          return
        }
        setOpen(next)
      }}
      open={open}
    >
      <PopoverTrigger
        aria-label={`Category For ${subject}: ${path}`}
        // The button is the 40px target; the chip inside it keeps its own size.
        className="inline-flex min-h-10 min-w-10 max-w-56 cursor-pointer items-center rounded-chip focus-visible:focus-ring disabled:cursor-not-allowed disabled:opacity-50"
        disabled={disabled}
        title={path}
      >
        <span className={cn('inline-flex min-w-0 items-center gap-1 rounded-chip px-2 py-1 text-sm font-medium', TONES[categoryTone(summary, categoryId)])}>
          <span className="truncate">{name}</span>
          <ChevronDown aria-hidden="true" className="size-4 shrink-0" />
        </span>
      </PopoverTrigger>
      <PopoverContent>
        <CategoryPicker
          month={month}
          onDone={() => setOpen(false)}
          onPendingChange={setPending}
          summary={summary}
          transactions={transactions}
        />
      </PopoverContent>
    </Popover>
  )
}
