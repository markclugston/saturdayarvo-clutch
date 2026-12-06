import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccounts } from '@/features/accounts/api'
import type { Account } from '@/lib/api/schemas'
import {
  assetToDraft, draftRules, newExpenseAccount, newIncomeAccount, type AssetDraft, type AssetDraftErrors,
} from './assetDraft'
import { ACCOUNTS_FAILED_MESSAGE, CashFlowRules, EXPENSE_NOTE, MATCHING_HELP, useLinkableAccounts } from './CashFlowRules'
import { detail, renderAssets } from './testSupport'

vi.mock('@/features/accounts/api', () => ({ getAccounts: vi.fn() }))

const id = (n: number) => `550e8400-e29b-41d4-a716-4466554401${String(n).padStart(2, '0')}`
const accounts: Account[] = [
  { id: id(1), description: 'rental income', currencyCode: 'AUD' },
  { id: id(2), description: 'Home Loan', currencyCode: 'USD' },
  { id: id(3), description: 'Savings', currencyCode: 'JPY' },
]
const everyOption = ['Choose Account', 'Home Loan (USD)', 'rental income (AUD)', 'Savings (JPY)']

let latest: AssetDraft
let sent: () => ReturnType<typeof draftRules>

function Host({ initial, disabled = false, errors = {} }: {
  initial: AssetDraft
  disabled?: boolean
  errors?: AssetDraftErrors
}) {
  const [draft, setDraft] = useState(initial)
  const linkable = useLinkableAccounts()
  latest = draft
  sent = () => draftRules(draft, linkable.accounts)
  return (
    <CashFlowRules
      accounts={linkable.accounts}
      accountsFailed={linkable.failed}
      disabled={disabled}
      draft={draft}
      errors={errors}
      onChange={setDraft}
    />
  )
}

const stored = (rules: Partial<AssetDraft> = {}): AssetDraft => ({ ...assetToDraft(detail), ...rules })
const income = (...entries: Array<[string, string[]?]>) =>
  entries.map(([accountId, descriptions]) => newIncomeAccount(accountId, descriptions))
const expense = (...entries: Array<string | [string, string[]]>) =>
  entries.map((item) => (typeof item === 'string' ? newExpenseAccount(item) : newExpenseAccount(item[0], item[1])))

const button = (name: string) => screen.getByRole('button', { name })
const select = (name: string) => screen.getByRole('combobox', { name })
const group = (n: number) => within(screen.getByRole('group', { name: `Income Entry ${n}` }))
const entry = (n = 1) => group(n).getByRole('textbox', { name: 'Income Description(s)' })
const expenseGroup = (n: number) => within(screen.getByRole('group', { name: `Expense Entry ${n}` }))
const expenseEntry = (n = 1) => expenseGroup(n).getByRole('textbox', { name: 'Expense Description(s)' })
const expenseChips = (n = 1) => expenseGroup(n)
  .queryAllByRole('button', { name: /^Remove (?!Expense Account)/ })
  .map((chip) => chip.getAttribute('aria-label'))
const chips = (n = 1) => group(n)
  .queryAllByRole('button', { name: /^Remove (?!Income Account)/ })
  .map((chip) => chip.getAttribute('aria-label'))
const options = (name: string) => within(select(name)).getAllByRole('option').map((option) => option.textContent)
const loaded = () => waitFor(() => expect(button('Add Income Account')).toBeEnabled())

async function show(rules: Partial<AssetDraft> = {}, errors?: AssetDraftErrors) {
  const user = userEvent.setup()
  renderAssets(<Host errors={errors} initial={stored(rules)} />)
  await waitFor(() => expect(getAccounts).toHaveBeenCalled())
  return user
}

beforeEach(() => {
  vi.resetAllMocks()
  vi.mocked(getAccounts).mockResolvedValue(accounts)
})

describe('CashFlowRules', () => {
  it('shows the headings and only the Add controls when there are no rules', async () => {
    await show()
    await loaded()

    for (const name of ['Cash Flow Rules', 'Income', 'Expenses']) {
      expect(screen.getByRole('heading', { name })).toBeInTheDocument()
    }
    expect(screen.getByText(
      'Select the account that receives income and add description(s) to identify income transactions.')).toBeInTheDocument()
    expect(screen.getByText(
      'Select the account used for expenses and loan repayments for this asset.')).toBeInTheDocument()
    expect(screen.queryByRole('combobox')).not.toBeInTheDocument()
    expect(button('Add Expense Account')).toBeEnabled()
    expect(screen.queryByText(EXPENSE_NOTE)).not.toBeInTheDocument()
  })

  it('adds an income account entry with no account and no descriptions, focusing its select', async () => {
    const user = await show({ incomeAccounts: income([id(1), ['Rent']]) })
    await loaded()

    await user.click(button('Add Income Account'))

    expect(select('Income Account 2')).toHaveFocus()
    expect(select('Income Account 2')).toHaveValue('')
    expect(chips(2)).toEqual([])
    expect(entry(2)).toHaveAccessibleDescription(
      'Transactions containing any of these descriptions will be considered income for this asset.')
    expect(entry(2)).toHaveAttribute('placeholder', 'Add description...')
    expect(group(2).getByRole('button', { name: 'About Income Description(s)' }))
      .toHaveAccessibleDescription(MATCHING_HELP)
  })

  it('keeps each account\'s descriptions to itself, allowing the same one under two', async () => {
    const user = await show({ incomeAccounts: income([id(1)], [id(2)]) })
    await loaded()

    await user.type(entry(1), '  Rent  {Enter}')
    await user.type(entry(1), 'Bond{Enter}')
    await user.type(entry(2), 'rent{Enter}')

    expect(chips(1)).toEqual(['Remove Rent', 'Remove Bond'])
    expect(chips(2)).toEqual(['Remove rent'])
    expect(sent().incomeAccounts).toEqual([
      { accountId: id(1), descriptions: ['Rent', 'Bond'] },
      { accountId: id(2), descriptions: ['rent'] },
    ])
  })

  it('keeps the descriptions when the account changes', async () => {
    const user = await show({ incomeAccounts: income([id(1), ['Rent']]) })
    await loaded()

    await user.selectOptions(select('Income Account 1'), id(2))

    expect(sent().incomeAccounts).toEqual([{ accountId: id(2), descriptions: ['Rent'] }])
  })

  it('keeps each expense account\'s descriptions to itself, allowing the same one under two', async () => {
    const user = await show({ expenseAccounts: expense(id(1), id(2)) })
    await loaded()

    await user.type(expenseEntry(1), '  Fuel  {Enter}')
    await user.type(expenseEntry(1), 'Tolls{Enter}')
    await user.type(expenseEntry(2), 'fuel{Enter}')

    expect(expenseChips(1)).toEqual(['Remove Fuel', 'Remove Tolls'])
    expect(expenseChips(2)).toEqual(['Remove fuel'])
    expect(sent().expenseAccounts).toEqual([
      { accountId: id(1), descriptions: ['Fuel', 'Tolls'] },
      { accountId: id(2), descriptions: ['fuel'] },
    ])
  })

  it('keeps the expense descriptions when the account changes', async () => {
    const user = await show({ expenseAccounts: expense([id(1), ['Fuel']]) })
    await loaded()

    await user.selectOptions(select('Expense Account 1'), id(2))

    expect(sent().expenseAccounts).toEqual([{ accountId: id(2), descriptions: ['Fuel'] }])
  })

  it('removes an expense description chip and an entry with its descriptions', async () => {
    const user = await show({ expenseAccounts: expense([id(1), ['Fuel', 'Tolls']], [id(2), ['Rates']]) })
    await loaded()

    await user.click(expenseGroup(1).getByRole('button', { name: 'Remove Fuel' }))
    expect(sent().expenseAccounts[0]).toEqual({ accountId: id(1), descriptions: ['Tolls'] })
    await user.click(button('Remove Expense Account 1'))

    expect(sent().expenseAccounts).toEqual([{ accountId: id(2), descriptions: ['Rates'] }])
  })

  it('has an expense description field with its own label, help and tooltip', async () => {
    await show({ expenseAccounts: expense(id(1)) })
    await loaded()

    expect(expenseEntry()).toHaveAccessibleDescription(
      'Transactions containing any of these descriptions will be considered expenses for this asset.')
    expect(expenseGroup(1).getByRole('button', { name: 'About Expense Description(s)' })).toBeInTheDocument()
  })

  it('refuses a sixth expense description with the income message', async () => {
    const user = await show({ expenseAccounts: expense([id(1), ['a', 'b', 'c', 'd', 'e']]) })
    await loaded()

    await user.type(expenseEntry(), 'f{Enter}')

    expect(screen.getByRole('alert')).toHaveTextContent('Add up to 5 descriptions per account')
    expect(latest.expenseAccounts[0]!.descriptions).toHaveLength(5)
  })

  it.each([
    ['blank', ' ', 'Enter a description'],
    ['long', 'a'.repeat(101), 'Enter a description of up to 100 characters'],
    ['card number', 'Card 4111 1111 1111 1111', 'Remove account and card numbers from the description'],
  ])('gives a %s description the same message on both sides', async (_, text, message) => {
    const user = await show({ incomeAccounts: income([id(1)]), expenseAccounts: expense(id(2)) })
    await loaded()

    await user.type(entry(), `${text}{Enter}`)
    expect(screen.getByRole('alert')).toHaveTextContent(message)
    await user.type(expenseEntry(), `${text}{Enter}`)

    expect(screen.getAllByRole('alert').map((alert) => alert.textContent)).toEqual([message, message])
    expect(latest.incomeAccounts[0]!.descriptions).toEqual([])
    expect(latest.expenseAccounts[0]!.descriptions).toEqual([])
  })

  it('refuses a repeat description in one expense entry but not across entries', async () => {
    const user = await show({ expenseAccounts: expense([id(1), ['Fuel']], id(2)) })
    await loaded()

    await user.type(expenseEntry(1), ' FUEL {Enter}')
    await user.type(expenseEntry(2), 'fuel{Enter}')

    expect(screen.getByRole('alert')).toHaveTextContent('This description is already in the list')
    expect(latest.expenseAccounts.map((item) => item.descriptions)).toEqual([['Fuel'], ['fuel']])
  })

  it('removes an entry with its descriptions, moving focus to the one before, then to Add', async () => {
    const user = await show({ incomeAccounts: income([id(1), ['Rent']], [id(2), ['Bond']]) })
    await loaded()

    await user.click(button('Remove Income Account 2'))
    expect(select('Income Account 1')).toHaveFocus()
    expect(sent().incomeAccounts).toEqual([{ accountId: id(1), descriptions: ['Rent'] }])

    await user.click(button('Remove Income Account 1'))
    expect(button('Add Income Account')).toHaveFocus()
    expect(latest.incomeAccounts).toEqual([])
  })

  it.each([
    ['   ', 'Enter a description'],
    ['RENT', 'This description is already in the list'],
    ['x'.repeat(101), 'Enter a description of up to 100 characters'],
    ['Card 4111 1111 1111 1111', 'Remove account and card numbers from the description'],
  ])('refuses %j under that account with an announced message', async (text, message) => {
    const user = await show({ incomeAccounts: income([id(1), ['Rent']], [id(2)]) })
    await loaded()

    await user.type(entry(1), `${text}{Enter}`)

    expect(group(1).getByRole('alert')).toHaveTextContent(message)
    expect(entry(1).getAttribute('aria-describedby')).toContain('asset-income-description-0-error')
    expect(entry(1)).toHaveAttribute('aria-invalid', 'true')
    expect(entry(1)).toHaveValue(text)
    expect(entry(2)).not.toHaveAttribute('aria-invalid')
    expect(latest.incomeAccounts[0]!.descriptions).toEqual(['Rent'])
  })

  it('refuses a sixth description', async () => {
    const user = await show({ incomeAccounts: income([id(1), ['a', 'b', 'c', 'd', 'e']]) })
    await loaded()

    await user.type(entry(), 'f{Enter}')

    expect(screen.getByRole('alert')).toHaveTextContent('Add up to 5 descriptions per account')
    expect(latest.incomeAccounts[0]!.descriptions).toHaveLength(5)
  })

  it.each([
    ['Add Income Account', 'You can link up to 5 income accounts.'],
    ['Add Expense Account', 'You can link up to 5 expense accounts.'],
  ])('disables %s at five entries and says why', async (name, note) => {
    await show({ incomeAccounts: income(...Array(5).fill([''])), expenseAccounts: expense('', '', '', '', '') })
    await waitFor(() => expect(select('Income Account 1')).toBeEnabled())

    expect(button(name)).toBeDisabled()
    expect(button(name)).toHaveAccessibleDescription(note)
  })

  it('offers each account by name ignoring case, without those chosen elsewhere in the same list', async () => {
    await show({ incomeAccounts: income([id(1)], ['']), expenseAccounts: expense('') })
    await loaded()

    expect(options('Income Account 1')).toEqual(everyOption)
    expect(options('Income Account 2')).toEqual(['Choose Account', 'Home Loan (USD)', 'Savings (JPY)'])
    expect(options('Expense Account 1')).toEqual(everyOption)
  })

  it('adds and removes expense accounts, with one note while any is selected', async () => {
    const user = await show()
    await loaded()

    await user.click(button('Add Expense Account'))
    expect(select('Expense Account 1')).toHaveFocus()
    expect(screen.queryByText(EXPENSE_NOTE)).not.toBeInTheDocument()
    await user.selectOptions(select('Expense Account 1'), id(2))
    await user.click(button('Add Expense Account'))
    await user.selectOptions(select('Expense Account 2'), id(3))

    expect(screen.getAllByText(EXPENSE_NOTE)).toHaveLength(1)
    expect(EXPENSE_NOTE).toContain('these accounts')
    expect(sent().expenseAccounts).toEqual([
      { accountId: id(2), descriptions: [] }, { accountId: id(3), descriptions: [] },
    ])
    await user.click(button('Remove Expense Account 1'))
    expect(sent().expenseAccounts).toEqual([{ accountId: id(3), descriptions: [] }])
  })

  it('shows errors at the list, the select, the tag box and the chip', async () => {
    await show({ incomeAccounts: income([id(1), ['Rent']]), expenseAccounts: expense([id(2), ['Fuel']]) }, {
      incomeAccounts: 'Income list refused',
      'incomeAccounts[0].accountId': 'Income refused',
      'incomeAccounts[0].descriptions': 'Descriptions refused',
      'incomeAccounts[0].descriptions[0]': 'Entry refused',
      'expenseAccounts[0].accountId': 'Expense refused',
      'expenseAccounts[0].descriptions': 'Expense descriptions refused',
      'expenseAccounts[0].descriptions[0]': 'Expense entry refused',
    })
    await loaded()

    expect(button('Add Income Account')).toHaveAccessibleDescription('Income list refused')
    expect(select('Income Account 1')).toHaveAccessibleDescription('Income refused')
    expect(select('Expense Account 1')).toHaveAccessibleDescription('Expense refused')
    expect(screen.getByText('Descriptions refused')).toBeInTheDocument()
    expect(screen.getByText('Rent: Entry refused')).toBeInTheDocument()
    expect(screen.getByText('Expense descriptions refused')).toBeInTheDocument()
    expect(screen.getByText('Fuel: Expense entry refused')).toBeInTheDocument()
  })

  it('stacks the panels below the small breakpoint', async () => {
    await show()
    await loaded()

    const fieldset = button('Add Income Account').closest('fieldset')
    expect(fieldset).toHaveClass('grid', 'sm:grid-cols-2')
    expect(fieldset).not.toHaveClass('grid-cols-2')
  })

  it.each([
    ['accounts load', () => vi.mocked(getAccounts).mockReturnValue(new Promise(() => {}))],
    ['there are no accounts', () => vi.mocked(getAccounts).mockResolvedValue([])],
  ])('disables Add and the selects while %s, sending stored ids unchanged', async (_, arrange) => {
    arrange()

    await show({ incomeAccounts: income([id(1)]), expenseAccounts: expense(id(2)) })

    expect(select('Income Account 1')).toBeDisabled()
    expect(select('Expense Account 1')).toBeDisabled()
    expect(button('Add Income Account')).toBeDisabled()
    expect(sent()).toEqual({
      incomeAccounts: [{ accountId: id(1), descriptions: [] }],
      expenseAccounts: [{ accountId: id(2), descriptions: [] }],
    })
  })

  it('shows a failure in the card and keeps stored ids', async () => {
    vi.mocked(getAccounts).mockRejectedValue(new Error('offline'))

    await show({ incomeAccounts: income([id(1)]) })

    expect(await screen.findByText(ACCOUNTS_FAILED_MESSAGE, undefined, { timeout: 5000 })).toBeInTheDocument()
    expect(select('Income Account 1')).toBeDisabled()
    expect(sent().incomeAccounts[0]!.accountId).toBe(id(1))
  })

  it('shows a stored account that is no longer listed as not chosen', async () => {
    await show({ incomeAccounts: income([id(99)]) })
    await loaded()

    expect(select('Income Account 1')).toHaveValue('')
    expect(sent().incomeAccounts[0]!.accountId).toBe('')
  })

  it('disables every control while saving', async () => {
    renderAssets(<Host disabled initial={stored({ incomeAccounts: income([id(1), ['Rent']]) })} />)

    await waitFor(() => expect(options('Income Account 1')).toHaveLength(4))
    expect(select('Income Account 1')).toBeDisabled()
    expect(entry()).toBeDisabled()
    for (const name of ['Remove Rent', 'Remove Income Account 1', 'Add Income Account', 'Add Expense Account']) {
      expect(button(name)).toBeDisabled()
    }
  })
})
