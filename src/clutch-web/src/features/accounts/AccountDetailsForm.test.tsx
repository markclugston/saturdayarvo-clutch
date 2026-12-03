import { fireEvent, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { localToday } from '@/features/mortgages/loanDraft'
import { ApiError } from '@/lib/api/client'
import { formatCurrencyAmount } from '@/lib/formatCurrencyAmount'
import { renderWithQueryClient } from '@/test/renderWithQueryClient'
import { AccountDetailsForm, FORM_NAME } from './AccountDetailsForm'
import { createAvailableBalance, listAvailableBalances, updateAccountDescription } from './api'

vi.mock('./api', () => ({
  createAvailableBalance: vi.fn(),
  listAvailableBalances: vi.fn(),
  updateAccountDescription: vi.fn(),
}))

const account = { id: 'account-id', description: 'Everyday spending' }
const aud = { code: 'AUD', minorUnits: 2 }
const saved = { id: '550e8400-e29b-41d4-a716-446655440000', balanceDate: '2026-01-31', amount: '1250.50' }

function setup(currency = aud) {
  const user = userEvent.setup()
  const rendered = renderWithQueryClient(<AccountDetailsForm account={account} currency={currency} onDeleted={vi.fn()} />)
  const form = screen.getByRole('form', { name: FORM_NAME })
  const description = screen.getByRole('textbox', { name: 'Account Description' })
  const date = screen.getByLabelText('Available Balance Date')
  const amount = screen.getByRole('textbox', { name: 'Available Balance' })
  const save = screen.getByRole('button', { name: 'Save' })
  const enterDate = (value: string) => fireEvent.change(date, { target: { value } })
  return { ...rendered, user, form, description, date, amount, save, enterDate }
}

describe('AccountDetailsForm', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    vi.mocked(listAvailableBalances).mockResolvedValue([])
    vi.mocked(createAvailableBalance).mockResolvedValue(saved)
    vi.mocked(updateAccountDescription).mockResolvedValue({
      ...account, description: 'Household', currencyCode: 'AUD',
    })
  })

  it('is one group box: the description, then the date, a right-aligned amount and Save on the next line', () => {
    const { form, description, date, amount, save } = setup()

    const line = screen.getByTestId('available-balance-line')
    expect(form).toContainElement(description)
    expect(description.compareDocumentPosition(line)).toBe(Node.DOCUMENT_POSITION_FOLLOWING)
    expect(description.closest('[data-testid="available-balance-line"]')).toBeNull()
    // Date, amount, then Save to the right of the amount.
    expect(line).toContainElement(date)
    expect(line).toContainElement(amount)
    expect(line).toContainElement(save)
    expect(date.compareDocumentPosition(amount)).toBe(Node.DOCUMENT_POSITION_FOLLOWING)
    expect(amount.compareDocumentPosition(save)).toBe(Node.DOCUMENT_POSITION_FOLLOWING)
    expect(line).toHaveClass('flex', 'flex-wrap')

    expect(date).toHaveAttribute('type', 'date')
    expect(date).toHaveAttribute('max', localToday())
    // A touch keyboard with a minus key, for negative amounts.
    expect(amount).toHaveAttribute('inputmode', 'text')
    expect(amount).toHaveClass('text-right', 'tabular-nums')
    expect(save).toHaveAttribute('type', 'submit')
    // Nothing to save yet.
    expect(save).toBeDisabled()
  })

  it('saves only the description when no available balance is entered', async () => {
    const { user, description, save } = setup()
    await user.clear(description)
    await user.type(description, 'Household')

    await user.click(save)

    await waitFor(() => expect(updateAccountDescription).toHaveBeenCalledWith('account-id', 'Household'))
    expect(createAvailableBalance).not.toHaveBeenCalled()
  })

  it('saves only the available balance when the description is unchanged, then clears its inputs', async () => {
    const { user, date, amount, save, enterDate } = setup()
    enterDate('2026-01-31')
    await user.type(amount, '1250.5')

    await user.click(save)

    await waitFor(() => expect(createAvailableBalance).toHaveBeenCalledWith(
      'account-id',
      { balanceDate: '2026-01-31', amount: 1250.5 },
    ))
    expect(updateAccountDescription).not.toHaveBeenCalled()
    await waitFor(() => expect(amount).toHaveValue(''))
    expect(date).toHaveValue('')
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('saves the description and the available balance with one Save', async () => {
    const { user, description, amount, save, enterDate } = setup()
    await user.clear(description)
    await user.type(description, 'Household')
    enterDate('2026-01-31')
    await user.type(amount, '-12.50')

    await user.click(save)

    await waitFor(() => expect(updateAccountDescription).toHaveBeenCalledWith('account-id', 'Household'))
    expect(createAvailableBalance).toHaveBeenCalledWith('account-id', { balanceDate: '2026-01-31', amount: -12.5 })
  })

  it.each([['0', 0], ['-12.50', -12.5], ['-.5', -0.5], ['12.', 12]])(
    'accepts the amount %s',
    async (typed, sent) => {
      const { user, amount, save, enterDate } = setup()
      enterDate('2026-01-31')
      await user.type(amount, typed)

      await user.click(save)

      await waitFor(() => expect(createAvailableBalance).toHaveBeenCalledWith(
        'account-id',
        { balanceDate: '2026-01-31', amount: sent },
      ))
    },
  )

  it('never displays invalid characters and shows the account currency format on blur', async () => {
    const { user, amount } = setup()

    await user.type(amount, '-$1a2,3.456 %')
    expect(amount).toHaveValue('-123.45')
    await user.tab()

    expect(amount).toHaveValue(formatCurrencyAmount('-123.45', 'AUD'))
    await user.clear(amount)
    await user.click(amount)
    await user.paste(' $-1,000.509 %')
    expect(amount).toHaveValue('-1000.50')
    await user.tab()
    expect(amount).toHaveValue(formatCurrencyAmount('-1000.50', 'AUD'))
  })

  it.each(['', '-', '.', '-.'])('leaves the partial amount "%s" as typed on blur', async (typed) => {
    const { user, amount } = setup()

    if (typed !== '') await user.type(amount, typed)
    else await user.click(amount)
    await user.tab()

    expect(amount).toHaveValue(typed)
  })

  it('takes whole amounts only for a currency without decimals', async () => {
    const { user, amount, save, enterDate } = setup({ code: 'JPY', minorUnits: 0 })
    enterDate('2026-01-31')

    await user.type(amount, '-5000.7')
    expect(amount).toHaveValue('-50007')
    await user.tab()
    expect(amount).toHaveValue(formatCurrencyAmount('-50007', 'JPY'))
    await user.click(save)

    await waitFor(() => expect(createAvailableBalance).toHaveBeenCalledWith(
      'account-id',
      { balanceDate: '2026-01-31', amount: -50007 },
    ))
  })

  it.each([
    ['only an amount', null, '12', 'date', 'Enter a valid date'],
    ['only a date', '2026-01-31', null, 'amount', 'Enter an amount'],
  ] as const)('identifies the missing field when given %s and saves nothing', async (_name, day, typed, field, message) => {
    const view = setup()
    if (day) view.enterDate(day)
    if (typed) await view.user.type(view.amount, typed)

    await view.user.click(view.save)

    expect(view[field]).toHaveAccessibleDescription(message)
    expect(view[field]).toBeInvalid()
    expect(createAvailableBalance).not.toHaveBeenCalled()
    expect(updateAccountDescription).not.toHaveBeenCalled()
  })

  it.each([
    ['only spaces', '   ', 'Enter an account description'],
    ['a card number', 'Visa 4111 1111 1111 1111', 'Remove account and card numbers from the description'],
    ['a labelled account number', 'Account 12345678', 'Remove account and card numbers from the description'],
    ['more than 200 characters', 'a'.repeat(201), 'Enter a description of up to 200 characters'],
  ])('rejects a description of %s on the field and saves nothing', async (_name, typed, message) => {
    const { user, description, amount, save, enterDate } = setup()
    // Set directly, as `maxLength` stops typing past 200 characters.
    fireEvent.change(description, { target: { value: typed } })
    enterDate('2026-01-31')
    await user.type(amount, '1')

    await user.click(save)

    expect(description).toHaveAccessibleDescription(message)
    expect(description).toBeInvalid()
    expect(description).toHaveFocus()
    expect(description).toHaveValue(typed)
    expect(updateAccountDescription).not.toHaveBeenCalled()
    expect(createAvailableBalance).not.toHaveBeenCalled()
  })

  it('focuses the first failing field when only the balance is wrong', async () => {
    const { user, date, amount, save } = setup()
    await user.type(amount, '1')

    await user.click(save)

    expect(date).toHaveFocus()
  })

  it('shows the server’s description error on the field and keeps the typed text', async () => {
    vi.mocked(updateAccountDescription).mockRejectedValue(new ApiError(400, {
      errors: { description: ['Remove account and card numbers from the description.'] },
    }))
    const { user, description, save } = setup()
    await user.clear(description)
    await user.type(description, 'Household')

    await user.click(save)

    await waitFor(() => expect(description).toHaveAccessibleDescription(
      'Remove account and card numbers from the description.',
    ))
    expect(description).toHaveFocus()
    expect(description).toHaveValue('Household')
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it.each([
    ['a date in the future', '2999-01-01', '1', 'date', 'Enter a date that is not in the future'],
    ['an amount that is only a sign', '2026-01-31', '-', 'amount', 'Enter an amount'],
    ['an amount above the limit', '2026-01-31', '1000000000000', 'amount',
      'Enter an amount between -999,999,999,999.99 and 999,999,999,999.99'],
    ['an amount below the limit', '2026-01-31', '-1000000000000', 'amount',
      'Enter an amount between -999,999,999,999.99 and 999,999,999,999.99'],
  ] as const)('rejects %s', async (_name, day, typed, field, message) => {
    const view = setup()
    view.enterDate(day)
    await view.user.type(view.amount, typed)

    await view.user.click(view.save)

    expect(view[field]).toHaveAccessibleDescription(message)
    expect(createAvailableBalance).not.toHaveBeenCalled()
  })

  it('rejects a second entry for a listed date', async () => {
    vi.mocked(listAvailableBalances).mockResolvedValue([saved])
    const { user, date, amount, save, enterDate, queryClient } = setup()
    await waitFor(() => expect(queryClient.getQueryData(['available-balances', 'account-id'])).toBeDefined())
    enterDate('2026-01-31')
    await user.type(amount, '1')

    await user.click(save)

    expect(date).toHaveAccessibleDescription('An available balance already exists for this date')
    expect(createAvailableBalance).not.toHaveBeenCalled()
  })

  it('clears a field’s error when that field changes', async () => {
    const { user, date, amount, save, enterDate } = setup()
    await user.type(amount, '1')
    await user.click(save)
    expect(date).toHaveAccessibleDescription('Enter a valid date')

    enterDate('2026-01-31')

    expect(date).not.toHaveAccessibleDescription()
  })

  it('shows the server’s field errors on each field and keeps what was entered', async () => {
    vi.mocked(createAvailableBalance).mockRejectedValue(new ApiError(400, {
      detail: 'Correct the highlighted fields and try again.',
      errors: {
        balanceDate: ['An available balance already exists for this date'],
        amount: ['Enter at most 2 decimal places'],
      },
    }))
    vi.mocked(updateAccountDescription).mockRejectedValue(new ApiError(400, {
      errors: { description: ['Enter a valid description without sensitive identifiers.'] },
    }))
    const { user, description, date, amount, save, enterDate } = setup()
    await user.clear(description)
    // The browser accepts this text, so the server is asked and rejects it.
    await user.type(description, 'Household')
    enterDate('2026-01-31')
    await user.type(amount, '12')

    await user.click(save)

    await waitFor(() => expect(date).toHaveAccessibleDescription('An available balance already exists for this date'))
    expect(amount).toHaveAccessibleDescription('Enter at most 2 decimal places')
    await waitFor(() => expect(description).toHaveAccessibleDescription(
      'Enter a valid description without sensitive identifiers.',
    ))
    expect(description).toHaveValue('Household')
    expect(date).toHaveValue('2026-01-31')
    expect(amount).toHaveValue(formatCurrencyAmount('12', 'AUD'))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('saves the available balance even when the description is rejected', async () => {
    vi.mocked(updateAccountDescription).mockRejectedValue(new Error('offline'))
    const { user, description, amount, save, enterDate } = setup()
    await user.clear(description)
    await user.type(description, 'Household')
    enterDate('2026-01-31')
    await user.type(amount, '12')

    await user.click(save)

    expect(await screen.findByRole('alert')).toHaveTextContent('The description could not be saved. Please try again.')
    expect(createAvailableBalance).toHaveBeenCalledOnce()
    await waitFor(() => expect(amount).toHaveValue(''))
    expect(description).toHaveValue('Household')
  })

  it.each([
    [new ApiError(404, { detail: 'The account does not exist or is not available to this user.' }),
      'The account does not exist or is not available to this user.'],
    [new Error('offline'), 'The available balance could not be saved. Please try again.'],
  ])('shows an available balance failure that belongs to no field', async (error, message) => {
    vi.mocked(createAvailableBalance).mockRejectedValue(error)
    const { user, amount, save, enterDate } = setup()
    enterDate('2026-01-31')
    await user.type(amount, '12')

    await user.click(save)

    expect(await screen.findByRole('alert')).toHaveTextContent(message)
    expect(save).toBeEnabled()
  })

  it('shows progress at once and cannot be submitted twice', async () => {
    vi.mocked(createAvailableBalance).mockReturnValue(new Promise(() => {}))
    const { user, amount, save, enterDate } = setup()
    enterDate('2026-01-31')
    await user.type(amount, '12')

    await user.click(save)

    const pending = await screen.findByRole('button', { name: 'Saving…' })
    expect(pending).toBeDisabled()
    await user.click(pending)
    expect(createAvailableBalance).toHaveBeenCalledOnce()
  })
  it('ends the Save line with Delete Account, pushed to the far right', () => {
    const { save } = setup()

    const line = screen.getByTestId('available-balance-line')
    const remove = screen.getByRole('button', { name: 'Delete Account' })
    expect(line.lastElementChild).toBe(remove)
    expect(remove).toHaveClass('ml-auto')
    expect(save.compareDocumentPosition(remove)).toBe(Node.DOCUMENT_POSITION_FOLLOWING)
  })

  it('keeps Delete Account enabled while the form is unsaved or saving', async () => {
    vi.mocked(updateAccountDescription).mockImplementation(() => new Promise(() => {}))
    const { user, description, save } = setup()
    const remove = screen.getByRole('button', { name: 'Delete Account' })
    await user.type(description, ' changed')
    expect(remove).toBeEnabled()

    await user.click(save)

    expect(screen.getByRole('button', { name: 'Saving…' })).toBeDisabled()
    expect(remove).toBeEnabled()
  })
})
