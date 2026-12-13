import { z } from 'zod'
import { apiRequest } from '@/lib/api/client'
import {
  AccountSchema,
  AvailableBalanceItemSchema,
  type Account,
  type AvailableBalanceItem,
} from '@/lib/api/schemas'

export type AvailableBalanceInput = { balanceDate: string; amount: number }

const AccountsSchema = z.array(AccountSchema)
const AvailableBalancesSchema = z.array(AvailableBalanceItemSchema)
const EmptyResponseSchema = z.undefined()

export function getAccounts(): Promise<Account[]> {
  return apiRequest('/api/accounts', AccountsSchema)
}

export function getAccount(accountId: string): Promise<Account> {
  return apiRequest(`/api/accounts/${encodeURIComponent(accountId)}`, AccountSchema)
}

export function createAccount(description: string): Promise<Account> {
  return apiRequest('/api/accounts', AccountSchema, {
    method: 'POST',
    body: JSON.stringify({ description }),
  })
}

function availableBalancesPath(accountId: string): string {
  return `/api/accounts/${encodeURIComponent(accountId)}/available-balances`
}

export function deleteAccount(accountId: string): Promise<void> {
  return apiRequest(`/api/accounts/${encodeURIComponent(accountId)}`, EmptyResponseSchema, {
    method: 'DELETE',
  })
}

export function listAvailableBalances(accountId: string): Promise<AvailableBalanceItem[]> {
  return apiRequest(availableBalancesPath(accountId), AvailableBalancesSchema)
}

export function createAvailableBalance(
  accountId: string,
  input: AvailableBalanceInput,
): Promise<AvailableBalanceItem> {
  return apiRequest(availableBalancesPath(accountId), AvailableBalanceItemSchema, {
    method: 'POST',
    body: JSON.stringify(input),
  })
}

export function deleteAvailableBalance(accountId: string, availableBalanceId: string): Promise<void> {
  return apiRequest(
    `${availableBalancesPath(accountId)}/${encodeURIComponent(availableBalanceId)}`,
    EmptyResponseSchema,
    { method: 'DELETE' },
  ).then(() => undefined)
}

export function deleteTransaction(
  accountId: string,
  transactionId: string,
  signal?: AbortSignal,
): Promise<void> {
  const timeoutSignal = AbortSignal.timeout(8000)
  const requestSignal = signal
    ? AbortSignal.any([signal, timeoutSignal])
    : timeoutSignal

  return apiRequest(
    `/api/accounts/${encodeURIComponent(accountId)}/transactions/${encodeURIComponent(transactionId)}`,
    EmptyResponseSchema,
    { method: 'DELETE', signal: requestSignal },
  ).then(() => undefined)
}

export function updateAccountDescription(
  accountId: string,
  description: string,
): Promise<Account> {
  return apiRequest(`/api/accounts/${encodeURIComponent(accountId)}`, AccountSchema, {
    method: 'PATCH',
    body: JSON.stringify({ description }),
  })
}
