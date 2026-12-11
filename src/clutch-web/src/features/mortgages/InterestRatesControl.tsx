import { useRef, useState, type ReactNode } from 'react'
import { Button } from '@/components/ui/button'
import { InterestRateChangesDialog } from './InterestRateChangesDialog'
import { type DraftErrors, type LoanDraft, type RateRowDraft } from './loanDraft'

type InterestRatesControlProps = {
  draft: LoanDraft
  today: string
  errors: DraftErrors
  saving: boolean
  /** Shown beside the button (the group's Save). */
  children?: ReactNode
  onRowsChange: (rows: RateRowDraft[]) => void
}

/** The "Interest Rates" button with the dialog it opens. */
export function InterestRatesControl({ draft, today, errors, saving, children, onRowsChange }: InterestRatesControlProps) {
  const trigger = useRef<HTMLButtonElement>(null)
  const [open, setOpen] = useState(false)

  return (
    <div className="flex items-center gap-3">
      <Button
        disabled={saving}
        onClick={() => setOpen(true)}
        ref={trigger}
        type="button"
        variant="secondary"
      >
        Interest Rates
      </Button>
      {children}
      <InterestRateChangesDialog
        draft={draft}
        errors={errors}
        finalFocus={trigger}
        onOpenChange={setOpen}
        onRowsChange={onRowsChange}
        open={open}
        saving={saving}
        today={today}
      />
    </div>
  )
}
