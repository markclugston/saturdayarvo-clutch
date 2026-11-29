import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, expect, it, vi } from 'vitest'
import { ToastProvider } from '@/components/ui/toast'
import { ApiError } from '@/lib/api/client'
import { renderWithQueryClient } from '@/test/renderWithQueryClient'
import { deleteCsvFileConfiguration } from './api'
import { DeleteCsvFileConfigurationDialog } from './DeleteCsvFileConfigurationDialog'

vi.mock('./api', () => ({ deleteCsvFileConfiguration: vi.fn() }))

const configuration = { id: '550e8400-e29b-41d4-a716-4466554400a1', name: 'My Bank' }
const everyAccount = { queryKey: ['accountCsvFileConfigurations'] }

function renderDialog() {
  const onClose = vi.fn()
  const onRemoved = vi.fn()
  const rendered = renderWithQueryClient(
    <ToastProvider>
      <DeleteCsvFileConfigurationDialog configuration={configuration} onClose={onClose}
        onRemoved={onRemoved} />
    </ToastProvider>,
  )
  return { ...rendered, onClose, onRemoved, user: userEvent.setup() }
}

beforeEach(() => {
  vi.resetAllMocks()
  vi.mocked(deleteCsvFileConfiguration).mockResolvedValue(undefined)
})

it('names the configuration and says what deleting it does', async () => {
  renderDialog()

  const dialog = screen.getByRole('alertdialog', { name: 'Delete CSV File Configuration' })
  expect(dialog).toHaveAccessibleDescription(
    'This permanently deletes “My Bank”. Accounts using it will need a new selection. This cannot be undone.')
  await waitFor(() => expect(screen.getByRole('button', { name: 'Cancel' })).toHaveFocus())
})

it('deletes, confirms with a toast and refreshes every account’s configurations', async () => {
  const { onRemoved, onClose, queryClient, user } = renderDialog()
  const invalidate = vi.spyOn(queryClient, 'invalidateQueries')

  await user.click(screen.getByRole('button', { name: 'Delete' }))

  await waitFor(() => expect(onRemoved).toHaveBeenCalledOnce())
  expect(deleteCsvFileConfiguration).toHaveBeenCalledWith(configuration.id)
  expect(screen.getByText('“My Bank” was deleted.')).toBeInTheDocument()
  expect(invalidate).toHaveBeenCalledWith(everyAccount)
  expect(onClose).not.toHaveBeenCalled()
})

it('shows progress while deleting', async () => {
  vi.mocked(deleteCsvFileConfiguration).mockReturnValue(new Promise(() => {}))
  const { user } = renderDialog()

  await user.click(screen.getByRole('button', { name: 'Delete' }))

  expect(await screen.findByRole('button', { name: 'Deleting…' })).toBeDisabled()
  expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled()
})

it('changes nothing when cancelled', async () => {
  const { onClose, onRemoved, user } = renderDialog()

  await user.click(screen.getByRole('button', { name: 'Cancel' }))

  expect(onClose).toHaveBeenCalledOnce()
  expect(onRemoved).not.toHaveBeenCalled()
  expect(deleteCsvFileConfiguration).not.toHaveBeenCalled()
})

it('says the configuration is gone, refreshes, and offers only Close', async () => {
  vi.mocked(deleteCsvFileConfiguration).mockRejectedValue(new ApiError(404, {
    errors: { code: ['CsvFileConfigurationUnavailable'] },
  }))
  const { onClose, onRemoved, queryClient, user } = renderDialog()
  const invalidate = vi.spyOn(queryClient, 'invalidateQueries')

  await user.click(screen.getByRole('button', { name: 'Delete' }))

  expect(await screen.findByRole('alert'))
    .toHaveTextContent('This CSV file configuration no longer exists.')
  expect(screen.queryByRole('button', { name: 'Delete' })).not.toBeInTheDocument()
  expect(invalidate).toHaveBeenCalledWith(everyAccount)
  await user.click(screen.getByRole('button', { name: 'Close' }))
  expect(onRemoved).toHaveBeenCalledOnce()
  expect(onClose).not.toHaveBeenCalled()
})

it('reports a failure accessibly and allows another attempt', async () => {
  vi.mocked(deleteCsvFileConfiguration).mockRejectedValueOnce(new ApiError(500, { title: 'Failed' }))
  const { onRemoved, user } = renderDialog()

  await user.click(screen.getByRole('button', { name: 'Delete' }))

  expect(await screen.findByRole('alert')).toHaveTextContent(
    'The CSV file configuration could not be deleted. Please try again.')
  expect(onRemoved).not.toHaveBeenCalled()
  await user.click(screen.getByRole('button', { name: 'Delete' }))
  await waitFor(() => expect(onRemoved).toHaveBeenCalledOnce())
})
