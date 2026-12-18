import { act, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ToastProvider } from '@/components/ui/toast'
import { apiRequest } from '@/lib/api/client'
import type { RelearnStatus } from '@/lib/api/schemas'
import { renderWithQueryClient } from '@/test/renderWithQueryClient'
import { relearnQueryKey } from './api'
import { RelearnControl } from './RelearnControl'

vi.mock('@/lib/api/client', async (importActual) => ({
  ...await importActual<typeof import('@/lib/api/client')>(),
  apiRequest: vi.fn(),
}))

function status(overrides: Partial<RelearnStatus> = {}): RelearnStatus {
  return {
    relearnId: 'r1', state: 'Running', phase: 'Reallocating', mlSkipped: false, done: 500, total: 2000, skipped: 0, endedAtUtc: null,
    ...overrides,
  }
}

function mockStatus(current: RelearnStatus | undefined) {
  vi.mocked(apiRequest).mockImplementation(async (path: string, _schema: unknown, init?: RequestInit) => {
    if (init?.method === 'POST' && path.endsWith('/cancel')) {
      return status({ state: 'Cancelling' }) as never
    }
    if (init?.method === 'POST') {
      return status({ state: 'Waiting', phase: null, done: 0, total: 0 }) as never
    }
    return current as never
  })
}

function renderControl() {
  return renderWithQueryClient(<ToastProvider><RelearnControl /></ToastProvider>)
}

describe('RelearnControl', () => {
  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('offers Relearn when there is none, and shows Waiting at once after it is pressed', async () => {
    mockStatus(undefined)
    renderControl()

    await userEvent.click(await screen.findByRole('button', { name: 'Relearn: retrain and reallocate all transactions' }))

    expect(await screen.findByText('Waiting To Start')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Cancel' })).toBeInTheDocument()
  })

  it('shows the phase, a progress bar and Cancel while running', async () => {
    mockStatus(status())
    renderControl()

    expect(await screen.findByText(/Reallocating/)).toHaveTextContent('500 of 2000')
    const bar = screen.getByRole('progressbar')
    expect(bar).toHaveAttribute('aria-valuenow', '500')
    expect(bar).toHaveAttribute('aria-valuemax', '2000')
    await userEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(await screen.findByText('Cancelling')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Cancel' })).not.toBeInTheDocument()
  })

  it('says when training was skipped, and an indeterminate bar has no value', async () => {
    mockStatus(status({ phase: 'Checking', mlSkipped: true, done: 0, total: 0 }))
    renderControl()

    expect(await screen.findByText(/Relearning Skipped/)).toBeInTheDocument()
    expect(screen.getByRole('progressbar')).not.toHaveAttribute('aria-valuenow')
  })

  it.each([
    ['Completed', 0, 'Relearn Completed'],
    ['Cancelled', 0, 'Relearn Cancelled'],
    ['Failed', 3, 'Relearn Did Not Complete. 3 transactions could not be reallocated.'],
  ] as const)('announces a relearn seen in progress that ends %s', async (state, skipped, message) => {
    let current = status()
    vi.mocked(apiRequest).mockImplementation(async () => current as never)
    const { queryClient } = renderControl()
    await screen.findByRole('progressbar')

    current = status({ state, skipped, endedAtUtc: '2026-12-01T00:00:00Z' })
    await act(() => queryClient.invalidateQueries({ queryKey: relearnQueryKey }))

    expect(await screen.findByText(message)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /^Relearn:/ })).toBeInTheDocument()
  })

  it.each([
    ['start', undefined, /^Relearn:/, 'Unable to start the relearn. Please try again.'],
    ['cancel', status(), 'Cancel', 'Unable to cancel the relearn. Please try again.'],
  ] as const)('says when the %s request fails', async (_request, current, name, message) => {
    vi.mocked(apiRequest).mockImplementation(async (_path: string, _schema: unknown, init?: RequestInit) => {
      if (init?.method === 'POST') {
        throw new Error('down')
      }
      return current as never
    })
    renderControl()

    await userEvent.click(await screen.findByRole('button', { name }))

    expect(await screen.findByText(message)).toBeInTheDocument()
  })

  it('shows no toast when the page opens on an ended relearn', async () => {
    mockStatus(status({ state: 'Completed', done: 10, total: 10, endedAtUtc: '2026-12-01T00:00:00Z' }))
    renderControl()

    expect(await screen.findByRole('button', { name: /^Relearn:/ })).toBeInTheDocument()
    expect(screen.queryByText('Relearn Completed')).not.toBeInTheDocument()
  })
})
