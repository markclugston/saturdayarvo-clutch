import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ReactElement } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ToastProvider } from '@/components/ui/toast'
import { UnsavedChangesProvider } from '@/components/unsaved-changes/UnsavedChangesProvider'
import { renderWithQueryClient as renderWithQuery } from '@/test/renderWithQueryClient'
import { getTransactions } from '@/features/imports/api'
import { getAccount, getCurrencies, listAvailableBalances, updateAccountDescription } from './api'
import { AccountDetails } from './AccountDetails'

vi.mock('./api', () => ({
  createAvailableBalance: vi.fn(),
  getAccount: vi.fn(),
  getCurrencies: vi.fn(),
  listAvailableBalances: vi.fn(),
  updateAccountDescription: vi.fn(),
}))

// The mortgage group has its own tests; here only its place on the screen matters.
vi.mock('@/features/mortgages/AccountMortgageDetails', () => ({
  AccountMortgageDetails: ({ accountId }: { accountId: string }) => (
    <section aria-label="Mortgage Details" data-account-id={accountId} />
  ),
}))

function renderWithQueryClient(ui: ReactElement) {
  return renderWithQuery(<UnsavedChangesProvider><ToastProvider>{ui}</ToastProvider></UnsavedChangesProvider>)
}

vi.mock('@/features/imports/api', () => ({
  getTransactions: vi.fn(),
}))

const existingAccount = {
  id: '550e8400-e29b-41d4-a716-446655440000',
  description: 'Everyday spending',
  currencyCode: 'AUD',
  lastSuccessfulImportAtUtc: '2025-01-15T13:45:00.000Z',
}

describe('AccountDetails', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    vi.mocked(getAccount).mockResolvedValue(existingAccount)
    vi.mocked(getCurrencies).mockResolvedValue([{
      code: 'AUD',
      minorUnits: 2,
      name: 'Australian dollar',
      amountFormats: [{
        id: 'dot-decimal-comma-grouping',
        decimalSeparator: '.',
        groupSeparator: ',',
        reference: 'CLDR',
        version: '44.0',
      }],
    }])
    vi.mocked(getTransactions).mockResolvedValue({ items: [], nextCursor: null })
    vi.mocked(listAvailableBalances).mockResolvedValue([])
    vi.mocked(updateAccountDescription).mockResolvedValue({
      ...existingAccount,
      description: 'Household expenses',
    })
  })

  it('edits the description while retaining currency and showing localized import time', async () => {
    const user = userEvent.setup()
    renderWithQueryClient(
      <AccountDetails accountId={existingAccount.id} onBack={vi.fn()} onDeleted={vi.fn()} onImport={vi.fn()} />,
    )

    expect(await screen.findByText('Currency: Australian dollar (AUD)')).toBeInTheDocument()
    const expectedTimestamp = new Intl.DateTimeFormat(undefined, {
      dateStyle: 'medium',
      timeStyle: 'short',
    }).format(new Date(existingAccount.lastSuccessfulImportAtUtc))
    expect(screen.getByText(/Last successful import:/)).toHaveTextContent(expectedTimestamp)

    const descriptionInput = screen.getByLabelText('Account Description')
    await user.clear(descriptionInput)
    await user.type(descriptionInput, 'Household expenses')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(updateAccountDescription).toHaveBeenCalledWith(
        existingAccount.id,
        'Household expenses',
      ),
    )
    expect(screen.getByText('Currency: Australian dollar (AUD)')).toBeInTheDocument()
  })

  it('puts the description and available balance in one box, and the balances list in a third beside the transactions', async () => {
    renderWithQueryClient(
      <AccountDetails accountId={existingAccount.id} onBack={vi.fn()} onDeleted={vi.fn()} onImport={vi.fn()} />,
    )

    const form = await screen.findByRole('form', { name: 'Account and Available Balance' })
    expect(form).toContainElement(screen.getByLabelText('Account Description'))
    expect(form).toContainElement(screen.getByLabelText('Available Balance Date'))
    expect(form).toContainElement(screen.getByRole('textbox', { name: 'Available Balance' }))
    const transactions = await screen.findByRole('region', { name: 'Transactions' })
    const balances = await screen.findByRole('region', { name: 'Available Balances' })

    // Reading order: the box, then transactions, then available balances.
    expect(form.compareDocumentPosition(transactions)).toBe(Node.DOCUMENT_POSITION_FOLLOWING)
    expect(transactions.compareDocumentPosition(balances)).toBe(Node.DOCUMENT_POSITION_FOLLOWING)

    // A column on narrow screens; side by side from xl, the balances taking one third.
    const row = screen.getByTestId('account-lists-row')
    expect(row).toHaveClass('flex', 'flex-col', 'xl:flex-row', 'xl:items-start')
    expect(row.children).toHaveLength(2)
    expect(row.children[0]).toHaveClass('min-w-0', 'xl:flex-1')
    expect(row.children[1]).toHaveClass('min-w-0', 'xl:w-1/3', 'xl:shrink-0')
    expect(row.children[0]).toContainElement(transactions.closest('section'))
    expect(row.children[1]).toContainElement(balances.closest('section'))
  })

  it('shows the Mortgage Details group for this account between the description group and the lists row', async () => {
    renderWithQueryClient(
      <AccountDetails accountId={existingAccount.id} onBack={vi.fn()} onDeleted={vi.fn()} onImport={vi.fn()} />,
    )

    const form = await screen.findByRole('form', { name: 'Account and Available Balance' })
    const mortgage = await screen.findByRole('region', { name: 'Mortgage Details' })
    const row = screen.getByTestId('account-lists-row')
    expect(mortgage).toHaveAttribute('data-account-id', existingAccount.id)
    expect(form.compareDocumentPosition(mortgage)).toBe(Node.DOCUMENT_POSITION_FOLLOWING)
    expect(mortgage.compareDocumentPosition(row)).toBe(Node.DOCUMENT_POSITION_FOLLOWING)
  })

  it('shows empty states and works as before for an account with no available balances', async () => {
    renderWithQueryClient(
      <AccountDetails accountId={existingAccount.id} onBack={vi.fn()} onDeleted={vi.fn()} onImport={vi.fn()} />,
    )

    expect(await screen.findByText('Save an available balance to see it here.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save' })).toBeInTheDocument()
    expect(listAvailableBalances).toHaveBeenCalledWith(existingAccount.id)
  })

  it('uses named buttons to return to accounts or open import for this account', async () => {
    const user = userEvent.setup()
    const onBack = vi.fn()
    const onImport = vi.fn()
    renderWithQueryClient(
      <AccountDetails accountId={existingAccount.id} onBack={onBack} onDeleted={vi.fn()} onImport={onImport} />,
    )

    await screen.findByRole('heading', { name: 'Account Details' })
    expect(screen.getByRole('button', { name: 'Back to Accounts' })).toHaveFocus()
    await user.click(screen.getByRole('button', { name: 'Back to Accounts' }))
    await user.click(screen.getByRole('button', { name: 'Import Transactions' }))

    expect(onBack).toHaveBeenCalledOnce()
    expect(onImport).toHaveBeenCalledOnce()
  })
})
