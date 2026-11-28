import { useState } from 'react'
import { CardTitle } from '@/components/ui/card'
import { DeleteDialog } from '@/components/ui/delete-dialog'
import {
  DeleteButton, ListActionsCell, ListActionsHeader, ListBody, ListCard, ListCell, ListEmpty, ListHead,
  ListHeaderCell, ListLoadError, ListLoading, ListRow, ListTable,
} from '@/components/ui/list'
import { useToast } from '@/components/ui/toast'
import { ApiError } from '@/lib/api/client'
import { formatCurrencyAmount } from '@/lib/formatCurrencyAmount'
import { formatListDate } from './formatListDate'
import { useAvailableBalances, useDeleteAvailableBalance } from './useAvailableBalances'

export const LOAD_FAILED_MESSAGE = 'We couldn’t load the available balances. Please try again.'
export const EMPTY_MESSAGE = 'Save an available balance to see it here.'
export const DELETE_FAILED_MESSAGE = 'The available balance could not be deleted. Please try again.'
export const DELETE_GONE_MESSAGE = 'This available balance no longer exists.'

/** The entry as its row shows it. */
type PendingDelete = { id: string; date: string; amount: string }

type AvailableBalancesListProps = {
  accountId: string
  currencyCode: string
}

export function AvailableBalancesList({ accountId, currencyCode }: AvailableBalancesListProps) {
  const balancesQuery = useAvailableBalances(accountId)
  const [pendingDelete, setPendingDelete] = useState<PendingDelete | null>(null)
  const title = <CardTitle as="h2" id="available-balances-heading">Available Balances</CardTitle>

  function content() {
    if (balancesQuery.isPending) {
      return <ListLoading>Loading available balances…</ListLoading>
    }

    if (balancesQuery.isError) {
      return (
        <ListLoadError onRetry={() => void balancesQuery.refetch()}>
          {LOAD_FAILED_MESSAGE}
        </ListLoadError>
      )
    }

    if (balancesQuery.data.length === 0) {
      return (
        <ListEmpty aria-labelledby="available-balances-heading" as="section" title={title}>
          {EMPTY_MESSAGE}
        </ListEmpty>
      )
    }

    return (
      <ListCard
        aria-labelledby="available-balances-heading"
        as="section"
        label="Available Balances"
        title={title}
      >
        <ListTable caption="Available balances for this account">
          <ListHead>
            <tr>
              <ListHeaderCell>Date</ListHeaderCell>
              <ListHeaderCell className="whitespace-nowrap" numeric>Available Balance</ListHeaderCell>
              <ListActionsHeader />
            </tr>
          </ListHead>
          <ListBody>
            {balancesQuery.data.map((balance) => {
              const date = formatListDate(balance.balanceDate)
              const amount = formatCurrencyAmount(balance.amount, currencyCode)
              return (
                <ListRow key={balance.id}>
                  <ListCell className="whitespace-nowrap">{date}</ListCell>
                  <ListCell numeric>{amount}</ListCell>
                  <ListActionsCell>
                    <DeleteButton
                      label={`Delete available balance ${date}`}
                      onClick={() => setPendingDelete({ id: balance.id, date, amount })}
                    />
                  </ListActionsCell>
                </ListRow>
              )
            })}
          </ListBody>
        </ListTable>
      </ListCard>
    )
  }

  return (
    <>
      {content()}
      {/* Outside the list, so it outlives a list that its own deletion empties. */}
      {pendingDelete && (
        <DeleteAvailableBalanceDialog
          accountId={accountId}
          balance={pendingDelete}
          onClose={() => setPendingDelete(null)}
        />
      )}
    </>
  )
}

type DeleteAvailableBalanceDialogProps = {
  accountId: string
  balance: PendingDelete
  onClose: () => void
}

function DeleteAvailableBalanceDialog({ accountId, balance, onClose }: DeleteAvailableBalanceDialogProps) {
  const deletion = useDeleteAvailableBalance(accountId)
  const toast = useToast()
  const gone = deletion.error instanceof ApiError && deletion.error.status === 404
  const message = !deletion.isError
    ? null
    : gone ? DELETE_GONE_MESSAGE : DELETE_FAILED_MESSAGE

  return (
    <DeleteDialog
      busy={deletion.isPending}
      description={`This permanently deletes the available balance of ${balance.amount} for ${balance.date}. This cannot be undone.`}
      gone={gone}
      message={message}
      onClose={onClose}
      onConfirm={() => deletion.mutate(balance.id, {
        onSuccess: () => {
          toast.show(`Available balance for ${balance.date} deleted`)
          onClose()
        },
      })}
      title="Delete Available Balance"
    />
  )
}
