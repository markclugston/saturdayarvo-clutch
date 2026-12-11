import { act, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { useUnsavedChanges } from '@/components/unsaved-changes/UnsavedChangesProvider'
import {
  fillForm,
  installFakeApi,
  makeMortgage,
  problem,
  renderWithProviders,
  validValues,
  type FakeServer,
} from './testSupport'
import {
  AccountMortgageDetails,
  MORTGAGE_LOAD_FAILED_MESSAGE,
  SAVED_MESSAGE,
} from './AccountMortgageDetails'
import { mortgagesQueryKey } from './api'

vi.mock('@/lib/api/client', async (importOriginal) => ({
  ...(await importOriginal<typeof import('@/lib/api/client')>()),
  apiRequest: vi.fn(),
  clearCsrfToken: vi.fn(),
}))

const ACCOUNT_ID = '11111111-1111-4111-8111-111111111111'

function setupUser() {
  return userEvent.setup({ delay: null })
}

/** Shows whether the page's unsaved-changes flag is set. */
function DirtyProbe() {
  const { isDirty } = useUnsavedChanges()
  return <p data-testid="dirty">{isDirty ? 'dirty' : 'clean'}</p>
}

function renderDetails() {
  return renderWithProviders(
    <>
      <AccountMortgageDetails accountId={ACCOUNT_ID} />
      <DirtyProbe />
    </>,
  )
}

describe('AccountMortgageDetails', () => {
  let server: FakeServer

  beforeEach(() => {
    vi.resetAllMocks()
    server = installFakeApi([])
  })

  it('shows a loading line, then an empty Mortgage Details card ', async () => {
    const release = server.hold('GET')
    renderDetails()

    expect(screen.getByRole('status')).toHaveTextContent('Loading mortgage details…')
    await act(async () => release())

    expect(await screen.findByRole('heading', { name: 'Mortgage Details' })).toBeInTheDocument()
    expect(screen.getByLabelText('Opening Balance')).toHaveValue('$0')
  })

  it('shows saved details', async () => {
    server.mortgages.push(makeMortgage({ accountId: ACCOUNT_ID, openingBalance: 250000, duration: 120 }))
    renderDetails()

    expect(await screen.findByLabelText('Opening Balance')).toHaveValue('$250,000.00')
    expect(screen.getByLabelText('Duration')).toHaveValue('120')
  })

  it('shows a generic alert with Retry when loading fails', async () => {
    server.failNext('GET', new Error('internal details'))
    const user = setupUser()
    renderDetails()

    const alert = await screen.findByRole('alert')
    expect(alert).toHaveTextContent(MORTGAGE_LOAD_FAILED_MESSAGE)
    expect(alert).not.toHaveTextContent('internal details')

    await user.click(screen.getByRole('button', { name: 'Retry' }))
    expect(await screen.findByRole('heading', { name: 'Mortgage Details' })).toBeInTheDocument()
  })

  it('goes straight to sign-in without an alert when loading returns 401', async () => {
    server.failNext('GET', problem(401))
    const { queryClient } = renderWithProviders(<AccountMortgageDetails accountId={ACCOUNT_ID} />)
    const reset = vi.spyOn(queryClient, 'resetQueries')

    await waitFor(() => expect(reset).toHaveBeenCalledWith({ queryKey: ['session'], exact: true }))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('saving shows the toast and refreshes the Mortgages tab data', async () => {
    const user = setupUser()
    const { queryClient } = renderDetails()
    await screen.findByRole('heading', { name: 'Mortgage Details' })
    const invalidate = vi.spyOn(queryClient, 'invalidateQueries')

    await fillForm(user, validValues)
    expect(screen.getByTestId('dirty')).toHaveTextContent('dirty')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText(SAVED_MESSAGE)).toBeInTheDocument()
    expect(screen.getByTestId('dirty')).toHaveTextContent('clean')
    expect(invalidate).toHaveBeenCalledWith({ queryKey: mortgagesQueryKey })
    expect(server.requests.find((request) => request.method === 'PUT')?.body).toMatchObject({ version: 0 })
  })

  it('a 409 on save offers Reload, which shows the latest details', async () => {
    server.mortgages.push(makeMortgage({ accountId: ACCOUNT_ID, duration: 120, version: 1 }))
    const user = setupUser()
    renderDetails()
    await screen.findByLabelText('Duration')
    // Another session saved first.
    server.mortgages[0] = { ...(server.mortgages[0] as ReturnType<typeof makeMortgage>), duration: 60, version: 2 }

    await user.click(screen.getByRole('button', { name: 'Save' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('changed elsewhere')
    await user.click(screen.getByRole('button', { name: 'Reload' }))

    await waitFor(() => expect(screen.getByLabelText('Duration')).toHaveValue('60'))
  })

  it('a 404 on save says the account no longer exists', async () => {
    server.mortgages.push(makeMortgage({ accountId: ACCOUNT_ID }))
    const user = setupUser()
    renderDetails()
    await screen.findByLabelText('Duration')
    server.failNext('PUT', problem(404))

    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('This account no longer exists.')).toBeInTheDocument()
  })

  it('a 401 on save with unsaved changes asks Stay or Sign In Again; Stay keeps the values', async () => {
    server.mortgages.push(makeMortgage({ accountId: ACCOUNT_ID, duration: 120 }))
    const user = setupUser()
    renderDetails()
    await screen.findByLabelText('Duration')
    await user.type(screen.getByLabelText('Duration'), '5')
    server.failNext('PUT', problem(401))

    await user.click(screen.getByRole('button', { name: 'Save' }))

    const dialog = await screen.findByRole('dialog', { name: 'Your Sign-In Has Expired' })
    await user.click(within(dialog).getByRole('button', { name: 'Stay on This Page' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(screen.getByLabelText('Duration')).toHaveValue('1,205')
  })
})
