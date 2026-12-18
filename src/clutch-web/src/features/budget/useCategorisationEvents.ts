import { useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { z } from 'zod'
import { budgetReviewQueryKey, relearnQueryKey } from './api'

const RevisionSchema = z.coerce.number().int().nonnegative()
const FIRST_REOPEN_DELAY_MS = 5_000
const LONGEST_REOPEN_DELAY_MS = 60_000

/**
 * Refetches the Budget when the server says categorisations changed (074 FR-071). A bulk selection
 * holds the refetch, so rows are never removed from under it; nothing on screen says so (FR-070).
 */
export function useCategorisationEvents(month: string, selected: string[]) {
  const queryClient = useQueryClient()
  const [revision, setRevision] = useState<number | null>(null)
  const refetched = useRef<number | null>(null)

  // The browser reconnects a dropped stream by itself, but gives up for good on an error response
  // (too many streams, or a server restarting behind its proxy), so then the page opens a new one.
  useEffect(() => {
    if (typeof EventSource === 'undefined') {
      return
    }
    let source: EventSource
    let reopening: ReturnType<typeof setTimeout> | undefined
    let delay = FIRST_REOPEN_DELAY_MS
    const open = () => {
      source = new EventSource('/api/budget-review/events')
      source.addEventListener('categorised', (event) => {
        delay = FIRST_REOPEN_DELAY_MS
        const next = RevisionSchema.safeParse((event as MessageEvent<unknown>).data)
        if (next.success) {
          setRevision((current) => Math.max(current ?? next.data, next.data))
        }
      })
      // A relearn's progress moved: the status is read again (FR-044).
      source.addEventListener('relearn', () => {
        delay = FIRST_REOPEN_DELAY_MS
        void queryClient.invalidateQueries({ queryKey: relearnQueryKey })
      })
      source.addEventListener('error', () => {
        if (source.readyState !== EventSource.CLOSED) {
          return
        }
        source.close()
        reopening = setTimeout(open, delay)
        delay = Math.min(delay * 2, LONGEST_REOPEN_DELAY_MS)
      })
    }
    open()
    return () => {
      clearTimeout(reopening)
      source.close()
    }
  }, [queryClient])

  useEffect(() => {
    if (revision === null || (refetched.current !== null && revision <= refetched.current)) {
      return
    }
    // Any selection holds the refetch; clearing it lets the held refetch run (contracts/ui.md).
    if (selected.length > 0) {
      return
    }
    refetched.current = revision
    void queryClient.invalidateQueries({ queryKey: budgetReviewQueryKey(month).slice(0, 1) })
  }, [revision, selected, queryClient, month])
}
