import { act, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { apiRequest } from '@/lib/api/client'
import { renderWithQueryClient } from '@/test/renderWithQueryClient'
import { signedAmount } from './chartAxis'
import { DashboardPage } from './DashboardPage'
import { assetNetPositionOf, chartOf, netPositions } from './testSupport'

vi.mock('@/lib/api/client', async (importActual) => ({
  ...await importActual<typeof import('@/lib/api/client')>(),
  apiRequest: vi.fn(),
}))

function respond(charts: unknown[], positions: unknown[] = [], assetNetPositions: unknown[] = []) {
  vi.mocked(apiRequest).mockResolvedValue({ charts, netPositions: positions, assetNetPositions } as never)
}

const card = (title: string) => within(screen.getByRole('heading', { level: 2, name: title }).closest('section')!)

const cardTitles = () => screen.getAllByRole('heading', { level: 2 }).map((heading) => heading.textContent)

/** The "As of" line under each card title (051), or undefined where there is none. */
const subtitles = () => screen.getAllByRole('heading', { level: 2 })
  .map((heading) => heading.nextElementSibling?.tagName === 'P' ? heading.nextElementSibling.textContent : undefined)

describe('DashboardPage', () => {
  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('shows progress at once and asks with the local date', () => {
    vi.mocked(apiRequest).mockReturnValue(new Promise(() => {}))
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date(2026, 0, 5, 0, 30))
    try {
      renderWithQueryClient(<DashboardPage />)
    } finally {
      vi.useRealTimers()
    }

    expect(screen.getByRole('heading', { level: 1, name: 'Dashboard' })).toBeInTheDocument()
    expect(screen.getByRole('status')).toHaveTextContent('Loading dashboard…')
    expect(vi.mocked(apiRequest).mock.calls[0]?.[0])
      .toBe('/api/dashboard/cash-at-bank-delta?asOf=2026-01-05')
  })

  it('shows an error with Retry, which loads again', async () => {
    vi.mocked(apiRequest).mockRejectedValueOnce(new TypeError('Failed to fetch'))
      .mockResolvedValue({ charts: [chartOf(['50.00'])], netPositions: [], assetNetPositions: [] } as never)
    renderWithQueryClient(<DashboardPage />)

    expect(await screen.findByRole('alert')).toHaveTextContent('Unable to load the dashboard.')
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByRole('img', { name: 'Jan 2024: +$50.00' })).toBeInTheDocument()
  })

  it('shows the error rather than an earlier result when reloading fails', async () => {
    respond([chartOf(['50.00'])])
    const { queryClient } = renderWithQueryClient(<DashboardPage />)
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
    respond([chart])
    renderWithQueryClient(<DashboardPage />)

    await screen.findByRole('img', { name: 'Jan 2024: +$50.00' })
    expect(screen.getByTestId('last-month-total'))
      .toHaveTextContent('Latest Month$120.00Feb 2024ChangeDecrease −$30.00vs Jan 2024')
    expect(screen.getByTestId('prior-month-total'))
      .toHaveTextContent('Prior Month$150.00Jan 2024ChangeIncrease +$50.00vs Dec 2023')
  })

  it('shows each currency\'s change badges in its own currency', async () => {
    respond([chartOf(['50.00']), chartOf(['-30.00'], 'USD')])
    renderWithQueryClient(<DashboardPage />)

    await screen.findByRole('img', { name: 'Jan 2024: +$50.00' })
    expect(card('Cash at Bank (AUD)').getByTestId('month-change'))
      .toHaveTextContent('Increase +$50.00')
    expect(card('Cash at Bank (USD)').getByTestId('month-change'))
      .toHaveTextContent(`Decrease ${signedAmount('-30.00', 'USD')}`)
  })

  it('works out the earlier month from the change when the chart has one month', async () => {
    respond([chartOf(['200.00'])])
    renderWithQueryClient(<DashboardPage />)

    await screen.findByRole('img', { name: 'Jan 2024: +$200.00' })
    expect(screen.getByTestId('prior-month-total')).toHaveTextContent('Prior Month-$50.00Dec 2023')
  })

  it('says there are no accounts', async () => {
    respond([])
    renderWithQueryClient(<DashboardPage />)

    expect(await screen.findAllByText('There are no accounts to chart yet.')).toHaveLength(2)
    expect(cardTitles()).toEqual(['Net Position', 'Cash at Bank', 'Cash at Bank Delta'])
  })

  it('says there are not yet two month ends of data', async () => {
    respond([chartOf([])])
    renderWithQueryClient(<DashboardPage />)

    expect(await screen.findAllByText('The chart appears once there are two month ends of data.'))
      .toHaveLength(2)
    expect(cardTitles()).toEqual(['Net Position', 'Cash at Bank', 'Cash at Bank Delta'])
  })

  it('titles a single chart without a currency code', async () => {
    respond([chartOf(['50.00'])])
    renderWithQueryClient(<DashboardPage />)

    await screen.findByRole('img', { name: 'Jan 2024: +$50.00' })
    expect(cardTitles()).toEqual(['Net Position', 'Cash at Bank', 'Cash at Bank Delta'])
  })

  it('puts the line card, with the totals boxes, above the delta card', async () => {
    respond([chartOf(['50.00'])])
    renderWithQueryClient(<DashboardPage />)

    await screen.findByRole('img', { name: 'Jan 2024: +$50.00' })
    const line = card('Cash at Bank')
    expect(line.getByRole('img', { name: 'Jan 2024: $150.00' })).toBeInTheDocument()
    expect(line.getByTestId('last-month-total')).toBeInTheDocument()
    expect(card('Cash at Bank Delta').queryByTestId('last-month-total')).not.toBeInTheDocument()
    expect(cardTitles()).toEqual(['Net Position', 'Cash at Bank', 'Cash at Bank Delta'])
  })

  it('gives each currency its own delta and line cards named by code', async () => {
    respond([chartOf(['50.00']), chartOf([], 'JPY')])
    renderWithQueryClient(<DashboardPage />)

    await screen.findByRole('img', { name: 'Jan 2024: +$50.00' })
    expect(cardTitles()).toEqual([
      'Net Position (AUD)', 'Cash at Bank (AUD)', 'Cash at Bank Delta (AUD)',
      'Net Position (JPY)', 'Cash at Bank (JPY)', 'Cash at Bank Delta (JPY)',
    ])
    expect(card('Cash at Bank (AUD)').getByRole('img', { name: 'Jan 2024: $150.00' }))
      .toBeInTheDocument()
    expect(card('Cash at Bank (JPY)')
      .getByText('The chart appears once there are two month ends of data.')).toBeInTheDocument()
  })

  it('puts the Net Position card first, with its totals', async () => {
    respond([chartOf(['50.00'])], [netPositions.rise])
    renderWithQueryClient(<DashboardPage />)

    await screen.findByRole('img', { name: 'Jan 2024: +$50.00' })
    expect(cardTitles()).toEqual(['Net Position', 'Cash at Bank', 'Cash at Bank Delta'])
    expect(card('Net Position').getByText('As of 30 Nov 2026')).toBeInTheDocument()
    expect(card('Net Position').queryByText('Nov 2026')).not.toBeInTheDocument()
    expect(card('Net Position').getByTestId('net-total-assets')).toHaveTextContent('$842,317.56')
  })

  it('gives a currency with assets only a Net Position card, in currency order', async () => {
    respond([chartOf(['50.00'], 'USD')], [netPositions.rise, { ...netPositions.noPrior, currencyCode: 'USD' }])
    renderWithQueryClient(<DashboardPage />)

    await screen.findByRole('img', { name: /Jan 2024: \+/ })
    expect(cardTitles()).toEqual([
      'Net Position (AUD)',
      'Net Position (USD)', 'Cash at Bank', 'Cash at Bank Delta',
    ])
  })

  it('shows only the Net Position card when there are assets and no accounts', async () => {
    respond([], [netPositions.rise])
    renderWithQueryClient(<DashboardPage />)

    await screen.findByTestId('net-total-assets')
    expect(cardTitles()).toEqual(['Net Position'])
  })

  it('shows under each title the last day of the card\'s latest month', async () => {
    respond([chartOf(['50.00', '-30.00'])], [netPositions.rise])
    renderWithQueryClient(<DashboardPage />)

    await screen.findByRole('img', { name: 'Jan 2024: +$50.00' })
    expect(subtitles()).toEqual(['As of 30 Nov 2026', 'As of 29 Feb 2024', 'As of 29 Feb 2024'])
  })

  it('dates each currency\'s cards from its own data', async () => {
    respond([chartOf(['50.00']), chartOf(['1.00', '2.00', '3.00'], 'USD')])
    renderWithQueryClient(<DashboardPage />)

    await screen.findByRole('img', { name: 'Jan 2024: +$50.00' })
    expect(cardTitles()).toEqual([
      'Net Position (AUD)', 'Cash at Bank (AUD)', 'Cash at Bank Delta (AUD)',
      'Net Position (USD)', 'Cash at Bank (USD)', 'Cash at Bank Delta (USD)',
    ])
    expect(subtitles()).toEqual([
      undefined, 'As of 31 Jan 2024', 'As of 31 Jan 2024',
      undefined, 'As of 31 Mar 2024', 'As of 31 Mar 2024',
    ])
  })

  it('shows no subtitle on cards without month-end data', async () => {
    respond([])
    renderWithQueryClient(<DashboardPage />)

    await screen.findAllByText('There are no accounts to chart yet.')
    expect(screen.queryByText(/As of/)).not.toBeInTheDocument()
  })

  it('says there is no month-end data in the Net Position card', async () => {
    respond([])
    renderWithQueryClient(<DashboardPage />)

    expect(await screen.findByText('There is no month-end data yet.')).toBeInTheDocument()
  })

  it('shows an asset card for each asset after the existing cards, in response order', async () => {
    const positions = [
      assetNetPositionOf([['-500.00', '0.00', '500.00']], { name: 'Rental Unit' }),
      assetNetPositionOf([['10.00', '10.00', '0.00']], { name: 'Van', latestValuation: null }),
    ]
    respond([chartOf(['50.00'])], [netPositions.rise], positions)
    renderWithQueryClient(<DashboardPage />)

    await screen.findAllByRole('img', { name: 'Jan 2026: cash invested +$500.00' })
    expect(cardTitles()).toEqual([
      'Net Position', 'Cash at Bank', 'Cash at Bank Delta',
      'Rental Unit', 'Van',
    ])
    expect(card('Rental Unit').getByText('As at 31 Jan 2026')).toBeInTheDocument()
    expect(card('Rental Unit').getByTestId('asset-cash-invested')).toHaveTextContent('$500')
    expect(card('Rental Unit').getByTestId('asset-badge')).toBeInTheDocument()
    expect(card('Van').getAllByText('No valuation yet.')).toHaveLength(2)
    for (const gone of ['asset-valuation', 'asset-outlay', 'asset-debt', 'asset-net-position']) {
      expect(screen.queryByTestId(gone)).not.toBeInTheDocument()
    }
  })

  it('shows no asset cards when no asset qualifies', async () => {
    respond([chartOf(['50.00'])], [netPositions.rise], [])
    renderWithQueryClient(<DashboardPage />)

    await screen.findByRole('img', { name: 'Jan 2024: +$50.00' })
    expect(screen.queryByTestId('asset-cash-invested')).not.toBeInTheDocument()
  })

  it('shows an empty asset chart with its figures', async () => {
    respond([], [], [assetNetPositionOf([])])
    renderWithQueryClient(<DashboardPage />)

    expect(await screen.findByText("No transactions match this asset's income or expense accounts yet.")).toBeInTheDocument()
    expect(screen.getByTestId('asset-better-off')).toHaveTextContent('+$420,000')
  })
})
