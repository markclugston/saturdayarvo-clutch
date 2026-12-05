import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAccounts } from '@/features/accounts/api'
import type { Account } from '@/lib/api/schemas'
import { assetToDraft, draftRules, type AssetDraft, type AssetDraftErrors } from './assetDraft'
import { ACCOUNTS_FAILED_MESSAGE, CashFlowRules, EXPENSE_NOTE, MATCHING_HELP, useLinkableAccounts } from './CashFlowRules'
import { detail, renderAssets } from './testSupport'

vi.mock('@/features/accounts/api', () => ({ getAccounts: vi.fn() }))

const id = (n: number) => `550e8400-e29b-41d4-a716-4466554401${String(n).padStart(2, '0')}`
const accounts: Account[] = [
  { id: id(1), description: 'rental income', currencyCode: 'AUD' },
  { id: id(2), description: 'Home Loan', currencyCode: 'USD' },
  { id: id(3), description: 'Savings', currencyCode: 'JPY' },
]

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
const select = (name: string) => screen.getByRole('combobox', { name })
const entry = () => screen.getByRole('textbox', { name: 'Income Description(s)' })
const chips = () => screen.queryAllByRole('button', { name: /^Remove / }).map((button) => button.getAttribute('aria-label'))
const options = (name: string) => within(select(name)).getAllByRole('option').map((option) => option.textContent)
const loaded = () => waitFor(() => expect(select('Income Account')).toBeEnabled())

beforeEach(() => {
  vi.resetAllMocks()
  vi.mocked(getAccounts).mockResolvedValue(accounts)
})

describe('CashFlowRules', () => {
  it('shows the headings and helper text, with no account and no descriptions', async () => {
    renderAssets(<Host initial={stored()} />)
    await loaded()

    for (const name of ['Cash Flow Rules', 'Income', 'Expenses']) {
      expect(screen.getByRole('heading', { name })).toBeInTheDocument()
    }
    expect(screen.getByText(
      'Configure how income and expenses for this asset are identified from your accounts.')).toBeInTheDocument()
    expect(screen.getByText(
      'Select the account that receives income and add description(s) to identify income transactions.')).toBeInTheDocument()
    expect(screen.getByText(
      'Select the account used for expenses and loan repayments for this asset.')).toBeInTheDocument()
    expect(entry()).toHaveAccessibleDescription(
      'Transactions containing any of these descriptions will be considered income for this asset.')
    expect(entry()).toHaveAttribute('placeholder', 'Add description...')
    expect(select('Income Account')).toHaveValue('')
    expect(select('Expense Account')).toHaveValue('')
    expect(chips()).toEqual([])
    expect(screen.queryByText(EXPENSE_NOTE)).not.toBeInTheDocument()
  })

  it.each(['Income Account', 'Expense Account'])(
    'offers every account once in %s, by name ignoring case, with its currency',
    async (name) => {
      renderAssets(<Host initial={stored()} />)
      await loaded()

      expect(options(name)).toEqual(['None', 'Home Loan (USD)', 'rental income (AUD)', 'Savings (JPY)'])
    },
  )

  it('shows stored rules and the information control', async () => {
    const user = userEvent.setup()
    renderAssets(<Host initial={stored({ incomeAccountId: id(1), incomeDescriptions: ['Rent', 'Bond'] })} />)
    await loaded()

    expect(select('Income Account')).toHaveValue(id(1))
    expect(chips()).toEqual(['Remove Rent', 'Remove Bond'])
    const about = screen.getByRole('button', { name: 'About Income Description(s)' })
    expect(about).toHaveAccessibleDescription(MATCHING_HELP)
  })

  it('adds trimmed descriptions with Enter and removes them', async () => {
    const user = userEvent.setup()
    renderAssets(<Host initial={stored()} />)
    await loaded()

    await user.type(entry(), '  Rent  {Enter}')
    await user.type(entry(), 'Bond{Enter}')
    expect(entry()).toHaveValue('')
    await user.click(screen.getByRole('button', { name: 'Remove Rent' }))

    expect(latest.incomeDescriptions).toEqual(['Bond'])
    expect(entry()).toHaveFocus()
  })

  it.each([
    ['   ', 'Enter a description'],
    ['RENT', 'This description is already in the list'],
    ['x'.repeat(101), 'Enter a description of up to 100 characters'],
    ['Card 4111 1111 1111 1111', 'Remove account and card numbers from the description'],
  ])('refuses %j with an announced message', async (text, message) => {
    const user = userEvent.setup()
    renderAssets(<Host initial={stored({ incomeDescriptions: ['Rent'] })} />)
    await loaded()

    await user.type(entry(), `${text}{Enter}`)

    expect(screen.getByRole('alert')).toHaveTextContent(message)
    expect(entry().getAttribute('aria-describedby')).toContain('asset-income-description-error')
    expect(entry()).toHaveAttribute('aria-invalid', 'true')
    expect(entry()).toHaveValue(text)
    expect(latest.incomeDescriptions).toEqual(['Rent'])
  })

  it('refuses a 21st description', async () => {
    const user = userEvent.setup()
    renderAssets(<Host initial={stored({ incomeDescriptions: Array.from({ length: 20 }, (_, n) => `T${n}`) })} />)
    await loaded()

    await user.type(entry(), 'One more{Enter}')

    expect(screen.getByRole('alert')).toHaveTextContent('Add up to 20 descriptions')
    expect(latest.incomeDescriptions).toHaveLength(20)
  })

  it('shows the note while an expense account is selected, and None clears it', async () => {
    const user = userEvent.setup()
    renderAssets(<Host initial={stored()} />)
    await loaded()

    await user.selectOptions(select('Expense Account'), id(2))
    expect(screen.getByText(EXPENSE_NOTE)).toBeInTheDocument()
    await user.selectOptions(select('Expense Account'), '')

    expect(screen.queryByText(EXPENSE_NOTE)).not.toBeInTheDocument()
    expect(sent().expenseAccountId).toBeNull()
  })

  it('stacks the panels below the small breakpoint', async () => {
    renderAssets(<Host initial={stored()} />)
    await loaded()

    expect(screen.getByRole('group')).toHaveClass('grid', 'sm:grid-cols-2')
    expect(screen.getByRole('group')).not.toHaveClass('grid-cols-2')
  })

  it('disables the selects while accounts load, sending stored ids unchanged', () => {
    vi.mocked(getAccounts).mockReturnValue(new Promise(() => {}))

    renderAssets(<Host initial={stored({ incomeAccountId: id(1), expenseAccountId: id(2) })} />)

    expect(select('Income Account')).toBeDisabled()
    expect(select('Expense Account')).toBeDisabled()
    expect(sent()).toMatchObject({ incomeAccountId: id(1), expenseAccountId: id(2) })
  })

  it('shows a failure in the card and keeps stored ids', async () => {
    vi.mocked(getAccounts).mockRejectedValue(new Error('offline'))

    renderAssets(<Host initial={stored({ incomeAccountId: id(1) })} />)

    expect(await screen.findByText(ACCOUNTS_FAILED_MESSAGE, undefined, { timeout: 5000 })).toBeInTheDocument()
    expect(select('Income Account')).toBeDisabled()
    expect(sent().incomeAccountId).toBe(id(1))
  })

  it('offers only None when there are no accounts', async () => {
    vi.mocked(getAccounts).mockResolvedValue([])

    renderAssets(<Host initial={stored()} />)
    await loaded()

    expect(options('Income Account')).toEqual(['None'])
  })

  it('shows a stored account that is no longer listed as None and sends none', async () => {
    renderAssets(<Host initial={stored({ incomeAccountId: id(99) })} />)
    await loaded()

    expect(select('Income Account')).toHaveValue('')
    expect(sent().incomeAccountId).toBeNull()
  })

  it('disables every control while saving', async () => {
    renderAssets(<Host disabled initial={stored({ incomeDescriptions: ['Rent'] })} />)

    await waitFor(() => expect(options('Income Account')).toHaveLength(4))
    expect(select('Income Account')).toBeDisabled()
    expect(entry()).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Remove Rent' })).toBeDisabled()
  })
})
