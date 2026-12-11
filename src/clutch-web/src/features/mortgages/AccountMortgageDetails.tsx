import { useQueryClient } from '@tanstack/react-query'
import { LoaderCircle } from 'lucide-react'
import { useEffect, useState } from 'react'
import { Button } from '@/components/ui/button'
import { ErrorMessage } from '@/components/ui/error-message'
import { useToast } from '@/components/ui/toast'
import { useUnsavedChanges } from '@/components/unsaved-changes/UnsavedChangesProvider'
import {
  MortgageUnauthorizedError,
  accountMortgageQueryKey,
  getAccountMortgage,
  useAccountMortgage,
  useInvalidateMortgageViews,
} from './api'
import { LoanDetailsForm } from './LoanDetailsForm'
import { returnToSignIn } from './sessionExpiry'
import { SessionExpiredDialog } from './SessionExpiredDialog'

export const MORTGAGE_LOAD_FAILED_MESSAGE = 'We couldn’t load the mortgage details. Please try again.'
export const MORTGAGE_ACCOUNT_GONE_MESSAGE = 'This account no longer exists.'
export const SAVED_MESSAGE = 'Mortgage saved'

type AccountMortgageDetailsProps = {
  accountId: string
}

/** Loads an account's mortgage details and hosts the Mortgage Details card that edits them. */
export function AccountMortgageDetails({ accountId }: AccountMortgageDetailsProps) {
  const queryClient = useQueryClient()
  const toast = useToast()
  const { isDirty } = useUnsavedChanges()
  const query = useAccountMortgage(accountId)
  const invalidateViews = useInvalidateMortgageViews()
  const [sessionExpired, setSessionExpired] = useState(false)
  const [gone, setGone] = useState(false)

  const loadUnauthorized = query.error instanceof MortgageUnauthorizedError
  useEffect(() => {
    if (loadUnauthorized) {
      if (isDirty) {
        setSessionExpired(true)
      } else {
        void returnToSignIn(queryClient)
      }
    }
  }, [loadUnauthorized, isDirty, queryClient])

  function handleUnauthorized() {
    if (isDirty) {
      setSessionExpired(true)
    } else {
      void returnToSignIn(queryClient)
    }
  }

  async function reload() {
    const latest = await getAccountMortgage(accountId)
    queryClient.setQueryData(accountMortgageQueryKey(accountId), latest)
    return latest
  }

  if (query.isPending) {
    return (
      <div className="flex items-center gap-3 text-fg-secondary" role="status">
        <LoaderCircle aria-hidden="true" className="size-5 shrink-0 animate-spin motion-reduce:animate-none" />
        <p>Loading mortgage details…</p>
      </div>
    )
  }

  if (loadUnauthorized) {
    // The session ended: the sign-in screen replaces this page, so show no alert.
    return null
  }

  if (gone) {
    return <ErrorMessage>{MORTGAGE_ACCOUNT_GONE_MESSAGE}</ErrorMessage>
  }

  if (!query.data) {
    return (
      <div className="space-y-3">
        <ErrorMessage>{MORTGAGE_LOAD_FAILED_MESSAGE}</ErrorMessage>
        <Button onClick={() => void query.refetch()} type="button" variant="secondary">Retry</Button>
      </div>
    )
  }

  const mortgage = query.data

  return (
    <>
      <LoanDetailsForm
        accountId={accountId}
        mortgage={mortgage}
        onGone={() => setGone(true)}
        onReload={reload}
        onSaved={(saved) => {
          queryClient.setQueryData(accountMortgageQueryKey(accountId), saved)
          toast.show(SAVED_MESSAGE)
          invalidateViews()
        }}
        onUnauthorized={handleUnauthorized}
      />
      {sessionExpired && (
        <SessionExpiredDialog
          onSignInAgain={() => {
            setSessionExpired(false)
            void returnToSignIn(queryClient)
          }}
          onStay={() => setSessionExpired(false)}
        />
      )}
    </>
  )
}
