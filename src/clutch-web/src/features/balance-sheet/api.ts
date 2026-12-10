import { useQuery } from '@tanstack/react-query'
import { localDate } from '@/features/dashboard/api'
import { apiRequest } from '@/lib/api/client'
import { BalanceSheetSchema } from '@/lib/api/schemas'

export function useBalanceSheet() {
  const asOf = localDate(new Date())
  return useQuery({
    queryKey: ['balance-sheet', asOf],
    queryFn: () => apiRequest(`/api/balance-sheet?asOf=${asOf}`, BalanceSheetSchema),
    // Balances change on other pages (imports, deletes), so each visit reads them again.
    refetchOnMount: 'always',
  })
}
