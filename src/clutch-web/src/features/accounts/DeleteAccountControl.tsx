import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Trash2 } from 'lucide-react'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { DeleteDialog } from '@/components/ui/delete-dialog'
import { mortgagesQueryKey, periodBalancesQueryKey } from '@/features/mortgages/api'
import { returnToSignIn } from '@/features/mortgages/sessionExpiry'
import { ApiError } from '@/lib/api/client'
import type { Account } from '@/lib/api/schemas'
import { deleteAccount } from './api'
import { availableBalancesQueryKey } from './useAvailableBalances'

export const ACCOUNT_GONE_MESSAGE = 'This account no longer exists.'
export const ACCOUNT_DELETE_FAILED_MESSAGE = 'The account could not be deleted. Please try again.'

type DeleteAccountControlProps = {
  account: Pick<Account, 'id' | 'description'>
  /** The account is gone: deleted here, or found already deleted. */
  onDeleted: () => void
}

/** The red Delete Account button and the confirmation dialog it opens. */
export function DeleteAccountControl({ account, onDeleted }: DeleteAccountControlProps) {
  const queryClient = useQueryClient()
  const [open, setOpen] = useState(false)
  const deletion = useMutation({
    mutationFn: () => deleteAccount(account.id),
    onSuccess: () => leave(),
    onError: (error) => {
      if (statusOf(error) === 401) {
        void returnToSignIn(queryClient)
      }
    },
  })
  const status = statusOf(deletion.error)
  const gone = status === 404

  /** Drops the account from every cached list and picker, then leaves its page. */
  function leave() {
    onDeleted()
    for (const queryKey of [
      ['account', account.id],
      ['transactions', account.id],
      availableBalancesQueryKey(account.id),
    ]) {
      queryClient.removeQueries({ queryKey })
    }
    for (const queryKey of [['accounts'], mortgagesQueryKey, periodBalancesQueryKey]) {
      void queryClient.invalidateQueries({ queryKey })
    }
  }

  function close() {
    setOpen(false)
    if (gone) {
      leave()
    }
    deletion.reset()
  }

  function message(error: Error): string {
    if (gone) {
      return ACCOUNT_GONE_MESSAGE
    }
    return error instanceof ApiError && error.status === 409
      ? error.problem.detail ?? ACCOUNT_DELETE_FAILED_MESSAGE
      : ACCOUNT_DELETE_FAILED_MESSAGE
  }

  return (
    <>
      <Button
        className="ml-auto"
        disabled={deletion.isPending}
        onClick={() => setOpen(true)}
        type="button"
        variant="danger"
      >
        <Trash2 aria-hidden="true" className="size-4" />
        Delete Account
      </Button>
      {open && (
        <DeleteDialog
          busy={deletion.isPending}
          description={`Delete ${account.description}? This deletes the account and all of its transactions, available balances and import reviews. This cannot be undone.`}
          gone={gone}
          message={deletion.error ? message(deletion.error) : null}
          onClose={close}
          onConfirm={() => deletion.mutate()}
          title="Delete Account"
        />
      )}
    </>
  )
}

function statusOf(error: Error | null): number | null {
  return error instanceof ApiError ? error.status : null
}
