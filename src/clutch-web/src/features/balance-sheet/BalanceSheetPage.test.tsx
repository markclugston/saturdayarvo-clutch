import { act, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { apiRequest } from '@/lib/api/client'
import { renderWithQueryClient } from '@/test/renderWithQueryClient'
import { BalanceSheetPage } from './BalanceSheetPage'
import { CARD_ID, emptySheet, PROPERTY_ID, sampleBalanceSheet, sampleSheet, SUPER_ID, trendOf } from './testSupport'

const GOLD_ID = '00000000-0000-4000-8000-000000000031'

vi.mock('@/lib/api/client', async (importActual) => ({
  ...await importActual<typeof import('@/lib/api/client')>(),
  apiRequest: vi.fn(),
}))

describe('BalanceSheetPage', () => {
  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('shows progress at once and asks with the local date', () => {
    vi.mocked(apiRequest).mockReturnValue(new Promise(() => {}))
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date(2026, 0, 5, 0, 30))
    try {
      renderWithQueryClient(<BalanceSheetPage onOpenAccount={vi.fn()} onOpenAsset={vi.fn()} />)
    } finally {
      vi.useRealTimers()
    }

    expect(screen.queryByRole('heading', { level: 1 })).not.toBeInTheDocument()
    expect(screen.getByRole('region', { name: 'Balance Sheet' })).toBeInTheDocument()
    expect(screen.getByRole('status')).toHaveTextContent('Loading Balance Sheet…')
    expect(vi.mocked(apiRequest).mock.calls[0]?.[0]).toBe('/api/balance-sheet?asOf=2026-01-05')
  })

  it('shows the title, the last day of the latest month and the Assets and Liabilities cards', async () => {
    vi.mocked(apiRequest).mockResolvedValue(sampleBalanceSheet() as never)
    renderWithQueryClient(<BalanceSheetPage onOpenAccount={vi.fn()} onOpenAsset={vi.fn()} />)

    expect(await screen.findAllByText('As of 30 Nov 2026')).toHaveLength(3)
    for (const box of ['net-total-assets', 'net-total-liabilities', 'net-position']) {
      expect(within(screen.getByTestId(box)).getByText('As of 30 Nov 2026')).toBeInTheDocument()
    }
    expect(screen.getByTestId('balance-sheet-page')).toBeInTheDocument()
    const assets = within(screen.getByTestId('balance-assets'))
    expect(assets.getByText('Property')).toBeInTheDocument()
    expect(assets.getByText('$2,574,842.80')).toBeInTheDocument()
    expect(assets.getByText('$654,280.55')).toBeInTheDocument()
    const liabilities = within(screen.getByTestId('balance-liabilities'))
    expect(liabilities.getByText('Home Loan Offset')).toBeInTheDocument()
    expect(liabilities.getByText('$872,416.32')).toBeInTheDocument()
  })

  it('shows the Total of each card as the matching box', async () => {
    vi.mocked(apiRequest).mockResolvedValue(sampleBalanceSheet() as never)
    renderWithQueryClient(<BalanceSheetPage onOpenAccount={vi.fn()} onOpenAsset={vi.fn()} />)

    await screen.findAllByText('As of 30 Nov 2026')
    expect(within(screen.getByTestId('balance-assets')).getByText('$3,774,354.94')).toBeInTheDocument()
    expect(within(screen.getByTestId('balance-liabilities')).getByText('$1,257,499.19')).toBeInTheDocument()
  })

  it('shows the three boxes with their change against the prior month', async () => {
    vi.mocked(apiRequest).mockResolvedValue(sampleBalanceSheet() as never)
    renderWithQueryClient(<BalanceSheetPage onOpenAccount={vi.fn()} onOpenAsset={vi.fn()} />)

    await screen.findAllByText('As of 30 Nov 2026')
    const assets = within(screen.getByTestId('net-total-assets'))
    expect(assets.getByText('$3,774,354.94')).toBeInTheDocument()
    expect(within(screen.getByTestId('net-total-assets')).getByTestId('month-change'))
      .toHaveTextContent('−0.1% vs Oct 2026')
    expect(within(screen.getByTestId('net-total-liabilities')).getByText('$1,257,499.19')).toBeInTheDocument()
    expect(within(screen.getByTestId('net-position')).getByText('$2,516,855.75')).toBeInTheDocument()
  })

  it('shows the boxes with no change when there is no prior month', async () => {
    vi.mocked(apiRequest).mockResolvedValue(sampleBalanceSheet([{ ...sampleSheet, prior: null }]) as never)
    renderWithQueryClient(<BalanceSheetPage onOpenAccount={vi.fn()} onOpenAsset={vi.fn()} />)

    await screen.findAllByText('As of 30 Nov 2026')
    expect(screen.getByTestId('net-position')).toHaveTextContent('$2,516,855.75')
    expect(screen.queryByTestId('month-change')).not.toBeInTheDocument()
  })

  it('shows the boxes above the cards, each equal to the Total in its card', async () => {
    vi.mocked(apiRequest).mockResolvedValue(sampleBalanceSheet() as never)
    renderWithQueryClient(<BalanceSheetPage onOpenAccount={vi.fn()} onOpenAsset={vi.fn()} />)

    await screen.findAllByText('As of 30 Nov 2026')
    const boxes = screen.getByTestId('net-total-assets')
    const cards = screen.getByTestId('balance-assets')
    expect(boxes.compareDocumentPosition(cards) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
    const total = (card: HTMLElement) => within(card).getByText(/^\$[\d,]+\.\d\d$/, { selector: 'span.font-semibold' }).textContent
    expect(within(boxes).getByText(total(cards)!)).toBeInTheDocument()
    expect(within(screen.getByTestId('net-total-liabilities')).getByText(total(screen.getByTestId('balance-liabilities'))!))
      .toBeInTheDocument()
  })

  it('shows empty cards with $0.00 Totals and no error when there is no data', async () => {
    vi.mocked(apiRequest).mockResolvedValue(sampleBalanceSheet([emptySheet]) as never)
    renderWithQueryClient(<BalanceSheetPage onOpenAccount={vi.fn()} onOpenAsset={vi.fn()} />)

    expect(await screen.findByText('Add an account or an asset to see it here.')).toBeInTheDocument()
    expect(screen.getByText('There are no liabilities at this month end.')).toBeInTheDocument()
    expect(within(screen.getByTestId('balance-assets')).getByText('$0.00')).toBeInTheDocument()
    expect(within(screen.getByTestId('balance-liabilities')).getByText('$0.00')).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('shows one section per currency, headed by its code, only when there is more than one', async () => {
    const yen = { ...sampleSheet, currencyCode: 'JPY', assets: [{ kind: 'asset' as const, id: GOLD_ID, name: 'Gold', amount: '5000' }],
      liabilities: [], latest: { ...sampleSheet.latest, totalAssets: '5000', totalLiabilities: '0', netPosition: '5000' },
      prior: null, trend: trendOf(Array.from({ length: 13 }, () => '5000')) }
    vi.mocked(apiRequest).mockResolvedValue(sampleBalanceSheet([sampleSheet, yen]) as never)
    renderWithQueryClient(<BalanceSheetPage onOpenAccount={vi.fn()} onOpenAsset={vi.fn()} />)

    expect(await screen.findByRole('heading', { level: 2, name: 'AUD' })).toBeInTheDocument()
    expect(screen.getByRole('heading', { level: 2, name: 'JPY' })).toBeInTheDocument()
    expect(screen.getAllByTestId('balance-assets')).toHaveLength(2)
  })

  it('opens an asset from the Assets card and an account from the Liabilities card, by id', async () => {
    vi.mocked(apiRequest).mockResolvedValue(sampleBalanceSheet() as never)
    const onOpenAsset = vi.fn()
    const onOpenAccount = vi.fn()
    renderWithQueryClient(<BalanceSheetPage onOpenAccount={onOpenAccount} onOpenAsset={onOpenAsset} />)
    await screen.findAllByText('As of 30 Nov 2026')

    await userEvent.click(within(screen.getByTestId('balance-assets')).getByRole('button', { name: 'Superannuation' }))
    await userEvent.click(within(screen.getByTestId('balance-liabilities')).getByRole('button', { name: 'Credit Card' }))
    await userEvent.click(within(screen.getByTestId('balance-assets')).getByText('Property'))

    expect(onOpenAsset.mock.calls).toEqual([[SUPER_ID], [PROPERTY_ID]])
    expect(onOpenAccount.mock.calls).toEqual([[CARD_ID]])
  })

  it('opens the lines of every currency, and gives Savings no button', async () => {
    const yen = { ...sampleSheet, currencyCode: 'JPY', assets: [{ kind: 'asset' as const, id: GOLD_ID, name: 'Gold', amount: '5000' }],
      liabilities: [], latest: { ...sampleSheet.latest, totalAssets: '5000', totalLiabilities: '0', netPosition: '5000' },
      prior: null, trend: trendOf(Array.from({ length: 13 }, () => '5000')) }
    vi.mocked(apiRequest).mockResolvedValue(sampleBalanceSheet([sampleSheet, yen]) as never)
    const onOpenAsset = vi.fn()
    renderWithQueryClient(<BalanceSheetPage onOpenAccount={vi.fn()} onOpenAsset={onOpenAsset} />)
    await screen.findByRole('heading', { level: 2, name: 'JPY' })

    await userEvent.click(screen.getByRole('button', { name: 'Gold' }))

    expect(onOpenAsset).toHaveBeenCalledExactlyOnceWith(GOLD_ID)
    expect(screen.queryByRole('button', { name: 'Savings' })).not.toBeInTheDocument()
  })

  it('has no currency heading when there is one sheet', async () => {
    vi.mocked(apiRequest).mockResolvedValue(sampleBalanceSheet() as never)
    renderWithQueryClient(<BalanceSheetPage onOpenAccount={vi.fn()} onOpenAsset={vi.fn()} />)

    await screen.findAllByText('As of 30 Nov 2026')
    expect(screen.queryByRole('heading', { level: 2, name: 'AUD' })).not.toBeInTheDocument()
  })

  it('shows an error with Retry, which loads again', async () => {
    vi.mocked(apiRequest).mockRejectedValueOnce(new TypeError('Failed to fetch'))
      .mockResolvedValue(sampleBalanceSheet() as never)
    renderWithQueryClient(<BalanceSheetPage onOpenAccount={vi.fn()} onOpenAsset={vi.fn()} />)

    expect(await screen.findByRole('alert')).toHaveTextContent('Unable to load the Balance Sheet.')
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findAllByText('As of 30 Nov 2026')).toHaveLength(3)
    for (const box of ['net-total-assets', 'net-total-liabilities', 'net-position']) {
      expect(within(screen.getByTestId(box)).getByText('As of 30 Nov 2026')).toBeInTheDocument()
    }
  })

  it('shows the error rather than an earlier result when reloading fails', async () => {
    vi.mocked(apiRequest).mockResolvedValue(sampleBalanceSheet() as never)
    const { queryClient } = renderWithQueryClient(<BalanceSheetPage onOpenAccount={vi.fn()} onOpenAsset={vi.fn()} />)
    await screen.findAllByText('As of 30 Nov 2026')

    vi.mocked(apiRequest).mockRejectedValue(new TypeError('Failed to fetch'))
    await act(() => queryClient.refetchQueries())

    expect(await screen.findByRole('alert')).toHaveTextContent('Unable to load the Balance Sheet.')
    expect(screen.queryByTestId('balance-assets')).not.toBeInTheDocument()
  })
})
