import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '@/lib/api/client'
import { renderWithQueryClient } from '@/test/renderWithQueryClient'
import { createAccount, getAccounts } from './api'
import { AccountsPage } from './AccountsPage'

vi.mock('./api', () => ({
  createAccount: vi.fn(),
  getAccounts: vi.fn(),
}))

describe('AccountsPage', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    vi.mocked(getAccounts).mockResolvedValue([])
  })

  it('creates an account from its description alone and shows no currency', async () => {
    const user = userEvent.setup()
    const onSelectAccount = vi.fn()
    vi.mocked(createAccount).mockResolvedValue({
      id: '550e8400-e29b-41d4-a716-446655440000',
      description: 'Everyday spending',
      lastSuccessfulImportAtUtc: null,
    })
    vi.mocked(getAccounts).mockResolvedValue([
      {
        id: '550e8400-e29b-41d4-a716-446655440000',
        description: 'Everyday spending',
        lastSuccessfulImportAtUtc: null,
      },
    ])

    renderWithQueryClient(<AccountsPage onSelectAccount={onSelectAccount} />)

    await user.type(await screen.findByLabelText('Account Description'), 'Everyday spending')
    expect(screen.queryByLabelText('Currency')).not.toBeInTheDocument()
    const submitButton = screen.getByRole('button', { name: 'Add Account' })
    await user.tab()
    expect(submitButton).toHaveFocus()
    await user.keyboard('{Enter}')

    await waitFor(() => expect(createAccount).toHaveBeenCalledWith('Everyday spending'))
    expect(onSelectAccount).toHaveBeenCalledWith('550e8400-e29b-41d4-a716-446655440000')
    expect(within(screen.getByRole('list')).queryByText(/currency|AUD/i)).not.toBeInTheDocument()
  })

  it('focuses an interactive control rather than the accounts heading after loading', async () => {
    renderWithQueryClient(<AccountsPage onSelectAccount={vi.fn()} />)

    const heading = await screen.findByRole('heading', { name: 'Your Accounts' })

    expect(heading).not.toHaveAttribute('tabindex')
    expect(heading).not.toHaveFocus()
    expect(screen.getByLabelText('Account Description')).toHaveFocus()
    expect(screen.queryByRole('heading', { name: 'Your Family' })).not.toBeInTheDocument()
  })

  it('lists and selects each of multiple owned accounts', async () => {
    const user = userEvent.setup()
    const onSelectAccount = vi.fn()
    vi.mocked(getAccounts).mockResolvedValue([
      {
        id: '550e8400-e29b-41d4-a716-446655440000',
        description: 'Everyday spending',
        lastSuccessfulImportAtUtc: null,
      },
      {
        id: '550e8400-e29b-41d4-a716-446655440001',
        description: 'Travel savings',
        lastSuccessfulImportAtUtc: null,
      },
    ])

    renderWithQueryClient(<AccountsPage onSelectAccount={onSelectAccount} />)

    const everydayAccount = await screen.findByRole('button', { name: /Everyday spending/ })
    const travelAccount = screen.getByRole('button', { name: /Travel savings/ })
    expect(within(screen.getByRole('list')).getAllByRole('button')).toHaveLength(2)

    await user.click(everydayAccount)
    await user.click(travelAccount)

    expect(onSelectAccount).toHaveBeenNthCalledWith(1, '550e8400-e29b-41d4-a716-446655440000')
    expect(onSelectAccount).toHaveBeenNthCalledWith(2, '550e8400-e29b-41d4-a716-446655440001')
  })

  async function renderAddForm() {
    const user = userEvent.setup()
    renderWithQueryClient(<AccountsPage onSelectAccount={vi.fn()} />)
    const description = await screen.findByLabelText('Account Description')
    const add = screen.getByRole('button', { name: 'Add Account' })
    return { user, description, add }
  }

  it.each([
    ['only spaces', '   ', 'Enter an account description'],
    ['nothing', '', 'Enter an account description'],
    ['a card number', 'Visa 4111 1111 1111 1111', 'Remove account and card numbers from the description'],
    ['a labelled account number', 'BSB 123456', 'Remove account and card numbers from the description'],
    ['more than 200 characters', 'a'.repeat(201), 'Enter a description of up to 200 characters'],
  ])('rejects a description of %s on the field and sends nothing', async (_name, typed, message) => {
    const { user, description, add } = await renderAddForm()
    // Set directly, as `maxLength` stops typing past 200 characters.
    fireEvent.change(description, { target: { value: typed } })

    await user.click(add)

    expect(description).toHaveAccessibleDescription(message)
    expect(description).toBeInvalid()
    expect(description).toHaveFocus()
    expect(description).toHaveValue(typed)
    expect(createAccount).not.toHaveBeenCalled()

    await user.type(description, '{Backspace}x')
    expect(description).not.toBeInvalid()
  })

  it('shows the server’s description error on its field and keeps what was entered', async () => {
    const message = 'Remove account and card numbers from the description.'
    vi.mocked(createAccount).mockRejectedValue(
      new ApiError(400, {
        status: 400,
        title: 'The account details are invalid.',
        detail: 'Provide a description without financial identifiers.',
        errors: { description: [message] },
      }),
    )
    const { user, description, add } = await renderAddForm()
    await user.type(description, 'Holiday savings')

    await user.click(add)

    await waitFor(() => expect(description).toHaveAccessibleDescription(message))
    expect(description).toBeInvalid()
    expect(description).toHaveFocus()
    expect(description).toHaveValue('Holiday savings')
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('shows a rejection that names no field for the whole form and keeps what was entered', async () => {
    vi.mocked(createAccount).mockRejectedValue(
      new ApiError(500, { title: 'An unexpected error occurred.' }),
    )
    const { user, description, add } = await renderAddForm()
    await user.type(description, 'Holiday savings')

    await user.click(add)

    expect(await screen.findByRole('alert')).toHaveTextContent('An unexpected error occurred.')
    expect(description).toHaveValue('Holiday savings')
  })

  it('opens the selected account with its existing identifier', async () => {
    const user = userEvent.setup()
    const onSelectAccount = vi.fn()
    vi.mocked(getAccounts).mockResolvedValue([{
      id: '550e8400-e29b-41d4-a716-446655440000',
      description: 'Everyday spending',
      lastSuccessfulImportAtUtc: null,
    }])

    renderWithQueryClient(<AccountsPage onSelectAccount={onSelectAccount} />)

    const accountButton = await screen.findByRole('button', { name: /Everyday spending/ })
    expect(accountButton).toHaveFocus()
    expect(accountButton.tagName).toBe('BUTTON')
    await user.click(accountButton)

    expect(onSelectAccount).toHaveBeenCalledWith('550e8400-e29b-41d4-a716-446655440000')
  })
})
