import { act, renderHook, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { createElement, type ReactNode } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { apiRequest } from '@/lib/api/client'
import { balancePoints, useActualBalances } from './actualBalances'
import { periodBalancesQueryKey } from './api'
import { calculateSchedule, type ScheduledPeriod } from './scheduleCalculation'
import { installFakeApi, type FakeServer } from './testSupport'

vi.mock('@/lib/api/client', async (importOriginal) => ({
  ...(await importOriginal<typeof import('@/lib/api/client')>()),
  apiRequest: vi.fn(),
}))

const schedule: ScheduledPeriod[] = [
  { date: '2026-02-01', closingCents: 99000 },
  { date: '2026-03-01', closingCents: 98000 },
  { date: '2026-04-01', closingCents: 97000 },
  { date: '2026-05-01', closingCents: 0 },
] as ScheduledPeriod[]

describe('balancePoints', () => {
  it('skips blank cells and dates each point from its schedule row', () => {
    expect(balancePoints([null, '980.00', null, '10.50'], schedule)).toEqual([
      { date: '2026-03-01', amount: '980.00', value: 980 },
      { date: '2026-05-01', amount: '10.50', value: 10.5 },
    ])
  })

  // 041 FR-005: the point takes the moved date of its Bank Schedule row.
  it('places a balance at its period moved date', () => {
    const calculated = calculateSchedule({
      openingBalanceCents: 50_000_000,
      disbursalDate: '2023-11-29',
      duration: 360,
      paymentFrequency: 'Monthly',
      rateChanges: [{ annualRatePercent: 6, effectiveDate: '2023-11-29' }],
    }) ?? []

    const points = balancePoints([...Array<null>(35).fill(null), '341841.51'], calculated)

    // 29 Nov 2026 is a Sunday.
    expect(points).toEqual([{ date: '2026-11-30', amount: '341841.51', value: 341841.51 }])
  })

  it('never adds a point at the Disbursal Date', () => {
    const points = balancePoints(['1000.00'], schedule)

    expect(points).toHaveLength(1)
    expect(points[0]?.date).toBe('2026-02-01')
  })

  it('ignores trailing blanks and balances past the schedule', () => {
    expect(balancePoints(['1.00', null, null, null], schedule)).toHaveLength(1)
    expect(balancePoints(['1', '2', '3', '4', '5', '6'], schedule)).toHaveLength(4)
    expect(balancePoints([], schedule)).toEqual([])
  })

  it('passes negative and large values through unchanged', () => {
    expect(balancePoints(['-250.75', '99999999.99'], schedule)).toEqual([
      { date: '2026-02-01', amount: '-250.75', value: -250.75 },
      { date: '2026-03-01', amount: '99999999.99', value: 99999999.99 },
    ])
  })
})

describe('useActualBalances', () => {
  const account = { id: '11111111-1111-4111-8111-111111111111', description: 'Offset Account', currencyCode: 'NZD' }
  const rateChanges = [{ annualRatePercent: 12, effectiveDate: '2026-01-01' }]
  const params = { duration: 3, disbursalDate: '2026-01-01', paymentFrequency: 'Monthly' as const, rateChanges }
  let server: FakeServer

  let client: QueryClient

  function wrapper({ children }: { children: ReactNode }) {
    return createElement(QueryClientProvider, { client }, children)
  }

  beforeEach(() => {
    vi.resetAllMocks()
    client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    server = installFakeApi([])
    server.accounts = [account]
  })

  it('is none without an account and requests nothing', async () => {
    const { result } = renderHook(() => useActualBalances(undefined, params), { wrapper })

    expect(result.current.status).toBe('none')
    expect(result.current.balances).toEqual([])
    await Promise.resolve()
    expect(server.balanceRequests).toHaveLength(0)
    expect(vi.mocked(apiRequest)).not.toHaveBeenCalledWith(expect.stringContaining('period-balances'), expect.anything(), expect.anything())
  })

  it('is none when the account is missing from the accounts list', async () => {
    server.accounts = []
    const { result } = renderHook(() => useActualBalances(account.id, params), { wrapper })

    await waitFor(() => expect(vi.mocked(apiRequest)).toHaveBeenCalledWith('/api/accounts', expect.anything()))
    expect(result.current.status).toBe('none')
    expect(server.balanceRequests).toHaveLength(0)
  })

  it('is loading, then ready with the balances and the response currency', async () => {
    server.balances = { currencyCode: 'AUD', periodCount: 3, balances: [null, '980.00'], payments: [] }
    const release = server.holdBalances()
    const { result } = renderHook(() => useActualBalances(account.id, params), { wrapper })

    await waitFor(() => expect(result.current.status).toBe('loading'))
    release()
    await waitFor(() => expect(result.current.status).toBe('ready'))
    expect(result.current.balances).toEqual([null, '980.00'])
    expect(result.current.currencyCode).toBe('AUD')
    expect(result.current.periodCount).toBe(3)
  })

  it('is failed when the request fails', async () => {
    server.balancesError = new Error('boom')
    const { result } = renderHook(() => useActualBalances(account.id, params), { wrapper })

    await waitFor(() => expect(result.current.status).toBe('failed'))
    expect(result.current.balances).toEqual([])
  })

  it('falls back to the account currency while the response is not available', async () => {
    const release = server.holdBalances()
    const { result } = renderHook(() => useActualBalances(account.id, params), { wrapper })

    await waitFor(() => expect(result.current.status).toBe('loading'))
    expect(result.current.currencyCode).toBe('NZD')
    release()
  })

  it('sends the same request as the table: account, disbursal date, frequency and duration', async () => {
    renderHook(() => useActualBalances(account.id, params), { wrapper })

    await waitFor(() => expect(server.balanceRequests).toHaveLength(1))
    const query = new URLSearchParams(server.balanceRequests[0])
    expect(query.get('accountId')).toBe(account.id)
    expect(query.get('disbursalDate')).toBe('2026-01-01')
    expect(query.get('frequency')).toBe('Monthly')
    expect(query.get('duration')).toBe('3')
  })

  it('sends only the account when the details are incomplete (monthly fallback)', async () => {
    renderHook(() => useActualBalances(account.id, { duration: undefined }), { wrapper })

    await waitFor(() => expect(server.balanceRequests).toHaveLength(1))
    expect(new URLSearchParams(server.balanceRequests[0]).has('duration')).toBe(false)
  })

  describe('forecast', () => {
    beforeEach(() => {
      server.balances = {
        currencyCode: 'AUD',
        periodCount: 3,
        balances: ['1000.00', '900.00'],
        payments: ['0.00', '100.00'],
      }
    })

    // 1% a month on 900.00 is 9.00.
    it('projects the balances with the payment totals and the rate changes once ready', async () => {
      const { result } = renderHook(() => useActualBalances(account.id, params), { wrapper })

      await waitFor(() => expect(result.current.status).toBe('ready'))
      expect(result.current.forecast).toEqual([null, null, '809.00'])
    })

    // 042 US1 scenario 7: a transaction import or delete invalidates the period balances.
    it('recalculates from new payment totals when the period balances are invalidated', async () => {
      const { result } = renderHook(() => useActualBalances(account.id, params), { wrapper })
      await waitFor(() => expect(result.current.forecast).toEqual([null, null, '809.00']))

      server.balances = { ...server.balances, payments: ['0.00', '200.00'] }
      await act(() => client.invalidateQueries({ queryKey: periodBalancesQueryKey }))

      await waitFor(() => expect(result.current.forecast).toEqual([null, null, '709.00']))
    })

    it('recalculates for new rate changes without another request', async () => {
      const { result, rerender } = renderHook((props) => useActualBalances(account.id, props), {
        wrapper,
        initialProps: params,
      })
      await waitFor(() => expect(result.current.forecast).toEqual([null, null, '809.00']))

      rerender({ ...params, rateChanges: [{ annualRatePercent: 24, effectiveDate: '2026-01-01' }] })

      expect(result.current.forecast).toEqual([null, null, '818.00'])
      expect(server.balanceRequests).toHaveLength(1)
    })

    it.each([
      ['Mortgage Account', 'Duration'],
      ['Duration', 'Mortgage Account'],
    ])('recalculates when the %s changes', async (changed) => {
      const other = { ...account, id: '22222222-2222-4222-8222-222222222222' }
      server.accounts = [account, other]
      const { result, rerender } = renderHook((props) => useActualBalances(props.id, props.params), {
        wrapper,
        initialProps: { id: account.id, params },
      })
      await waitFor(() => expect(result.current.forecast).toEqual([null, null, '809.00']))

      server.balances = { ...server.balances, payments: ['0.00', '300.00'] }
      rerender(changed === 'Duration'
        ? { id: account.id, params: { ...params, duration: 4 } }
        : { id: other.id, params })

      await waitFor(() => expect(result.current.forecast[2]).toBe('609.00'))
    })

    it('is empty in the monthly fallback', async () => {
      server.balances = { ...server.balances, payments: [] }
      const { result } = renderHook(() => useActualBalances(account.id, { duration: undefined }), { wrapper })

      await waitFor(() => expect(result.current.status).toBe('ready'))
      expect(result.current.forecast).toEqual([])
    })

    it('is empty without an account', () => {
      const { result } = renderHook(() => useActualBalances(undefined, params), { wrapper })

      expect(result.current.forecast).toEqual([])
    })

    it('is empty while loading', async () => {
      const release = server.holdBalances()
      const { result } = renderHook(() => useActualBalances(account.id, params), { wrapper })

      await waitFor(() => expect(result.current.status).toBe('loading'))
      expect(result.current.forecast).toEqual([])
      release()
    })

    it('is empty when the request fails', async () => {
      server.balancesError = new Error('boom')
      const { result } = renderHook(() => useActualBalances(account.id, params), { wrapper })

      await waitFor(() => expect(result.current.status).toBe('failed'))
      expect(result.current.forecast).toEqual([])
    })

    it.each([
      ['Duration', { ...params, duration: undefined }],
      ['Disbursal Date', { ...params, disbursalDate: undefined }],
      ['Payment Frequency', { ...params, paymentFrequency: undefined }],
      ['rate changes', { ...params, rateChanges: undefined }],
    ])('is empty without a %s', async (_, incomplete) => {
      const { result } = renderHook(() => useActualBalances(account.id, incomplete), { wrapper })

      await waitFor(() => expect(result.current.status).toBe('ready'))
      expect(result.current.forecast).toEqual([])
    })
  })
})
