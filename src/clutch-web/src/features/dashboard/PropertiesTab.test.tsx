import { act, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { apiRequest } from '@/lib/api/client'
import { renderWithQueryClient } from '@/test/renderWithQueryClient'
import { PROPERTIES_PLOT_MIN_HEIGHT } from './chartAxis'
import { PropertiesTab } from './PropertiesTab'
import { assetNetPositionOf, propertiesOf } from './testSupport'
import { usePlotHeight } from './usePlotHeight'

vi.mock('@/lib/api/client', async (importActual) => ({
  ...await importActual<typeof import('@/lib/api/client')>(),
  apiRequest: vi.fn(),
}))

vi.mock('./usePlotHeight', async (importActual) => {
  const actual = await importActual<typeof import('./usePlotHeight')>()
  return { usePlotHeight: vi.fn(actual.usePlotHeight) }
})

const card = (title: string) => within(screen.getByRole('heading', { level: 2, name: title }).closest('section')!)

const cardTitles = () => screen.getAllByRole('heading', { level: 2 }).map((heading) => heading.textContent)

describe('PropertiesTab', () => {
  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('shows progress at once and asks for the properties with the local date', () => {
    vi.mocked(apiRequest).mockReturnValue(new Promise(() => {}))
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date(2026, 0, 5, 0, 30))
    try {
      renderWithQueryClient(<PropertiesTab />)
    } finally {
      vi.useRealTimers()
    }

    expect(screen.getByRole('status')).toHaveTextContent('Loading properties…')
    expect(vi.mocked(apiRequest).mock.calls.map((call) => call[0]))
      .toEqual(['/api/dashboard/properties?asOf=2026-01-05'])
  })

  it('shows an error with Retry, which loads again', async () => {
    vi.mocked(apiRequest).mockRejectedValueOnce(new TypeError('Failed to fetch'))
      .mockResolvedValue(propertiesOf([assetNetPositionOf([['-500.00', '0.00', '500.00']])]) as never)
    renderWithQueryClient(<PropertiesTab />)

    expect(await screen.findByRole('alert')).toHaveTextContent('Unable to load the properties. Please try again.')
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByRole('heading', { level: 2, name: 'Rental Unit' })).toBeInTheDocument()
  })

  it('shows the error rather than an earlier result when reloading fails', async () => {
    vi.mocked(apiRequest).mockResolvedValue(propertiesOf() as never)
    const { queryClient } = renderWithQueryClient(<PropertiesTab />)
    await screen.findByRole('heading', { level: 2, name: 'Gympie Property' })

    vi.mocked(apiRequest).mockRejectedValue(new TypeError('Failed to fetch'))
    await act(() => queryClient.refetchQueries())

    expect(await screen.findByRole('alert')).toHaveTextContent('Unable to load the properties.')
    expect(screen.queryByRole('heading', { level: 2, name: 'Gympie Property' })).not.toBeInTheDocument()
  })

  it('shows an asset card for each asset, in response order', async () => {
    vi.mocked(apiRequest).mockResolvedValue(propertiesOf([
      assetNetPositionOf([['-500.00', '0.00', '500.00']], { name: 'Rental Unit' }),
      assetNetPositionOf([['10.00', '10.00', '0.00']], { name: 'Van', latestValuation: null }),
    ]) as never)
    renderWithQueryClient(<PropertiesTab />)

    await screen.findAllByRole('img', { name: 'Jan 2026: cash invested +$500.00' })
    expect(cardTitles()).toEqual(['Rental Unit', 'Van'])
    expect(card('Rental Unit').getByText('As at 31 Jan 2026')).toBeInTheDocument()
    expect(card('Rental Unit').getByTestId('asset-cash-invested')).toHaveTextContent('$500')
    expect(card('Van').getAllByText('No valuation yet.')).toHaveLength(2)
  })

  it('says there are no properties when no asset qualifies', async () => {
    vi.mocked(apiRequest).mockResolvedValue(propertiesOf([]) as never)
    renderWithQueryClient(<PropertiesTab />)

    expect(await screen.findByText('There are no properties to show yet.')).toBeInTheDocument()
    expect(screen.queryByRole('heading', { level: 2 })).not.toBeInTheDocument()
  })

  it('shows an empty asset chart with its figures', async () => {
    vi.mocked(apiRequest).mockResolvedValue(propertiesOf([assetNetPositionOf([])]) as never)
    renderWithQueryClient(<PropertiesTab />)

    expect(await screen.findByText("No transactions match this asset's income or expense accounts yet.")).toBeInTheDocument()
    expect(screen.getByTestId('asset-better-off')).toHaveTextContent('+$420,000')
  })

  it('shares plot height only among the asset charts, with the compact floor', async () => {
    vi.mocked(apiRequest).mockResolvedValue(propertiesOf([
      assetNetPositionOf([['-500.00', '0.00', '500.00']], { name: 'A' }),
      assetNetPositionOf([], { name: 'B' }),
    ]) as never)
    renderWithQueryClient(<PropertiesTab />)

    await screen.findByRole('heading', { level: 2, name: 'A' })
    const last = vi.mocked(usePlotHeight).mock.calls.at(-1)!
    expect(last[1]).toBe(1)
    expect(last[2]).toBe(PROPERTIES_PLOT_MIN_HEIGHT)
  })

  it('shows the properties while the cash figures cannot load', async () => {
    vi.mocked(apiRequest).mockImplementation((path: string) =>
      path.includes('/cash-at-bank-delta')
        ? Promise.reject(new TypeError('Failed to fetch'))
        : Promise.resolve(propertiesOf() as never))
    renderWithQueryClient(<PropertiesTab />)

    expect(await screen.findByRole('heading', { level: 2, name: 'Gympie Property' })).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(vi.mocked(apiRequest).mock.calls.map((call) => call[0]))
      .toEqual([expect.stringContaining('/api/dashboard/properties')])
  })
})
