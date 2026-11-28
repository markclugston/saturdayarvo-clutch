import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ApiError } from '@/lib/api/client'
import {
  createAvailableBalance, deleteAvailableBalance, listAvailableBalances, type AvailableBalanceInput,
} from './api'

export function availableBalancesQueryKey(accountId: string) {
  return ['available-balances', accountId] as const
}

export function useAvailableBalances(accountId: string) {
  return useQuery({
    queryKey: availableBalancesQueryKey(accountId),
    queryFn: () => listAvailableBalances(accountId),
  })
}

export function useCreateAvailableBalance(accountId: string) {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: (input: AvailableBalanceInput) => createAvailableBalance(accountId, input),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: availableBalancesQueryKey(accountId) }),
  })
}

export function useDeleteAvailableBalance(accountId: string) {
  const queryClient = useQueryClient()
  const refresh = () =>
    queryClient.invalidateQueries({ queryKey: availableBalancesQueryKey(accountId) })

  return useMutation({
    mutationFn: (availableBalanceId: string) => deleteAvailableBalance(accountId, availableBalanceId),
    onSuccess: refresh,
    onError: (error) => {
      // A 404 means the entry is already gone, so refresh the list to remove it.
      if (error instanceof ApiError && error.status === 404) {
        void refresh()
      }
    },
  })
}
