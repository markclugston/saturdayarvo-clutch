import { UserCheck } from 'lucide-react'
import { Tooltip } from '@/components/ui/tooltip'
import type { BudgetTransaction } from '@/lib/api/schemas'

type AllocationConfidenceProps = Pick<BudgetTransaction, 'allocation' | 'confidencePercent'>

/** How sure the engine was of an automatic allocation, or a mark that the user made the allocation (075). */
export function AllocationConfidence({ allocation, confidencePercent }: AllocationConfidenceProps) {
  if (allocation === 'Manual') {
    return (
      <Tooltip content="You allocated this transaction yourself.">
        <span aria-label="Allocated by you" className="inline-flex" role="img" tabIndex={0}>
          <UserCheck aria-hidden="true" className="size-4" />
        </span>
      </Tooltip>
    )
  }

  return allocation === 'Automatic' && confidencePercent !== null ? <span>{confidencePercent}%</span> : null
}
