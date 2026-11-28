import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { act, renderHook, waitFor } from '@testing-library/react'
import type { ReactNode } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '@/lib/api/client'
import { createAvailableBalance, deleteAvailableBalance, listAvailableBalances } from './api'
import {
  useAvailableBalances, useCreateAvailableBalance, useDeleteAvailableBalance,
} from './useAvailableBalances'

vi.mock('./api', () => ({
  createAvailableBalance: vi.fn(),
  deleteAvailableBalance: vi.fn(),
  listAvailableBalances: vi.fn(),
}))

const balance = { id: 'balance-1', balanceDate: '2026-11-01', amount: '12.50' }

function setup() {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  const invalidate = vi.spyOn(queryClient, 'invalidateQueries')
  const wrapper = ({ children }: { children: ReactNode }) => (
    <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
  )
  return { invalidate, wrapper }
}

describe('useAvailableBalances', () => {
  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('reads the account’s available balances', async () => {
    vi.mocked(listAvailableBalances).mockResolvedValue([balance])
    const { wrapper } = setup()

    const { result } = renderHook(() => useAvailableBalances('account-1'), { wrapper })

    await waitFor(() => expect(result.current.data).toEqual([balance]))
    expect(listAvailableBalances).toHaveBeenCalledWith('account-1')
  })

  it('refreshes that account’s list after a save', async () => {
    vi.mocked(createAvailableBalance).mockResolvedValue(balance)
    const { invalidate, wrapper } = setup()
    const { result } = renderHook(() => useCreateAvailableBalance('account-1'), { wrapper })
    const input = { balanceDate: '2026-11-01', amount: 12.5 }

    await act(async () => { result.current.mutate(input) })

    await waitFor(() => expect(result.current.isSuccess).toBe(true))
    expect(createAvailableBalance).toHaveBeenCalledWith('account-1', input)
    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['available-balances', 'account-1'] })
  })

  it('refreshes that account’s list after a delete', async () => {
    vi.mocked(deleteAvailableBalance).mockResolvedValue(undefined)
    const { invalidate, wrapper } = setup()
    const { result } = renderHook(() => useDeleteAvailableBalance('account-1'), { wrapper })

    await act(async () => { result.current.mutate('balance-1') })

    await waitFor(() => expect(result.current.isSuccess).toBe(true))
    expect(deleteAvailableBalance).toHaveBeenCalledWith('account-1', 'balance-1')
    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['available-balances', 'account-1'] })
  })

  it('refreshes the list when the entry is already gone, but not after another failure', async () => {
    const { invalidate, wrapper } = setup()
    const { result } = renderHook(() => useDeleteAvailableBalance('account-1'), { wrapper })
    vi.mocked(deleteAvailableBalance).mockRejectedValueOnce(new ApiError(500, {}))

    await act(async () => { result.current.mutate('balance-1') })
    await waitFor(() => expect(result.current.isError).toBe(true))
    expect(invalidate).not.toHaveBeenCalled()

    vi.mocked(deleteAvailableBalance).mockRejectedValueOnce(new ApiError(404, {}))
    await act(async () => { result.current.mutate('balance-1') })

    await waitFor(() => expect(invalidate)
      .toHaveBeenCalledWith({ queryKey: ['available-balances', 'account-1'] }))
  })

  it('leaves the list alone when a save fails', async () => {
    vi.mocked(createAvailableBalance).mockRejectedValue(new Error('offline'))
    const { invalidate, wrapper } = setup()
    const { result } = renderHook(() => useCreateAvailableBalance('account-1'), { wrapper })

    await act(async () => { result.current.mutate({ balanceDate: '2026-11-01', amount: 1 }) })

    await waitFor(() => expect(result.current.isError).toBe(true))
    expect(invalidate).not.toHaveBeenCalled()
  })
})
