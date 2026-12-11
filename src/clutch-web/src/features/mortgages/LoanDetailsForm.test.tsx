import { act, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { AccountMortgage } from '@/lib/api/schemas'
import { LoanDetailsForm } from './LoanDetailsForm'
import {
  addRates,
  emptyAccountMortgage,
  fillForm,
  installFakeApi,
  makeMortgage,
  problem,
  renderWithProviders,
  setDate,
  toAccountMortgage,
  validValues,
  type FakeServer,
  type FormValues,
} from './testSupport'

vi.mock('@/lib/api/client', async (importOriginal) => ({
  ...(await importOriginal<typeof import('@/lib/api/client')>()),
  apiRequest: vi.fn(),
}))

const ACCOUNT_ID = '11111111-1111-4111-8111-111111111111'

type Handlers = {
  mortgage?: AccountMortgage
  onSaved?: (mortgage: AccountMortgage) => void
  onGone?: () => void
  onUnauthorized?: () => void
  onReload?: () => Promise<AccountMortgage>
}

// No pause between simulated keystrokes. By default user-event waits on a timer after each one, which
// was most of the typing time here and pushed the longest tests past the timeout in a full run.
function setupUser() {
  return userEvent.setup({ delay: null })
}

function renderForm(handlers: Handlers = {}) {
  const mortgage = handlers.mortgage ?? emptyAccountMortgage(ACCOUNT_ID)
  return renderWithProviders(
    <LoanDetailsForm
      accountId={mortgage.accountId}
      mortgage={mortgage}
      onGone={handlers.onGone ?? (() => {})}
      onReload={handlers.onReload ?? (async () => mortgage)}
      onSaved={handlers.onSaved ?? (() => {})}
      onUnauthorized={handlers.onUnauthorized ?? (() => {})}
    />,
  )
}

/** A saved mortgage on an account, in both the list and the account-scoped shape. */
function saved(overrides: Parameters<typeof makeMortgage>[0] = {}) {
  const item = makeMortgage(overrides)
  return { item, mortgage: toAccountMortgage(item) }
}

async function submit(user: ReturnType<typeof userEvent.setup>) {
  await user.click(screen.getByRole('button', { name: 'Save' }))
}

async function openDialog(user: ReturnType<typeof userEvent.setup>) {
  await user.click(screen.getByRole('button', { name: 'Interest Rates' }))
  return screen.findByRole('dialog', { name: 'Interest Rates' })
}

async function closeDialog(user: ReturnType<typeof userEvent.setup>) {
  await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Close' }))
  await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
}

const puts = (server: FakeServer) => server.requests.filter((request) => request.method === 'PUT')

describe('LoanDetailsForm disbursal date lock', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    installFakeApi([])
  })

  it('disables Disbursal Date with a hint while rate changes exist and enables it at zero rows', async () => {
    const user = setupUser()
    renderForm({ mortgage: saved().mortgage })

    const field = screen.getByLabelText('Disbursal Date')
    expect(field).toBeDisabled()
    expect(field).toHaveAccessibleDescription('Delete all interest rate changes to edit the disbursal date')

    const dialog = await openDialog(user)
    for (const remove of within(dialog).getAllByRole('button', { name: /^Remove / }).reverse()) {
      await user.click(remove)
    }
    await closeDialog(user)

    expect(screen.getByLabelText('Disbursal Date')).toBeEnabled()
  })
})

describe('LoanDetailsForm (no details yet)', () => {
  let server: FakeServer

  beforeEach(() => {
    vi.resetAllMocks()
    server = installFakeApi([])
  })

  it('shows the Mortgage Details heading and its fields, without a Name or Mortgage Account', () => {
    renderForm()

    expect(screen.getByRole('heading', { name: 'Mortgage Details' })).toBeInTheDocument()
    for (const label of ['Opening Balance', 'Disbursal Date', 'Duration', 'Payment Frequency']) {
      expect(screen.getByLabelText(label)).toBeInTheDocument()
    }
    expect(screen.queryByLabelText('Name')).not.toBeInTheDocument()
    expect(screen.queryByLabelText('Mortgage Account')).not.toBeInTheDocument()
    expect(screen.getByLabelText('Disbursal Date')).toHaveAttribute('type', 'date')
    expect(within(screen.getByLabelText('Payment Frequency')).getAllByRole('option').map((option) => option.textContent))
      .toEqual(['Choose…', 'Weekly', 'Fortnightly', 'Monthly'])
    expect(screen.queryByRole('button', { name: /^(Delete|Remove)/ })).not.toBeInTheDocument()
  })

  it('shows a black "Interest Rates" button beside Save with no rate rows', () => {
    renderForm()

    const button = screen.getByRole('button', { name: 'Interest Rates' })
    expect(button.className).toContain('bg-secondary-solid')
    expect(screen.queryByText('Current Interest Rate')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Cancel' })).not.toBeInTheDocument()
    expect(screen.queryByLabelText('New Interest Rate')).not.toBeInTheDocument()
  })

  it('disables Interest Rates while saving', async () => {
    const user = setupUser()
    renderForm()
    await fillForm(user, validValues)
    const release = server.hold('PUT')

    await submit(user)
    expect(screen.getByRole('button', { name: 'Interest Rates' })).toBeDisabled()
    await act(async () => release())
  })

  describe('on-screen checks (same messages and first-row-wins order as the API)', () => {
    type Case = [string, FormValues, string, string]
    const cases: Case[] = [
      ['balance zero', { balance: '0' }, 'Opening Balance', 'Enter a opening balance greater than 0'],
      ['balance too large', { balance: '1000000000000' }, 'Opening Balance', 'Enter a opening balance up to 999,999,999,999.99'],
      ['periods zero', { periods: '0' }, 'Duration', 'Enter a whole number of 1 or more'],
      ['periods past 9999', { periods: '3000000000' }, 'Duration', 'The final repayment date would be later than 31 Dec 9999'],
      ['frequency not chosen', { frequency: '' }, 'Payment Frequency', 'Choose Weekly, Fortnightly or Monthly'],
    ]

    it.each(cases)('%s', async (_label, patch, field, message) => {
      const user = setupUser()
      renderForm()
      await fillForm(user, validValues)
      await fillForm(user, patch)
      await submit(user)

      expect(screen.getByLabelText(field)).toHaveAccessibleDescription(message)
      expect(screen.getByLabelText(field)).toHaveAttribute('aria-invalid', 'true')
      expect(puts(server)).toHaveLength(0)
    })

    it('flags a missing or future Disbursal Date before any request is sent', async () => {
      const user = setupUser()
      renderForm()
      await fillForm(user, { ...validValues, rates: undefined })
      setDate('Disbursal Date', '')
      await submit(user)
      expect(screen.getByLabelText('Disbursal Date')).toHaveAccessibleDescription('Enter a valid date')

      const future = new Date()
      future.setDate(future.getDate() + 2)
      const iso = `${future.getFullYear()}-${String(future.getMonth() + 1).padStart(2, '0')}-${String(future.getDate()).padStart(2, '0')}`
      setDate('Disbursal Date', iso)
      await submit(user)
      expect(screen.getByLabelText('Disbursal Date')).toHaveAccessibleDescription('Enter a date that is not in the future')
      expect(puts(server)).toHaveLength(0)
    })
  })

  describe('saving', () => {
    it('shows Saving… and disables Save at once, then reports the saved details with version 1', async () => {
      const onSaved = vi.fn()
      const user = setupUser()
      renderForm({ onSaved })
      await fillForm(user, validValues)
      const release = server.hold('PUT')

      await submit(user)
      expect(screen.getByRole('button', { name: 'Saving…' })).toBeDisabled()
      await act(async () => release())

      await waitFor(() => expect(onSaved).toHaveBeenCalledTimes(1))
      expect(onSaved.mock.calls[0]?.[0]).toMatchObject({ accountId: ACCOUNT_ID, version: 1 })
    })

    it('sends the details and the version 0 of an account without details, with no name', async () => {
      const user = setupUser()
      renderForm()
      await fillForm(user, validValues)
      await submit(user)

      await waitFor(() => expect(puts(server)).toHaveLength(1))
      const request = puts(server)[0]
      expect(request?.path).toBe(`/api/accounts/${ACCOUNT_ID}/mortgage`)
      expect(request?.body).toMatchObject({ version: 0, openingBalance: 500000, duration: 360, paymentFrequency: 'Monthly' })
      expect(request?.body).not.toHaveProperty('name')
      expect(request?.body).not.toHaveProperty('accountId')
    })

    it('shows server field errors with aria-invalid, aria-describedby and an alert summary, keeping values', async () => {
      const user = setupUser()
      renderForm()
      server.failNext('PUT', problem(400, {
        errors: {
          openingBalance: ['Enter a opening balance greater than 0'],
          'interestRateChanges[0].effectiveDate': ['Enter a valid date'],
        },
      }))
      await fillForm(user, validValues)
      await submit(user)

      expect(await screen.findByLabelText('Opening Balance')).toHaveAccessibleDescription('Enter a opening balance greater than 0')
      const summary = screen.getByRole('alert')
      expect(summary).toHaveTextContent('Correct the highlighted fields and try again.')
      expect(screen.getByLabelText('Duration')).toHaveValue('360')
      const dialog = await openDialog(user)
      expect(within(dialog).getAllByRole('row')[1]).toHaveTextContent('Enter a valid date')
    })

    it('shows server row errors in the dialog and points the summary at Interest Rates', async () => {
      const user = setupUser()
      renderForm()
      server.failNext('PUT', problem(400, {
        errors: { 'interestRateChanges[0].newInterestRate': ['Enter an interest rate from 0 to 100'] },
      }))
      await fillForm(user, validValues)
      await submit(user)

      const summary = await screen.findByRole('alert')
      expect(summary).toHaveTextContent('Correct the interest rate changes in Interest Rates and try again.')
      expect(summary).not.toHaveTextContent('Correct the highlighted fields')
      const dialog = await openDialog(user)
      expect(within(dialog).getAllByRole('row')[1]).toHaveTextContent('Enter an interest rate from 0 to 100')
    })

    it('shows a set-level interestRateChanges error in the dialog and the summary, with no "Correct" line', async () => {
      const user = setupUser()
      renderForm()
      server.failNext('PUT', problem(400, {
        errors: { interestRateChanges: ['Add the opening interest rate, effective on the disbursal date'] },
      }))
      await fillForm(user, validValues)
      await submit(user)

      const summary = await screen.findByRole('alert')
      expect(summary).toHaveTextContent('Add the opening interest rate, effective on the disbursal date')
      expect(summary).not.toHaveTextContent('Correct')
      const dialog = await openDialog(user)
      expect(within(dialog).getByRole('alert')).toHaveTextContent('Add the opening interest rate, effective on the disbursal date')
    })

    it.each([
      ['500', problem(500)],
      ['413', problem(413)],
      ['network failure', new TypeError('Failed to fetch')],
    ])('a %s shows a generic alert, keeps values and shows no details', async (_label, error) => {
      const user = setupUser()
      renderForm()
      server.failNext('PUT', error)
      await fillForm(user, validValues)
      await submit(user)

      const alert = await screen.findByRole('alert')
      expect(alert).toHaveTextContent('The mortgage could not be saved. Please try again.')
      expect(alert).not.toHaveTextContent('Failed to fetch')
      expect(screen.getByLabelText('Duration')).toHaveValue('360')
      expect(screen.getByRole('button', { name: 'Save' })).toBeEnabled()
    })

    it('a 404 reports the account gone and a 401 reports the session expired', async () => {
      const onGone = vi.fn()
      const onUnauthorized = vi.fn()
      const user = setupUser()
      renderForm({ onGone, onUnauthorized })
      await fillForm(user, validValues)

      server.failNext('PUT', problem(404))
      await submit(user)
      await waitFor(() => expect(onGone).toHaveBeenCalledTimes(1))

      server.failNext('PUT', problem(401))
      await submit(user)
      await waitFor(() => expect(onUnauthorized).toHaveBeenCalledTimes(1))
    })

  })
})

describe('LoanDetailsForm Duration entry', () => {
  let server: FakeServer

  beforeEach(() => {
    vi.resetAllMocks()
    server = installFakeApi([])
  })

  const duration = () => screen.getByLabelText('Duration')

  it('strips a pasted value to digits, groups it on blur and shows plain digits on focus', async () => {
    const user = setupUser()
    renderForm()

    await user.click(duration())
    await user.paste('1,300 weeks')
    expect(duration()).toHaveValue('1300')

    await user.tab()
    expect(duration()).toHaveValue('1,300')
    expect(duration()).toHaveClass('text-right', 'tabular-nums')
    expect(duration()).toHaveAttribute('inputmode', 'numeric')

    await user.click(duration())
    expect(duration()).toHaveValue('1300')
  })

  it('never displays typed characters other than digits, and drops a pasted fraction', async () => {
    const user = setupUser()
    renderForm()

    await user.type(duration(), '-a$ 1,2%+0')
    expect(duration()).toHaveValue('120')

    await user.clear(duration())
    await user.paste('12.50')
    expect(duration()).toHaveValue('12')

    await user.clear(duration())
    await user.type(duration(), '007')
    await user.tab()
    expect(duration()).toHaveValue('7')
  })

  it('saves the number behind the formatted text', async () => {
    const user = setupUser()
    renderForm()
    await fillForm(user, { ...validValues, periods: '1300' })
    expect(duration()).toHaveValue('1,300')

    await submit(user)

    await waitFor(() => expect(puts(server)[0]?.body).toMatchObject({ duration: 1300 }))
  })

  it('shows a saved Duration grouped', () => {
    renderForm({ mortgage: saved({ duration: 1560 }).mortgage })

    expect(duration()).toHaveValue('1,560')
  })

  it('shows 0 and the existing error when emptied', async () => {
    const user = setupUser()
    renderForm()
    await fillForm(user, validValues)
    await user.clear(duration())
    await user.tab()
    expect(duration()).toHaveValue('0')

    await submit(user)

    expect(duration()).toHaveAccessibleDescription('Enter a whole number of 1 or more')
    expect(duration()).toHaveAttribute('aria-invalid', 'true')
    expect(puts(server)).toHaveLength(0)
  })
})

describe('LoanDetailsForm (saved details)', () => {
  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('loads the saved values and sends the saved version on save', async () => {
    const { item, mortgage } = saved({ version: 3 })
    const server = installFakeApi([item])
    const onSaved = vi.fn()
    const user = setupUser()
    renderForm({ mortgage, onSaved })

    expect(screen.getByLabelText('Opening Balance')).toHaveValue('$500,000.00')
    await user.clear(screen.getByLabelText('Duration'))
    await user.type(screen.getByLabelText('Duration'), '240')
    await submit(user)

    await waitFor(() => expect(onSaved).toHaveBeenCalled())
    expect(puts(server)[0]?.body).toMatchObject({ version: 3, duration: 240 })
    expect(onSaved.mock.calls[0]?.[0]).toMatchObject({ version: 4 })
  })

  describe('background refetch', () => {
    function Refetching({ initial, newer }: { initial: AccountMortgage; newer: AccountMortgage }) {
      const [current, setCurrent] = useState(initial)
      return (
        <>
          <button onClick={() => setCurrent(newer)} type="button">Refetch</button>
          <LoanDetailsForm
            accountId={current.accountId}
            mortgage={current}
            onGone={() => {}}
            onReload={async () => current}
            onSaved={() => {}}
            onUnauthorized={() => {}}
          />
        </>
      )
    }

    it('never re-initialises a dirty form', async () => {
      const { item, mortgage } = saved({ duration: 120 })
      installFakeApi([item])
      const user = setupUser()
      renderWithProviders(<Refetching initial={mortgage} newer={{ ...mortgage, duration: 60, version: 2 }} />)
      await user.type(screen.getByLabelText('Duration'), '5')

      await user.click(screen.getByRole('button', { name: 'Refetch' }))

      expect(screen.getByLabelText('Duration')).toHaveValue('1,205')
    })

    it('does update a clean form', async () => {
      const { item, mortgage } = saved({ duration: 120 })
      installFakeApi([item])
      const user = setupUser()
      renderWithProviders(<Refetching initial={mortgage} newer={{ ...mortgage, duration: 60, version: 2 }} />)

      await user.click(screen.getByRole('button', { name: 'Refetch' }))

      expect(screen.getByLabelText('Duration')).toHaveValue('60')
    })
  })

  it('a 409 shows the conflict alert with Reload; Reload replaces the values with the latest version', async () => {
    const { item, mortgage } = saved({ duration: 120 })
    const server = installFakeApi([item])
    server.failNext('PUT', problem(409, { type: '/problems/mortgage-changed' }))
    const latest = { ...mortgage, duration: 60, version: 2 }
    const onReload = vi.fn(async () => latest)
    const user = setupUser()
    renderForm({ mortgage, onReload })
    await submit(user)

    expect(await screen.findByRole('alert')).toHaveTextContent('This mortgage was changed elsewhere; reload to see the latest')
    await user.click(screen.getByRole('button', { name: 'Reload' }))

    await waitFor(() => expect(screen.getByLabelText('Duration')).toHaveValue('60'))
    expect(screen.queryByRole('button', { name: 'Reload' })).not.toBeInTheDocument()
  })

  describe('interest rate changes through the dialog', () => {
    it.each([1, 60])('shows no rate rows in Details with %i change(s)', (count) => {
      const changes = Array.from({ length: count }, (_, index) => ({
        newInterestRate: 5,
        effectiveDate: `${2000 + Math.floor(index / 12)}-${String((index % 12) + 1).padStart(2, '0')}-01`,
      }))
      renderForm({ mortgage: saved({ interestRateChanges: changes }).mortgage })

      expect(screen.queryByLabelText('New Interest Rate')).not.toBeInTheDocument()
      expect(screen.queryByLabelText('Effective Date')).not.toBeInTheDocument()
      expect(screen.queryByRole('region', { name: 'Interest Rate Changes' })).not.toBeInTheDocument()
      expect(screen.queryAllByRole('button', { name: /^Remove / })).toHaveLength(0)
    })

    it('adds and removes a rate in the dialog without sending anything before Save', async () => {
      const { item, mortgage } = saved()
      const server = installFakeApi([item])
      const user = setupUser()
      renderForm({ mortgage })

      await addRates(user, [['6.5', '2010-01-01']])
      const dialog = await openDialog(user)
      await user.click(within(dialog).getByRole('button', { name: 'Remove 6.50% from 1 Jan 2010' }))
      expect(within(dialog).queryByRole('button', { name: 'Remove 6.50% from 1 Jan 2010' })).not.toBeInTheDocument()
      await closeDialog(user)
      expect(puts(server)).toHaveLength(0)
    })

    it('Save sends the dialog edits', async () => {
      const { item, mortgage } = saved()
      const server = installFakeApi([item])
      const onSaved = vi.fn()
      const user = setupUser()
      renderForm({ mortgage, onSaved })

      await addRates(user, [['6', '2001-01-01']])
      await submit(user)

      await waitFor(() => expect(onSaved).toHaveBeenCalled())
      expect(puts(server)[0]?.body).toMatchObject({
        interestRateChanges: [
          { newInterestRate: 5.25, effectiveDate: '2000-01-01' },
          { newInterestRate: 6, effectiveDate: '2001-01-01' },
        ],
      })
    })

    it('a 409 after dialog edits shows the conflict alert and keeps the edits', async () => {
      const { item, mortgage } = saved()
      const server = installFakeApi([item])
      server.failNext('PUT', problem(409, { type: '/problems/mortgage-changed' }))
      const user = setupUser()
      renderForm({ mortgage })

      await addRates(user, [['6', '2001-01-01']])
      await submit(user)

      expect(await screen.findByRole('alert')).toHaveTextContent('This mortgage was changed elsewhere; reload to see the latest')
      expect(screen.getByRole('button', { name: 'Reload' })).toBeInTheDocument()
    })

    it('removing the opening rate refuses Save and shows the message in the dialog, not beside the form', async () => {
      const { item, mortgage } = saved()
      const server = installFakeApi([item])
      const user = setupUser()
      renderForm({ mortgage })
      let dialog = await openDialog(user)
      await user.click(within(dialog).getByRole('button', { name: 'Remove 5.25% from 1 Jan 2000' }))
      await closeDialog(user)

      await submit(user)

      expect(puts(server)).toHaveLength(0)
      const summary = screen.getByRole('alert')
      expect(summary).toHaveTextContent('Add the opening interest rate, effective on the disbursal date')
      expect(summary).not.toHaveTextContent('Correct')
      const valueGroup = screen.getByRole('button', { name: 'Interest Rates' }).parentElement as HTMLElement
      expect(valueGroup).not.toHaveTextContent('Add the opening')
      dialog = await openDialog(user)
      expect(within(dialog).getByRole('alert')).toHaveTextContent('Add the opening interest rate, effective on the disbursal date')
    })

    it('removes the "add the opening interest rate" message once an opening rate is added', async () => {
      const { item, mortgage } = saved()
      installFakeApi([item])
      const user = setupUser()
      renderForm({ mortgage })
      let dialog = await openDialog(user)
      await user.click(within(dialog).getByRole('button', { name: 'Remove 5.25% from 1 Jan 2000' }))
      await closeDialog(user)
      await submit(user)
      expect(screen.getByRole('alert')).toHaveTextContent('Add the opening interest rate')
      dialog = await openDialog(user)
      expect(within(dialog).getByRole('alert')).toBeInTheDocument()

      await user.type(within(dialog).getByLabelText('New Interest Rate'), '5.25')
      await user.click(within(dialog).getByRole('button', { name: 'Add' }))

      expect(within(dialog).queryByRole('alert')).not.toBeInTheDocument()
      await closeDialog(user)
      expect(screen.queryByText(/Add the opening interest rate/)).not.toBeInTheDocument()
    })
  })
})
