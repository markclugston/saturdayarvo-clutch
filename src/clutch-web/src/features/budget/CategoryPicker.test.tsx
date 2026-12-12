import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ToastProvider } from '@/components/ui/toast'
import { ApiError, apiRequest } from '@/lib/api/client'
import type { BudgetTransaction } from '@/lib/api/schemas'
import { renderWithQueryClient } from '@/test/renderWithQueryClient'
import { CategoryPicker } from './CategoryPicker'
import { sampleSummary, sampleTransactions, transaction } from './testSupport'

vi.mock('@/lib/api/client', async (importActual) => ({
  ...await importActual<typeof import('@/lib/api/client')>(),
  apiRequest: vi.fn(),
}))

const one = [transaction('t1', 'WOOLWORTHS 1234', '56.40', 'groceries')]

function renderPicker(transactions: BudgetTransaction[] = one) {
  const onDone = vi.fn()
  renderWithQueryClient(
    <ToastProvider>
      <CategoryPicker month="2026-11" onDone={onDone} summary={sampleSummary} transactions={transactions} />
    </ToastProvider>,
  )
  return onDone
}

const optionNames = () => screen.getAllByRole('option').map((option) => option.textContent)
const filterBox = () => screen.getByRole('combobox', { name: 'Filter Categories' })

describe('CategoryPicker', () => {
  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('lists Unallocated first, then every category in tree order, indented by depth', () => {
    renderPicker()

    expect(optionNames()).toEqual(['Unallocated', 'Food', 'Groceries', 'Produce', 'Home'])
    expect(screen.getByRole('option', { name: 'Produce' }).style.paddingLeft).toBe('3.25rem')
  })

  it('marks the category the transactions share, and none when they differ', () => {
    renderPicker()
    expect(screen.getByRole('option', { name: 'Groceries' })).toHaveAttribute('aria-selected', 'true')
    expect(screen.getByRole('option', { name: 'Food' })).toHaveAttribute('aria-selected', 'false')
  })

  it('marks none as selected for transactions in different categories', () => {
    renderPicker(sampleTransactions)

    expect(screen.getAllByRole('option').every((option) => option.getAttribute('aria-selected') === 'false')).toBe(true)
  })

  it('filters by name', async () => {
    renderPicker()

    await userEvent.type(filterBox(), 'prod')
    expect(optionNames()).toEqual(['Produce'])
    await userEvent.type(filterBox(), 'zzz')

    expect(screen.getByText('No categories match.')).toBeInTheDocument()
  })

  it('moves with the arrow keys and applies with Enter', async () => {
    vi.mocked(apiRequest).mockResolvedValue({ changed: 1, unchanged: 0 } as never)
    const onDone = renderPicker()

    await userEvent.type(filterBox(), '{ArrowDown}{ArrowDown}{ArrowUp}{Enter}')

    expect(apiRequest).toHaveBeenCalledWith(
      '/api/budget-review/allocations',
      expect.anything(),
      { method: 'PUT', body: JSON.stringify({ transactionIds: ['t1'], categoryId: 'food' }) },
    )
    await vi.waitFor(() => expect(onDone).toHaveBeenCalled())
  })

  it('scrolls the highlighted category into view as the arrow keys move', async () => {
    const scrolled: (string | null)[] = []
    Element.prototype.scrollIntoView = function scrollIntoView() {
      scrolled.push(this.textContent)
    }
    renderPicker()

    await userEvent.type(filterBox(), '{ArrowDown}{ArrowDown}{ArrowUp}')

    expect(scrolled).toEqual(['Food', 'Groceries', 'Food'])
  })

  it('stays open and names each transaction that could not be moved', async () => {
    vi.mocked(apiRequest).mockRejectedValue(new ApiError(404, {
      errors: { transactionIds: ['Transaction t1 does not exist or is not available to this user.'] },
    }))
    const onDone = renderPicker()

    await userEvent.click(screen.getByRole('option', { name: 'Home' }))

    expect(await screen.findByText('No transactions were moved. These could not be found: WOOLWORTHS 1234.'))
      .toBeInTheDocument()
    expect(onDone).not.toHaveBeenCalled()
  })

  it('shows progress while moving', async () => {
    vi.mocked(apiRequest).mockReturnValue(new Promise(() => {}) as never)
    renderPicker()

    await userEvent.click(screen.getByRole('option', { name: 'Home' }))

    expect(screen.getByRole('status')).toHaveTextContent('Moving transactions…')
    expect(screen.getByRole('option', { name: 'Home' })).toHaveAttribute('aria-disabled', 'true')
  })
})
