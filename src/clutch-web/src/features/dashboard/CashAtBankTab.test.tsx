import { act, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { apiRequest } from '@/lib/api/client'
import { renderWithQueryClient } from '@/test/renderWithQueryClient'
import { CASH_PLOT_MIN_HEIGHT } from './chartAxis'
import { CashAtBankTab } from './CashAtBankTab'
import { usePlotHeight } from './usePlotHeight'
import { chartOf } from './testSupport'

vi.mock('@/lib/api/client', async (importActual) => ({
  ...await importActual<typeof import('@/lib/api/client')>(),
  apiRequest: vi.fn(),
}))

vi.mock('./usePlotHeight', async (importActual) => {
  const actual = await importActual<typeof import('./usePlotHeight')>()
  return { usePlotHeight: vi.fn(actual.usePlotHeight) }
})

const ACCOUNT = { id: '00000000-0000-4000-8000-000000000001', description: 'Everyday' }

function respond(delta: unknown, accounts: unknown[] = [ACCOUNT]) {
  vi.mocked(apiRequest).mockImplementation((path: string) =>
    Promise.resolve((path === '/api/accounts' ? accounts : delta) as never))
}

const requestedPaths = () => vi.mocked(apiRequest).mock.calls.map((call) => call[0])

const card = (title: string) => within(screen.getByRole('heading', { level: 2, name: title }).closest('section')!)

const cardTitles = () => screen.getAllByRole('heading', { level: 2 }).map((heading) => heading.textContent)

/** The "As of" line under each card title (051), or undefined where there is none. */
const subtitles = () => screen.getAllByRole('heading', { level: 2 })
  .map((heading) => heading.nextElementSibling?.tagName === 'P' ? heading.nextElementSibling.textContent : undefined)

describe('CashAtBankTab', () => {
  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('shows progress at once and asks with the local date', () => {
    vi.mocked(apiRequest).mockReturnValue(new Promise(() => {}))
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date(2026, 0, 5, 0, 30))
    try {
      renderWithQueryClient(<CashAtBankTab />)
    } finally {
      vi.useRealTimers()
    }

    expect(screen.getByRole('status')).toHaveTextContent('Loading dashboard…')
    expect(vi.mocked(apiRequest).mock.calls[0]?.[0])
      .toBe('/api/dashboard/cash-at-bank-delta?asOf=2026-01-05')
  })

  it('shows an error with Retry, which loads again', async () => {
    vi.mocked(apiRequest).mockRejectedValueOnce(new TypeError('Failed to fetch'))
      .mockResolvedValue(chartOf(['50.00']) as never)
    renderWithQueryClient(<CashAtBankTab />)

    expect(await screen.findByRole('alert')).toHaveTextContent('Unable to load the dashboard.')
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByRole('img', { name: 'Jan 2024: +$50.00' })).toBeInTheDocument()
  })

  it('shows the error rather than an earlier result when reloading fails', async () => {
    respond(chartOf(['50.00']))
    const { queryClient } = renderWithQueryClient(<CashAtBankTab />)
    await screen.findByRole('img', { name: 'Jan 2024: +$50.00' })

    vi.mocked(apiRequest).mockRejectedValue(new TypeError('Failed to fetch'))
    await act(() => queryClient.refetchQueries())

    expect(await screen.findByRole('alert')).toHaveTextContent('Unable to load the dashboard.')
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument()
    expect(screen.queryByRole('img', { name: /2024:/ })).not.toBeInTheDocument()
  })

  it('shows the cash at bank for the last completed month and the one before', async () => {
    const chart = chartOf(['50.00', '-30.00'])
    chart.months[0]!.total = '150.00'
    chart.months[1]!.total = '120.00'
    respond(chart)
    renderWithQueryClient(<CashAtBankTab />)

    await screen.findByRole('img', { name: 'Jan 2024: +$50.00' })
    expect(screen.getByTestId('last-month-total'))
      .toHaveTextContent('Latest Month$120.00Feb 2024ChangeDecrease −$30.00vs Jan 2024')
    expect(screen.getByTestId('prior-month-total'))
      .toHaveTextContent('Prior Month$150.00Jan 2024ChangeIncrease +$50.00vs Dec 2023')
  })

  it('works out the earlier month from the change when the chart has one month', async () => {
    respond(chartOf(['200.00']))
    renderWithQueryClient(<CashAtBankTab />)

    await screen.findByRole('img', { name: 'Jan 2024: +$200.00' })
    expect(screen.getByTestId('prior-month-total')).toHaveTextContent('Prior Month-$50.00Dec 2023')
  })

  it('says there are no accounts', async () => {
    respond(chartOf([]), [])
    renderWithQueryClient(<CashAtBankTab />)

    expect(await screen.findAllByText('There are no accounts to chart yet.')).toHaveLength(2)
    expect(cardTitles()).toEqual(['Cash at Bank', 'Cash at Bank Delta'])
  })

  it('says there are not yet two month ends of data', async () => {
    respond(chartOf([]))
    renderWithQueryClient(<CashAtBankTab />)

    expect(await screen.findAllByText('The chart appears once there are two month ends of data.'))
      .toHaveLength(2)
    expect(cardTitles()).toEqual(['Cash at Bank', 'Cash at Bank Delta'])
  })

  it('shows an error when there are no months and the accounts cannot load', async () => {
    vi.mocked(apiRequest).mockImplementation((path: string) =>
      path === '/api/accounts'
        ? Promise.reject(new TypeError('Failed to fetch'))
        : Promise.resolve(chartOf([]) as never))
    renderWithQueryClient(<CashAtBankTab />)

    expect(await screen.findByRole('alert')).toHaveTextContent('Unable to load the dashboard.')
  })

  it('puts the line card, with the totals boxes, above the delta card', async () => {
    respond(chartOf(['50.00']))
    renderWithQueryClient(<CashAtBankTab />)

    await screen.findByRole('img', { name: 'Jan 2024: +$50.00' })
    const line = card('Cash at Bank')
    expect(line.getByRole('img', { name: 'Jan 2024: $150.00' })).toBeInTheDocument()
    expect(line.getByTestId('last-month-total')).toBeInTheDocument()
    expect(card('Cash at Bank Delta').queryByTestId('last-month-total')).not.toBeInTheDocument()
    expect(cardTitles()).toEqual(['Cash at Bank', 'Cash at Bank Delta'])
  })

  it('shows under each title the last day of the card\'s latest month', async () => {
    respond(chartOf(['50.00', '-30.00']))
    renderWithQueryClient(<CashAtBankTab />)

    await screen.findByRole('img', { name: 'Jan 2024: +$50.00' })
    expect(subtitles()).toEqual(['As of 29 Feb 2024', 'As of 29 Feb 2024'])
  })

  it('shows no subtitle on cards without month-end data', async () => {
    respond(chartOf([]), [])
    renderWithQueryClient(<CashAtBankTab />)

    await screen.findAllByText('There are no accounts to chart yet.')
    expect(screen.queryByText(/As of/)).not.toBeInTheDocument()
  })

  it('shows no Net Position or asset cards, and asks only for the cash figures', async () => {
    respond(chartOf(['50.00']))
    renderWithQueryClient(<CashAtBankTab />)

    await screen.findByRole('img', { name: 'Jan 2024: +$50.00' })
    expect(screen.queryByRole('heading', { level: 2, name: /Net Position/ })).not.toBeInTheDocument()
    expect(screen.queryByTestId('asset-cash-invested')).not.toBeInTheDocument()
    expect(requestedPaths()).toEqual([expect.stringContaining('/api/dashboard/cash-at-bank-delta')])
  })

  it('shows the cash cards while the properties figures cannot load', async () => {
    vi.mocked(apiRequest).mockImplementation((path: string) =>
      path.includes('/properties')
        ? Promise.reject(new TypeError('Failed to fetch'))
        : Promise.resolve(chartOf(['50.00']) as never))
    renderWithQueryClient(<CashAtBankTab />)

    expect(await screen.findByRole('img', { name: 'Jan 2024: +$50.00' })).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('shares plot height between its two plots, with the lower floor', async () => {
    respond(chartOf(['50.00']))
    renderWithQueryClient(<CashAtBankTab />)

    await screen.findByRole('img', { name: 'Jan 2024: +$50.00' })
    const last = vi.mocked(usePlotHeight).mock.calls.at(-1)!
    expect(last[1]).toBe(2)
    expect(last[2]).toBe(CASH_PLOT_MIN_HEIGHT)
  })
})
