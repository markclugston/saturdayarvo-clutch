import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render as renderComponent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ToastProvider } from '@/components/ui/toast'
import { ApiError } from '@/lib/api/client'
import { formatCurrencyAmount } from '@/lib/formatCurrencyAmount'
import { deleteAvailableBalance, listAvailableBalances } from './api'
import { AvailableBalancesList } from './AvailableBalancesList'

vi.mock('./api', () => ({ deleteAvailableBalance: vi.fn(), listAvailableBalances: vi.fn() }))
// What the hook does with the elements is covered by its own tests.
const pinned = vi.hoisted(() => ({ trackRef: vi.fn(), listRef: vi.fn(), spacerRef: vi.fn() }))
vi.mock('@/lib/usePinnedList', () => ({ usePinnedList: () => pinned }))

const balances = [
  { id: '550e8400-e29b-41d4-a716-446655440001', balanceDate: '2026-02-01', amount: '-12.50' },
  { id: '550e8400-e29b-41d4-a716-446655440002', balanceDate: '2026-01-01', amount: '1234567.00' },
]

const render = () => {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  })
  return renderComponent(
    <QueryClientProvider client={queryClient}>
      <ToastProvider>
        <AvailableBalancesList accountId="account-id" currencyCode="AUD" />
      </ToastProvider>
    </QueryClientProvider>,
  )
}

const formatLocalDate = (date: string) =>
  new Intl.DateTimeFormat(undefined, { dateStyle: 'medium' }).format(new Date(`${date}T00:00:00`))

describe('AvailableBalancesList', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    vi.mocked(listAvailableBalances).mockResolvedValue(balances)
  })

  it('is a titled, captioned list with Date and a right-aligned Available Balance', async () => {
    render()

    const table = await screen.findByRole('table', { name: 'Available balances for this account' })
    expect(screen.getByRole('heading', { level: 2, name: 'Available Balances' })).toBeInTheDocument()
    // The card is named by its title; the rows sit in a focusable region inside it.
    const [card, rows] = screen.getAllByRole('region', { name: 'Available Balances' })
    expect(card).toContainElement(rows!)
    expect(rows).toHaveAttribute('tabindex', '0')
    const headers = within(table).getAllByRole('columnheader')
    expect(headers.map((header) => header.textContent)).toEqual(['Date', 'Available Balance', 'Actions'])
    expect(headers[1]).toHaveClass('text-right')
    expect(within(headers[2]!).getByText('Actions')).toHaveClass('sr-only')
    expect(pinned.listRef).toHaveBeenCalled()
  })

  const deleteName = (date: string) => `Delete available balance ${formatLocalDate(date)}`
  const dialog = () => screen.getByRole('alertdialog')
  const inDialog = (name: string) => within(dialog()).getByRole('button', { name })

  async function openDelete(date = '2026-02-01') {
    const user = userEvent.setup()
    render()
    await user.click(await screen.findByRole('button', { name: deleteName(date) }))
    return user
  }

  it('gives each row one delete button, an icon in the danger colour', async () => {
    render()

    await screen.findByRole('table')
    for (const balance of balances) {
      const button = screen.getByRole('button', { name: deleteName(balance.balanceDate) })
      expect(button.querySelector('svg')).toHaveClass('lucide-trash-2', 'text-danger')
    }
    expect(screen.getAllByRole('button')).toHaveLength(balances.length)
  })

  it('confirms before deleting, naming the date and amount, with Cancel focused', async () => {
    await openDelete()

    expect(within(dialog()).getByRole('heading', { name: 'Delete Available Balance' })).toBeInTheDocument()
    expect(dialog()).toHaveTextContent(formatLocalDate('2026-02-01'))
    expect(dialog()).toHaveTextContent(formatCurrencyAmount('-12.50', 'AUD'))
    expect(dialog()).toHaveTextContent('cannot be undone')
    await waitFor(() => expect(inDialog('Cancel')).toHaveFocus())
    expect(deleteAvailableBalance).not.toHaveBeenCalled()
  })

  it('keeps the entry when cancelled', async () => {
    const user = await openDelete()

    await user.click(inDialog('Cancel'))

    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument()
    expect(deleteAvailableBalance).not.toHaveBeenCalled()
    expect(screen.getByRole('button', { name: deleteName('2026-02-01') })).toBeInTheDocument()
  })

  it('shows pending at once with both buttons disabled', async () => {
    vi.mocked(deleteAvailableBalance).mockReturnValue(new Promise(() => {}))
    const user = await openDelete()

    await user.click(inDialog('Delete'))

    expect(inDialog('Deleting…')).toBeDisabled()
    expect(inDialog('Cancel')).toBeDisabled()
  })

  it('removes the entry, closes and shows a toast naming it', async () => {
    vi.mocked(deleteAvailableBalance).mockResolvedValue(undefined)
    vi.mocked(listAvailableBalances).mockReset()
      .mockResolvedValueOnce(balances)
      .mockResolvedValue([balances[1]!])
    const user = await openDelete()

    await user.click(inDialog('Delete'))

    expect(await screen.findByText(`Available balance for ${formatLocalDate('2026-02-01')} deleted`))
      .toBeInTheDocument()
    expect(deleteAvailableBalance).toHaveBeenCalledWith('account-id', balances[0]!.id)
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: deleteName('2026-02-01') })).not.toBeInTheDocument()
  })

  it('still confirms the delete that empties the list', async () => {
    vi.mocked(deleteAvailableBalance).mockResolvedValue(undefined)
    vi.mocked(listAvailableBalances).mockReset()
      .mockResolvedValueOnce([balances[0]!])
      .mockResolvedValue([])
    const user = await openDelete()

    await user.click(inDialog('Delete'))

    expect(await screen.findByText(`Available balance for ${formatLocalDate('2026-02-01')} deleted`))
      .toBeInTheDocument()
    expect(screen.getByText('Save an available balance to see it here.')).toBeInTheDocument()
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument()
  })

  it('says an entry deleted elsewhere is gone, offers Close and refreshes the list', async () => {
    vi.mocked(deleteAvailableBalance).mockRejectedValue(new ApiError(404, {}))
    vi.mocked(listAvailableBalances).mockReset()
      .mockResolvedValueOnce([balances[0]!])
      .mockResolvedValue([])
    const user = await openDelete()

    await user.click(inDialog('Delete'))

    expect(await within(dialog()).findByRole('alert'))
      .toHaveTextContent('This available balance no longer exists.')
    expect(within(dialog()).queryByRole('button', { name: 'Delete' })).not.toBeInTheDocument()
    // The dialog outlives the list that the refresh empties.
    await waitFor(() => expect(listAvailableBalances).toHaveBeenCalledTimes(2))
    await user.click(inDialog('Close'))
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument()
    expect(screen.getByText('Save an available balance to see it here.')).toBeInTheDocument()
  })

  it('stays open and explains any other failure', async () => {
    vi.mocked(deleteAvailableBalance).mockRejectedValue(new Error('offline'))
    const user = await openDelete()

    await user.click(inDialog('Delete'))

    expect(await within(dialog()).findByRole('alert'))
      .toHaveTextContent('The available balance could not be deleted. Please try again.')
    await waitFor(() => expect(inDialog('Delete')).toBeEnabled())
  })

  it('shows each date and amount, newest first, in the account currency', async () => {
    render()

    await screen.findByRole('table')
    const rows = screen.getAllByRole('row').slice(1)
    expect(rows).toHaveLength(2)
    balances.forEach((balance, index) => {
      const cells = within(rows[index]!).getAllByRole('cell')
      expect(cells[0]).toHaveTextContent(formatLocalDate(balance.balanceDate))
      expect(cells[0]).toHaveClass('whitespace-nowrap')
      expect(cells[1]).toHaveTextContent(formatCurrencyAmount(balance.amount, 'AUD'))
      expect(cells[1]).toHaveClass('text-right', 'tabular-nums', 'whitespace-nowrap')
    })
    expect(listAvailableBalances).toHaveBeenCalledWith('account-id')
  })

  it('shows a loading state at once while the list loads', () => {
    vi.mocked(listAvailableBalances).mockReturnValue(new Promise(() => {}))

    render()

    const status = screen.getByRole('status')
    expect(status).toHaveTextContent('Loading available balances…')
    expect(status).toHaveAttribute('aria-busy', 'true')
  })

  it('offers a retry when loading fails, then shows the empty state with no table', async () => {
    const user = userEvent.setup()
    vi.mocked(listAvailableBalances)
      .mockRejectedValueOnce(new Error('offline'))
      .mockResolvedValue([])

    render()

    expect(await screen.findByRole('alert'))
      .toHaveTextContent('We couldn’t load the available balances. Please try again.')
    await user.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByText('Save an available balance to see it here.'))
      .toHaveClass('text-fg-secondary')
    expect(screen.getByRole('heading', { name: 'Available Balances' })).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })
})
