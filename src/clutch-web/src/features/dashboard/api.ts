import { useQuery } from '@tanstack/react-query'
import { apiRequest } from '@/lib/api/client'
import { CashAtBankDeltaSchema, PropertiesSchema } from '@/lib/api/schemas'

/** The browser's local date as yyyy-MM-dd: the current month ends on the user's today (044 R1). */
export function localDate(now: Date): string {
  const two = (value: number) => String(value).padStart(2, '0')
  return `${now.getFullYear()}-${two(now.getMonth() + 1)}-${two(now.getDate())}`
}

export function useCashAtBankDelta() {
  const asOf = localDate(new Date())
  return useQuery({
    queryKey: ['cash-at-bank-delta', asOf],
    queryFn: () => apiRequest(`/api/dashboard/cash-at-bank-delta?asOf=${asOf}`, CashAtBankDeltaSchema),
    // Balances change on other pages (imports, deletes), so each visit reads them again.
    refetchOnMount: 'always',
  })
}

export function useProperties() {
  const asOf = localDate(new Date())
  return useQuery({
    queryKey: ['properties', asOf],
    queryFn: () => apiRequest(`/api/dashboard/properties?asOf=${asOf}`, PropertiesSchema),
    // Balances and rules change on other pages, so each visit reads them again.
    refetchOnMount: 'always',
  })
}
