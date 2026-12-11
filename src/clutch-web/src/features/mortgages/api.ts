import { useQuery, useQueryClient } from '@tanstack/react-query'
import { ApiError, apiRequest } from '@/lib/api/client'
import {
  AccountMortgageSchema,
  MortgageListSchema,
  PeriodBalancesSchema,
  type AccountMortgage,
  type MortgageInput,
  type MortgageListItem,
} from '@/lib/api/schemas'

export const mortgagesQueryKey = ['mortgages'] as const

export const accountMortgageQueryKey = (accountId: string) => ['account-mortgage', accountId] as const

/** The session ended (401). Not a load failure: the screen returns to sign-in or asks the user. */
export class MortgageUnauthorizedError extends Error {
  constructor() {
    super('Your sign-in has expired.')
    this.name = 'MortgageUnauthorizedError'
  }
}

/** The account (or its mortgage details) no longer exists for this user (404). */
export class MortgageGoneError extends Error {
  constructor() {
    super('This account no longer has these mortgage details')
    this.name = 'MortgageGoneError'
  }
}

/** The mortgage changed since it was loaded (409). */
export class MortgageChangedError extends Error {
  constructor() {
    super('This mortgage was changed elsewhere; reload to see the latest')
    this.name = 'MortgageChangedError'
  }
}

/** 400 with messages keyed by field path (e.g. `interestRateChanges[1].effectiveDate`). */
export class MortgageValidationError extends Error {
  readonly fieldErrors: Record<string, string>

  constructor(fieldErrors: Record<string, string>) {
    super('The mortgage is invalid.')
    this.name = 'MortgageValidationError'
    this.fieldErrors = fieldErrors
  }
}

function translate(error: unknown): unknown {
  if (!(error instanceof ApiError)) {
    return error
  }
  if (error.status === 401) {
    return new MortgageUnauthorizedError()
  }
  if (error.status === 404) {
    return new MortgageGoneError()
  }
  if (error.status === 409 && error.problem.type?.endsWith('/mortgage-changed')) {
    return new MortgageChangedError()
  }
  if (error.status === 400 && error.problem.errors) {
    const fieldErrors: Record<string, string> = {}
    for (const [key, messages] of Object.entries(error.problem.errors)) {
      const first = messages[0]
      if (first) {
        fieldErrors[key] = first
      }
    }
    if (Object.keys(fieldErrors).length > 0) {
      return new MortgageValidationError(fieldErrors)
    }
  }
  return error
}

async function request<T>(call: () => Promise<T>): Promise<T> {
  try {
    return await call()
  } catch (error) {
    throw translate(error)
  }
}

export function listMortgages(): Promise<MortgageListItem[]> {
  return request(() => apiRequest('/api/mortgages', MortgageListSchema))
}

const mortgagePath = (accountId: string) => `/api/accounts/${encodeURIComponent(accountId)}/mortgage`

export function getAccountMortgage(accountId: string): Promise<AccountMortgage> {
  return request(() => apiRequest(mortgagePath(accountId), AccountMortgageSchema))
}

export function saveAccountMortgage(
  accountId: string,
  version: number,
  input: MortgageInput,
): Promise<AccountMortgage> {
  return request(() => apiRequest(mortgagePath(accountId), AccountMortgageSchema, {
    method: 'PUT',
    body: JSON.stringify({ ...input, version }),
  }))
}

export const periodBalancesQueryKey = ['mortgage-period-balances'] as const

export type PeriodBalanceRequest = {
  accountId: string
  /** All three, or none (monthly fallback from the account's history). */
  schedule?: { disbursalDate: string; frequency: string; duration: number }
}

export function getPeriodBalances({ accountId, schedule }: PeriodBalanceRequest) {
  const params = new URLSearchParams({ accountId })
  if (schedule) {
    params.set('disbursalDate', schedule.disbursalDate)
    params.set('frequency', schedule.frequency)
    params.set('duration', String(schedule.duration))
  }
  return apiRequest(`/api/mortgages/period-balances?${params.toString()}`, PeriodBalancesSchema)
}

export function usePeriodBalances(request: PeriodBalanceRequest | null) {
  return useQuery({
    queryKey: [...periodBalancesQueryKey, request?.accountId, request?.schedule ?? null],
    queryFn: () => getPeriodBalances(request as PeriodBalanceRequest),
    enabled: request !== null,
  })
}

export function useMortgages() {
  return useQuery({ queryKey: mortgagesQueryKey, queryFn: listMortgages })
}

export function useAccountMortgage(accountId: string) {
  return useQuery({
    queryKey: accountMortgageQueryKey(accountId),
    queryFn: () => getAccountMortgage(accountId),
  })
}

/** After a save: the Mortgages tab and the period balances read the details too. */
export function useInvalidateMortgageViews() {
  const queryClient = useQueryClient()
  return () => {
    void queryClient.invalidateQueries({ queryKey: mortgagesQueryKey })
    void queryClient.invalidateQueries({ queryKey: periodBalancesQueryKey })
  }
}
