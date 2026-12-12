import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, apiRequest } from '@/lib/api/client'
import { renderWithQueryClient } from '@/test/renderWithQueryClient'
import { CategorySummaryBoxes } from './CategorySummaryBoxes'

vi.mock('@/lib/api/client', async (importActual) => ({
  ...await importActual<typeof import('@/lib/api/client')>(),
  apiRequest: vi.fn(),
}))

function renderBoxes(budget: string | null, total = '125.50', categoryId: string | null = 'groceries', previousTotal?: string) {
  return renderWithQueryClient(
    <CategorySummaryBoxes budget={budget} categoryId={categoryId} previousTotal={previousTotal} total={total} />,
  )
}

describe('CategorySummaryBoxes', () => {
  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('shows spent, budgeted, remaining, variance and the share of budget used', () => {
    renderBoxes('200.00')

    expect(within(screen.getByTestId('budget-total-spend')).getByText('$125.50')).toBeInTheDocument()
    expect(within(screen.getByTestId('budget-budget')).getByText('$200.00')).toBeInTheDocument()
    expect(within(screen.getByTestId('budget-remaining')).getByText('$74.50')).toBeInTheDocument()
    expect(within(screen.getByTestId('budget-variance')).getByText('-$74.50')).toBeInTheDocument()
    expect(within(screen.getByTestId('budget-variance')).getByText('37% under budget')).toBeInTheDocument()
    expect(screen.getByText('63% of budget')).toBeInTheDocument()
    expect(screen.getByRole('progressbar', { name: 'Budget Used' })).toHaveAttribute('aria-valuenow', '63')
  })

  it('says over budget in words, not colour alone, with a full bar', () => {
    renderBoxes('100.00')

    expect(within(screen.getByTestId('budget-remaining')).getByText('-$25.50')).toBeInTheDocument()
    expect(within(screen.getByTestId('budget-variance')).getByText('+$25.50')).toBeInTheDocument()
    expect(within(screen.getByTestId('budget-variance')).getByText('26% over budget')).toBeInTheDocument()
    expect(screen.getByText('126% of budget')).toBeInTheDocument()
    expect(screen.getByRole('progressbar', { name: 'Budget Used' })).toHaveAttribute('aria-valuenow', '100')
  })

  it('shows 0% of budget and a dash for remaining and variance without a budget', () => {
    renderBoxes(null)

    expect(within(screen.getByTestId('budget-budget')).getByText('$0.00')).toBeInTheDocument()
    expect(within(screen.getByTestId('budget-remaining')).getByText('-')).toBeInTheDocument()
    expect(within(screen.getByTestId('budget-variance')).getByText('-')).toBeInTheDocument()
    expect(screen.getByText('0% of budget')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Set Budget' })).toBeInTheDocument()
  })

  it.each([
    ['251.00', '$125.50 less than last month', '50%'],
    ['100.40', '$25.10 more than last month', '25%'],
  ])('compares the spend with last month\'s %s', (previous, text, percent) => {
    renderBoxes(null, '125.50', 'groceries', previous)

    const spent = screen.getByTestId('budget-total-spend')
    expect(within(spent).getByText(text)).toBeInTheDocument()
    expect(spent).toHaveTextContent(percent)
  })

  it('offers no budget controls for Unallocated', () => {
    renderBoxes(null, '210.00', null)

    expect(screen.getByText('0% of budget')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Budget/ })).not.toBeInTheDocument()
  })

  it('saves the monthly budget, excluding invalid characters while typing', async () => {
    vi.mocked(apiRequest).mockResolvedValue({ categoryId: 'groceries', amount: '1600.00' } as never)
    renderBoxes(null)

    await userEvent.click(screen.getByRole('button', { name: 'Set Budget' }))
    const field = screen.getByLabelText('Monthly Budget')
    await userEvent.type(field, '$1,6x00.567')
    expect(field).toHaveValue('1600.56')
    await userEvent.click(screen.getByRole('button', { name: 'Save Budget' }))

    expect(apiRequest).toHaveBeenCalledWith(
      '/api/budget-review/budgets/groceries',
      expect.anything(),
      { method: 'PUT', body: JSON.stringify({ amount: '1600.56' }) },
    )
  })

  it('names an empty amount on the field and does not call the server', async () => {
    renderBoxes(null)

    await userEvent.click(screen.getByRole('button', { name: 'Set Budget' }))
    await userEvent.click(screen.getByRole('button', { name: 'Save Budget' }))

    expect(await screen.findByText('Enter a budget amount.')).toBeInTheDocument()
    expect(apiRequest).not.toHaveBeenCalled()
  })

  it('shows the server\'s message for the amount', async () => {
    vi.mocked(apiRequest).mockRejectedValue(
      new ApiError(400, { errors: { amount: ['Enter a budget up to 999,999,999,999.99.'] } }),
    )
    renderBoxes('10.00')

    await userEvent.click(screen.getByRole('button', { name: 'Edit Budget' }))
    await userEvent.click(screen.getByRole('button', { name: 'Save Budget' }))

    expect(await screen.findByText('Enter a budget up to 999,999,999,999.99.')).toBeInTheDocument()
  })

  it('clears an existing budget and cancels an edit', async () => {
    vi.mocked(apiRequest).mockResolvedValue(undefined as never)
    renderBoxes('10.00')

    await userEvent.click(screen.getByRole('button', { name: 'Edit Budget' }))
    await userEvent.click(screen.getByRole('button', { name: 'Clear Budget' }))
    expect(apiRequest).toHaveBeenCalledWith(
      '/api/budget-review/budgets/groceries',
      expect.anything(),
      { method: 'DELETE' },
    )

    await userEvent.click(screen.getByRole('button', { name: 'Edit Budget' }))
    await userEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(screen.queryByLabelText('Monthly Budget')).not.toBeInTheDocument()
  })

  it('offers no Clear Budget when there is none', async () => {
    renderBoxes(null)

    await userEvent.click(screen.getByRole('button', { name: 'Set Budget' }))

    expect(screen.queryByRole('button', { name: 'Clear Budget' })).not.toBeInTheDocument()
  })
})
