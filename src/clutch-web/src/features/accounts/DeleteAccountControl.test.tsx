import { act, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mortgagesQueryKey, periodBalancesQueryKey } from '@/features/mortgages/api'
import { ApiError } from '@/lib/api/client'
import { renderWithQueryClient } from '@/test/renderWithQueryClient'
import { deleteAccount } from './api'
import { DeleteAccountControl } from './DeleteAccountControl'
import { availableBalancesQueryKey } from './useAvailableBalances'

vi.mock('./api', () => ({ deleteAccount: vi.fn() }))

const account = { id: 'account-id', description: 'Everyday spending' }

function setup() {
  const user = userEvent.setup()
  const onDeleted = vi.fn()
  const rendered = renderWithQueryClient(<DeleteAccountControl account={account} onDeleted={onDeleted} />)
  const trigger = screen.getByRole('button', { name: 'Delete Account' })
  const open = async () => {
    await user.click(trigger)
    return screen.findByRole('alertdialog', { name: 'Delete Account' })
  }
  const confirm = () => user.click(screen.getByRole('button', { name: 'Delete' }))
  return { ...rendered, user, onDeleted, trigger, open, confirm }
}

describe('DeleteAccountControl', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    vi.mocked(deleteAccount).mockResolvedValue(undefined)
  })

  it('is a red button with a hidden trash icon before the words Delete Account', () => {
    const { trigger } = setup()

    expect(trigger).toHaveAttribute('type', 'button')
    expect(trigger).toHaveClass('ml-auto', 'bg-danger-solid')
    expect(trigger.firstElementChild).toHaveAttribute('aria-hidden', 'true')
    expect(trigger).toHaveTextContent('Delete Account')
  })

  it('asks for confirmation, naming everything deleted, and deletes nothing yet', async () => {
    const { open } = setup()

    const dialog = await open()

    expect(dialog).toHaveAccessibleDescription(
      'Delete Everyday spending? This deletes the account and all of its transactions, '
      + 'available balances and import reviews. This cannot be undone.',
    )
    expect(deleteAccount).not.toHaveBeenCalled()
  })

  it.each(['Cancel', 'Escape'])('%s changes nothing and returns focus to Delete Account', async (how) => {
    const { user, open, trigger, onDeleted } = setup()
    await open()

    if (how === 'Escape') {
      await user.keyboard('{Escape}')
    } else {
      await user.click(screen.getByRole('button', { name: 'Cancel' }))
    }

    await waitFor(() => expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument())
    await waitFor(() => expect(trigger).toHaveFocus())
    expect(deleteAccount).not.toHaveBeenCalled()
    expect(onDeleted).not.toHaveBeenCalled()
  })

  it('shows Deleting… and blocks a second submit and dismissal while the request runs', async () => {
    let finish = () => {}
    vi.mocked(deleteAccount).mockImplementation(() => new Promise<void>((resolve) => { finish = resolve }))
    const { user, open, confirm, trigger, onDeleted } = setup()
    await open()

    await confirm()

    expect(screen.getByRole('button', { name: 'Deleting…' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled()
    expect(trigger).toBeDisabled()
    await user.keyboard('{Escape}')
    expect(screen.getByRole('alertdialog')).toBeInTheDocument()
    await act(async () => finish())
    await waitFor(() => expect(onDeleted).toHaveBeenCalledTimes(1))
    expect(deleteAccount).toHaveBeenCalledExactlyOnceWith('account-id')
  })

  it('on success drops the account’s queries, refreshes accounts and mortgages, and reports it', async () => {
    const { queryClient, open, confirm, onDeleted } = setup()
    const gone = [['account', 'account-id'], ['transactions', 'account-id'], [...availableBalancesQueryKey('account-id')]]
    const stale = [['accounts'], [...mortgagesQueryKey], [...periodBalancesQueryKey]]
    for (const key of [...gone, ...stale]) {
      queryClient.setQueryData(key, [])
    }
    await open()

    await confirm()

    await waitFor(() => expect(onDeleted).toHaveBeenCalledTimes(1))
    for (const key of gone) {
      expect(queryClient.getQueryState(key)).toBeUndefined()
    }
    for (const key of stale) {
      expect(queryClient.getQueryState(key)?.isInvalidated).toBe(true)
    }
  })

  it('shows why a 409 refused the delete and allows another try', async () => {
    const detail = 'An import into this account is being processed. Try again when it has finished.'
    vi.mocked(deleteAccount).mockRejectedValue(new ApiError(409, { status: 409, detail }))
    const { open, confirm, onDeleted } = setup()
    await open()

    await confirm()

    expect(await screen.findByRole('alert')).toHaveTextContent(detail)
    expect(screen.getByRole('button', { name: 'Delete' })).toBeEnabled()
    expect(onDeleted).not.toHaveBeenCalled()
  })

  it.each([
    ['a 500', new ApiError(500, { status: 500, detail: 'internal' })],
    ['a network failure', new TypeError('Failed to fetch')],
  ])('shows a generic message after %s', async (_case, error) => {
    vi.mocked(deleteAccount).mockRejectedValue(error)
    const { open, confirm, onDeleted } = setup()
    await open()

    await confirm()

    expect(await screen.findByRole('alert'))
      .toHaveTextContent('The account could not be deleted. Please try again.')
    expect(onDeleted).not.toHaveBeenCalled()
  })

  it('says a 404 account no longer exists, and Close returns to the accounts list', async () => {
    vi.mocked(deleteAccount).mockRejectedValue(new ApiError(404, { status: 404 }))
    const { user, open, confirm, onDeleted } = setup()
    await open()
    await confirm()

    expect(await screen.findByRole('alert')).toHaveTextContent('This account no longer exists.')
    expect(screen.queryByRole('button', { name: 'Delete' })).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Close' }))

    expect(onDeleted).toHaveBeenCalledTimes(1)
  })

  it('returns to sign-in on a 401', async () => {
    vi.mocked(deleteAccount).mockRejectedValue(new ApiError(401, { status: 401 }))
    const { queryClient, open, confirm } = setup()
    queryClient.setQueryData(['accounts'], [])
    await open()

    await confirm()

    await waitFor(() => expect(queryClient.getQueryState(['accounts'])).toBeUndefined())
  })
})
