import { afterEach, expect, it, vi } from 'vitest'
import { clearCsrfToken } from '@/lib/api/client'
import {
  createAvailableBalance, deleteAccount, deleteAvailableBalance, deleteTransaction, listAvailableBalances,
} from './api'

afterEach(() => {
  clearCsrfToken()
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})

const balance = {
  id: '550e8400-e29b-41d4-a716-446655440000',
  balanceDate: '2026-11-01',
  amount: '-12.50',
}

function stubBalances(respond: () => Response) {
  const fetchMock = vi.fn<typeof fetch>(async (input) => {
    const path = String(input)
    if (path === '/api/security/csrf-token') {
      return Response.json({ requestToken: 'test-token' })
    }
    if (path.startsWith('/api/accounts/account%2Fid/available-balances')) {
      return respond()
    }
    throw new Error(`Unexpected request: ${path}`)
  })
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

it('lists an account’s available balances', async () => {
  const fetchMock = stubBalances(() => Response.json([balance]))

  await expect(listAvailableBalances('account/id')).resolves.toEqual([balance])

  expect(fetchMock).toHaveBeenCalledWith(
    '/api/accounts/account%2Fid/available-balances',
    expect.objectContaining({ method: 'GET' }),
  )
})

it('rejects an available balance list with an unexpected shape', async () => {
  stubBalances(() => Response.json([{ ...balance, amount: -12.5 }]))

  await expect(listAvailableBalances('account/id')).rejects.toMatchObject({ name: 'ApiError' })
})

it('posts a new available balance with the anti-forgery token', async () => {
  const fetchMock = stubBalances(() => Response.json(balance, { status: 201 }))

  await expect(createAvailableBalance('account/id', { balanceDate: '2026-11-01', amount: -12.5 }))
    .resolves.toEqual(balance)

  const [path, init] = fetchMock.mock.calls.at(-1)!
  expect(path).toBe('/api/accounts/account%2Fid/available-balances')
  expect(init?.method).toBe('POST')
  expect(JSON.parse(String(init?.body))).toEqual({ balanceDate: '2026-11-01', amount: -12.5 })
  expect(new Headers(init?.headers).get('X-CSRF-TOKEN')).toBe('test-token')
})

it('sends a DELETE for one available balance with the anti-forgery token', async () => {
  const fetchMock = stubBalances(() => new Response(null, { status: 204 }))

  await expect(deleteAvailableBalance('account/id', 'balance/id')).resolves.toBeUndefined()

  const [path, init] = fetchMock.mock.calls.at(-1)!
  expect(path).toBe('/api/accounts/account%2Fid/available-balances/balance%2Fid')
  expect(init?.method).toBe('DELETE')
  expect(new Headers(init?.headers).get('X-CSRF-TOKEN')).toBe('test-token')
})

it('reports an available balance that is already gone as a 404', async () => {
  stubBalances(() => Response.json({ status: 404, title: 'Available balance not found.' }, { status: 404 }))

  await expect(deleteAvailableBalance('account/id', 'balance-id')).rejects.toMatchObject({ status: 404 })
})

it('surfaces the server’s field errors when a save is rejected', async () => {
  stubBalances(() => Response.json(
    { status: 400, errors: { balanceDate: ['An available balance already exists for this date'] } },
    { status: 400 },
  ))

  await expect(createAvailableBalance('account/id', { balanceDate: '2026-11-01', amount: 1 }))
    .rejects.toMatchObject({
      status: 400,
      problem: { errors: { balanceDate: ['An available balance already exists for this date'] } },
    })
})

function stubFetchWithCsrf(
  onDelete: (init?: RequestInit) => Promise<Response>,
) {
  const fetchMock = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const path = String(input)
    if (path === '/api/security/csrf-token') {
      return Response.json({ requestToken: 'test-token' })
    }
    if (path.startsWith('/api/accounts/account-id/transactions/transaction-id')) {
      return onDelete(init)
    }
    throw new Error(`Unexpected request: ${path}`)
  })
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

it('sends a DELETE for the transaction with an eight-second timeout', async () => {
  const timeoutSignal = new AbortController().signal
  const timeout = vi.spyOn(AbortSignal, 'timeout').mockReturnValue(timeoutSignal)
  const fetchMock = stubFetchWithCsrf(async () => new Response(null, { status: 204 }))

  await expect(deleteTransaction('account-id', 'transaction-id')).resolves.toBeUndefined()

  expect(timeout).toHaveBeenCalledWith(8000)
  expect(fetchMock).toHaveBeenCalledWith(
    '/api/accounts/account-id/transactions/transaction-id',
    expect.objectContaining({ method: 'DELETE', signal: timeoutSignal }),
  )
})

it('rejects with a TimeoutError when the eight-second timeout fires', async () => {
  const timeoutSignal = AbortSignal.abort(new DOMException('Timed out', 'TimeoutError'))
  vi.spyOn(AbortSignal, 'timeout').mockReturnValue(timeoutSignal)
  stubFetchWithCsrf((init) => Promise.reject(init?.signal?.reason))

  await expect(deleteTransaction('account-id', 'transaction-id')).rejects.toMatchObject({
    name: 'TimeoutError',
  })
})

it('forwards caller cancellation to the delete request', async () => {
  const controller = new AbortController()
  stubFetchWithCsrf((init) =>
    new Promise<Response>((_resolve, reject) => {
      const signal = init?.signal
      if (signal?.aborted) {
        reject(signal.reason)
        return
      }
      signal?.addEventListener('abort', () => reject(signal.reason), { once: true })
    }),
  )

  const request = deleteTransaction('account-id', 'transaction-id', controller.signal)
  controller.abort()

  await expect(request).rejects.toMatchObject({ name: 'AbortError' })
})

it('sends a DELETE for the account and accepts the empty response', async () => {
  const fetchMock = vi.fn<typeof fetch>(async (input) => String(input) === '/api/security/csrf-token'
    ? Response.json({ requestToken: 'test-token' })
    : new Response(null, { status: 204 }))
  vi.stubGlobal('fetch', fetchMock)

  await expect(deleteAccount('account/id')).resolves.toBeUndefined()

  const [path, init] = fetchMock.mock.calls.at(-1)!
  expect(path).toBe('/api/accounts/account%2Fid')
  expect(init?.method).toBe('DELETE')
  expect(new Headers(init?.headers).get('X-CSRF-TOKEN')).toBe('test-token')
})
