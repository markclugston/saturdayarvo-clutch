import { RefreshCw } from 'lucide-react'
import { useEffect, useRef } from 'react'
import { Button } from '@/components/ui/button'
import { useToast } from '@/components/ui/toast'
import { Tooltip } from '@/components/ui/tooltip'
import type { RelearnStatus } from '@/lib/api/schemas'
import { useCancelRelearn, useRelearnStatus, useStartRelearn } from './api'

const ACTIVE = ['Waiting', 'Running', 'Cancelling']

function endedMessage(status: RelearnStatus): string {
  const base = status.state === 'Completed'
    ? 'Relearn Completed'
    : status.state === 'Cancelled' ? 'Relearn Cancelled' : 'Relearn Did Not Complete'
  return status.skipped > 0 ? `${base}. ${status.skipped} transactions could not be reallocated.` : base
}

/** Starts, shows and cancels the user's full relearn (075 FR-040–FR-047). */
export function RelearnControl() {
  const status = useRelearnStatus().data ?? null
  const start = useStartRelearn()
  const cancel = useCancelRelearn()
  const { show } = useToast()
  const seenActive = useRef<string | null>(null)

  // Only a relearn this page saw in progress is announced; a page opened on an ended one stays quiet.
  useEffect(() => {
    if (!status) {
      return
    }
    if (ACTIVE.includes(status.state)) {
      seenActive.current = status.relearnId
    } else if (seenActive.current === status.relearnId) {
      seenActive.current = null
      show(endedMessage(status))
    }
  }, [status, show])

  if (!status || !ACTIVE.includes(status.state)) {
    return (
      <Tooltip content="Retrain and reallocate all transactions">
        <Button
          aria-label="Relearn: retrain and reallocate all transactions"
          disabled={start.isPending}
          onClick={() => start.mutate(undefined, { onError: () => show('Unable to start the relearn. Please try again.') })}
          type="button"
          variant="neutral"
        >
          <RefreshCw aria-hidden="true" />
          Relearn
        </Button>
      </Tooltip>
    )
  }

  const label = status.state === 'Waiting'
    ? 'Waiting To Start'
    : status.state === 'Cancelling' ? 'Cancelling' : status.phase ?? 'Relearning'
  const indeterminate = status.total === 0

  return (
    <div className="flex items-center gap-3" data-testid="relearn-control">
      <div className="min-w-40 space-y-1">
        <p aria-live="polite" className="text-sm font-medium">
          {label}
          {status.state === 'Running' && status.mlSkipped && <span className="text-fg-secondary"> · Relearning Skipped</span>}
          {status.phase === 'Reallocating' && status.total > 0 && (
            <span className="text-fg-secondary"> · {status.done} of {status.total}</span>
          )}
        </p>
        {status.state !== 'Waiting' && (
          <div
            aria-label="Relearn progress"
            aria-valuemax={indeterminate ? undefined : status.total}
            aria-valuemin={0}
            aria-valuenow={indeterminate ? undefined : status.done}
            className="h-1.5 overflow-hidden rounded-full bg-raised"
            role="progressbar"
          >
            <div
              className={indeterminate ? 'h-full w-1/3 animate-pulse bg-primary motion-reduce:animate-none' : 'h-full bg-primary'}
              style={indeterminate ? undefined : { width: `${Math.min(100, (status.done / status.total) * 100)}%` }}
            />
          </div>
        )}
      </div>
      {status.state !== 'Cancelling' && (
        <Button disabled={cancel.isPending} onClick={() => cancel.mutate(undefined, { onError: () => show('Unable to cancel the relearn. Please try again.') })} type="button" variant="neutral">Cancel</Button>
      )}
    </div>
  )
}
