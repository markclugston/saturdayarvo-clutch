import { useQueryClient } from '@tanstack/react-query'
import { LoaderCircle } from 'lucide-react'
import { useEffect } from 'react'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { ErrorMessage } from '@/components/ui/error-message'
import {
  loanPayoffTimelinePreferenceQueryKey,
  useLoanPayoffTimelinePreference,
  useSaveLoanPayoffTimelinePreference,
} from '@/features/preferences/api'
import type { LoanPayoffTimelineView, MortgageListItem } from '@/lib/api/schemas'
import { currentInterestRate, localToday, mortgageToDraft, rateChangeInputs, scheduleInputs } from './loanDraft'
import { LoanPayoffTimeline } from './LoanPayoffTimeline'
import { MortgageUnauthorizedError, useMortgages } from './api'
import { returnToSignIn } from './sessionExpiry'

export const LOAD_FAILED_MESSAGE = 'We couldn’t load your mortgages. Please try again.'
export const EMPTY_MESSAGE =
  'Set up a mortgage on an account’s Mortgage Details to see its Amortization Schedule here.'

type MortgagesPageProps = {
  /** The signed-in user's id; keys the saved Amortization Schedule view. */
  userId: string
}

/** One titled Amortization Schedule card for each account with complete mortgage details. */
export function MortgagesPage({ userId }: MortgagesPageProps) {
  const queryClient = useQueryClient()
  // Loaded alongside the mortgages; Burndown when nothing is saved or it fails or takes over 2 s.
  const viewPreference = useLoanPayoffTimelinePreference(userId)
  const view: LoanPayoffTimelineView = viewPreference.data?.view ?? 'Burndown'
  const viewSave = useSaveLoanPayoffTimelinePreference()
  const query = useMortgages()

  const loadUnauthorized = query.error instanceof MortgageUnauthorizedError
  useEffect(() => {
    if (loadUnauthorized) {
      void returnToSignIn(queryClient)
    }
  }, [loadUnauthorized, queryClient])

  if (query.isPending || (query.isFetching && !query.data) || viewPreference.isLoading) {
    return (
      <div className="flex items-center gap-3 text-fg-secondary" role="status">
        <LoaderCircle aria-hidden="true" className="size-5 shrink-0 animate-spin motion-reduce:animate-none" />
        <p>Loading...</p>
      </div>
    )
  }

  if (!query.data || loadUnauthorized) {
    if (loadUnauthorized) {
      // The session ended: the sign-in screen replaces this page, so show no alert.
      return null
    }
    return (
      <div className="space-y-3">
        <ErrorMessage>{LOAD_FAILED_MESSAGE}</ErrorMessage>
        <Button onClick={() => void query.refetch()} type="button" variant="secondary">Retry</Button>
      </div>
    )
  }

  if (query.data.length === 0) {
    return (
      <Card as="section">
        <p className="text-sm text-fg-secondary">{EMPTY_MESSAGE}</p>
      </Card>
    )
  }

  // One view for every card: switching any card switches all.
  function switchView() {
    const next: LoanPayoffTimelineView = view === 'Burndown' ? 'Schedule' : 'Burndown'
    // The cache is the shown view: set it first, so the switch never waits on the save.
    queryClient.setQueryData(loanPayoffTimelinePreferenceQueryKey(userId), { view: next })
    viewSave.save(next)
  }

  return (
    <div className="flex flex-1 flex-col gap-4">
      {query.data.map((mortgage) => (
        <MortgageCard key={mortgage.accountId} mortgage={mortgage} onSwitch={switchView} view={view} />
      ))}
    </div>
  )
}

type MortgageCardProps = {
  mortgage: MortgageListItem
  view: LoanPayoffTimelineView
  onSwitch: () => void
}

function MortgageCard({ mortgage, view, onSwitch }: MortgageCardProps) {
  const today = localToday()
  const draft = mortgageToDraft(mortgage)
  // The saved values drive the schedule; a legacy row that no longer passes the rules shows no schedule.
  const calculation = scheduleInputs(draft, today) ?? undefined
  const rateChanges = rateChangeInputs(draft, today) ?? undefined
  const currentRate = currentInterestRate(draft.rows, today) ?? undefined

  return (
    <LoanPayoffTimeline
      accountId={mortgage.accountId}
      calculation={calculation}
      currentRate={currentRate}
      disbursalDate={mortgage.disbursalDate}
      duration={mortgage.duration}
      onSwitch={onSwitch}
      paymentFrequency={mortgage.paymentFrequency}
      rateChanges={rateChanges}
      saved
      title={`${mortgage.accountName} Amortization Schedule`}
      view={view}
    />
  )
}
