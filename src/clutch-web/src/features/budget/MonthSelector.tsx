import { ChevronLeft, ChevronRight } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { addMonths, monthLabel } from './months'

const EARLIEST = '0001-01'
type MonthSelectorProps = {
  /** The month shown, `yyyy-MM`. */
  month: string
  /** The last month that can be shown: the last complete month. */
  latest: string
  onChange: (month: string) => void
}

/**
 * Steps through months, one at a time, around the month's name. The left arrow goes to the later month
 * and the right arrow to the earlier one (073 FR-001, FR-002).
 */
export function MonthSelector({ month, latest, onChange }: MonthSelectorProps) {
  return (
    <div className="flex items-center gap-2" role="group" aria-label="Month">
      <Button
        aria-label="Next Month"
        disabled={month >= latest}
        onClick={() => onChange(addMonths(month, 1))}
        size="icon"
        type="button"
        variant="tertiary"
      >
        <ChevronLeft aria-hidden="true" className="size-5" />
      </Button>
      <p aria-live="polite" className="min-w-40 text-center text-lg font-semibold" data-testid="budget-month">
        {monthLabel(month)}
      </p>
      <Button
        aria-label="Previous Month"
        disabled={month <= EARLIEST}
        onClick={() => onChange(addMonths(month, -1))}
        size="icon"
        type="button"
        variant="tertiary"
      >
        <ChevronRight aria-hidden="true" className="size-5" />
      </Button>
    </div>
  )
}
