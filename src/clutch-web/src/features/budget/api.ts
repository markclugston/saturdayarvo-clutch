import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { z } from 'zod'
import { apiRequest } from '@/lib/api/client'
import {
  AllocationResultSchema,
  BudgetReviewSchema,
  BudgetTransactionsSchema,
  CategoryBudgetSchema,
  RelearnStatusSchema,
  TransactionNoteSchema,
  type RelearnStatus,
  type TransactionNoteCoverage,
  type AllocationResult,
} from '@/lib/api/schemas'

export const budgetReviewQueryKey = (month: string) => ['budget-review', month] as const

export const budgetTransactionsQueryKey = (month: string, category: string) =>
  ['budget-review', month, 'transactions', category] as const

/** The month's category totals; refetched each visit, as balances change on other pages. */
export function useBudgetReview(month: string) {
  return useQuery({
    queryKey: budgetReviewQueryKey(month),
    queryFn: () => apiRequest(`/api/budget-review?month=${month}`, BudgetReviewSchema),
    refetchOnMount: 'always',
  })
}

/** The month's outgoing transactions allocated to a category itself (or `unallocated`). */
export function useBudgetTransactions(month: string, category: string) {
  return useQuery({
    queryKey: budgetTransactionsQueryKey(month, category),
    queryFn: () => apiRequest(
      `/api/budget-review/transactions?month=${month}&category=${encodeURIComponent(category)}`,
      BudgetTransactionsSchema,
    ),
    refetchOnMount: 'always',
  })
}

/** Every total, count and budget of the month derives from these queries, so a change refetches them all. */
function useInvalidateMonth(month: string) {
  const queryClient = useQueryClient()
  return () => queryClient.invalidateQueries({ queryKey: ['budget-review', month] })
}

export function addNote(input: { transactionId: string, coverage: TransactionNoteCoverage, text: string }) {
  return apiRequest('/api/budget-review/notes', TransactionNoteSchema, { method: 'POST', body: JSON.stringify(input) })
}

/** Blank text removes the note, which the server answers with 204. */
export function saveNote(noteId: string, input: { text: string, version: number }) {
  return apiRequest(
    `/api/budget-review/notes/${encodeURIComponent(noteId)}`,
    TransactionNoteSchema.optional(),
    { method: 'PUT', body: JSON.stringify(input) },
  )
}

type AllocateInput = { transactionIds: string[], categoryId: string | null, destination: string }

/**
 * `onMoved` follows the refetch, which can remove the row or bulk bar that asked for the move, so it
 * is given to the mutation itself: callbacks passed to `mutate` are dropped once their caller is gone.
 */
export function useAllocateTransactions(
  month: string,
  onMoved: (result: AllocationResult, input: AllocateInput) => void,
) {
  const invalidate = useInvalidateMonth(month)
  return useMutation<AllocationResult, Error, AllocateInput>({
    mutationFn: ({ transactionIds, categoryId }) => apiRequest('/api/budget-review/allocations', AllocationResultSchema, {
      method: 'PUT',
      body: JSON.stringify({ transactionIds, categoryId }),
    }),
    onSuccess: async (result, input) => {
      await invalidate()
      onMoved(result, input)
    },
  })
}

/** A category's budget is the same for every month, so a change refetches them all. */
function useInvalidateBudgets() {
  const queryClient = useQueryClient()
  return () => queryClient.invalidateQueries({ queryKey: ['budget-review'] })
}

export function useSetCategoryBudget(categoryId: string) {
  const invalidate = useInvalidateBudgets()
  return useMutation({
    mutationFn: (amount: string) => apiRequest(
      `/api/budget-review/budgets/${encodeURIComponent(categoryId)}`,
      CategoryBudgetSchema,
      { method: 'PUT', body: JSON.stringify({ amount }) },
    ),
    onSuccess: () => invalidate(),
  })
}

export function useClearCategoryBudget(categoryId: string) {
  const invalidate = useInvalidateBudgets()
  return useMutation({
    mutationFn: () => apiRequest(
      `/api/budget-review/budgets/${encodeURIComponent(categoryId)}`,
      z.undefined(),
      { method: 'DELETE' },
    ),
    onSuccess: () => invalidate(),
  })
}

export const relearnQueryKey = ['relearn'] as const

/** The caller's latest full relearn, or null when they have never run one (204). */
export function useRelearnStatus() {
  return useQuery<RelearnStatus | null>({
    queryKey: relearnQueryKey,
    queryFn: async () => (await apiRequest('/api/budget-review/relearn', RelearnStatusSchema.optional())) ?? null,
    refetchOnMount: 'always',
  })
}

export function useStartRelearn() {
  const queryClient = useQueryClient()
  return useMutation<RelearnStatus, Error, void>({
    mutationFn: () => apiRequest('/api/budget-review/relearn', RelearnStatusSchema, { method: 'POST' }),
    // The 202 body is the new status, shown at once (500 ms rule) before any event.
    onSuccess: (status) => { queryClient.setQueryData(relearnQueryKey, status) },
  })
}

export function useCancelRelearn() {
  const queryClient = useQueryClient()
  return useMutation<RelearnStatus, Error, void>({
    mutationFn: () => apiRequest('/api/budget-review/relearn/cancel', RelearnStatusSchema, { method: 'POST' }),
    onSuccess: (status) => { queryClient.setQueryData(relearnQueryKey, status) },
  })
}
