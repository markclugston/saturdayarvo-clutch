import { act, fireEvent, screen, waitFor } from '@testing-library/react'
import { focusManager, onlineManager } from '@tanstack/react-query'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ToastProvider } from '@/components/ui/toast'
import { getAccount, getCurrencies } from '@/features/accounts/api'
import { ApiError } from '@/lib/api/client'
import type { ImportStatus } from '@/lib/api/schemas'
import { formatCurrencyAmount } from '@/lib/formatCurrencyAmount'
import { renderWithQueryClient } from '@/test/renderWithQueryClient'
import {
  cancelActiveImportReview,
  cancelImportReview,
  confirmImportReview,
  createImportReview,
  deleteImportSetting,
  getAccountImportSettings,
  getImportStatus,
  type ImportMapping,
} from './api'
import { ImportPage } from './ImportPage'

vi.mock('@/features/accounts/api', () => ({
  getAccount: vi.fn(),
  getCurrencies: vi.fn(),
}))

vi.mock('./api', () => ({
  cancelActiveImportReview: vi.fn(),
  cancelImportReview: vi.fn(),
  confirmImportReview: vi.fn(),
  createImportReview: vi.fn(),
  deleteImportSetting: vi.fn(),
  getAccountImportSettings: vi.fn(),
  getImportStatus: vi.fn(),
}))

const account = {
  id: '550e8400-e29b-41d4-a716-446655440000',
  description: 'Everyday spending',
  currencyCode: 'AUD',
  lastSuccessfulImportAtUtc: null,
}

const currency = {
  code: 'AUD',
  minorUnits: 2,
  name: 'Australian Dollar',
  amountFormats: [
    {
      id: 'dot-decimal-comma-grouping',
      decimalSeparator: '.',
      groupSeparator: ',',
      reference: 'CLDR',
      version: '44.0',
    },
    {
      id: 'comma-decimal-dot-grouping',
      decimalSeparator: ',',
      groupSeparator: '.',
      reference: 'CLDR',
      version: '44.0',
    },
  ],
}

const savedMapping: ImportMapping = {
  dateColumn: 0,
  descriptionColumn: 1,
  dateFormat: 'yyyy-MM-dd',
  amountMode: 'Signed',
  signedAmountColumn: 2,
  incomingSign: 'Positive',
  numberFormat: 'dot-decimal-comma-grouping',
}

const bankwest = {
  id: '6f0d8c0e-2b1a-4c55-9d53-0a6b4f0b7a11',
  name: 'Bankwest',
  isSystem: true,
  mapping: {
    dateColumn: 2,
    descriptionColumn: 3,
    dateFormat: 'dd/MM/yyyy',
    amountMode: 'SeparateIncomingOutgoing' as const,
    incomingAmountColumn: 6,
    outgoingAmountColumn: 5,
    numberFormat: 'dot-decimal-comma-grouping',
    balanceColumn: 7,
  },
}
const myBank = {
  id: '550e8400-e29b-41d4-a716-4466554400a1',
  name: 'My Bank',
  isSystem: false,
  mapping: savedMapping,
}
const unreadable = {
  id: '550e8400-e29b-41d4-a716-4466554400a2',
  name: 'Old Bank',
  isSystem: false,
  mapping: null,
}
const nothingRemembered = { rememberedSettingId: null, settings: [bankwest, myBank] }
const remembering = { rememberedSettingId: myBank.id, settings: [bankwest, myBank] }
const signedCsv = 'Date,Description,Amount\n2026-01-15,Market,10.00'

function renderPage(onBack = vi.fn()) {
  return renderWithQueryClient(
    <ToastProvider><ImportPage accountId={account.id} onBack={onBack} /></ToastProvider>,
  )
}

// The header row is read after upload() returns. "Selected file" appears once it has been read, which
// is when the controls that depend on the headers are ready.
async function uploadCsv(user: ReturnType<typeof userEvent.setup>, contents: string) {
  await user.upload(await screen.findByLabelText('CSV File'),
    new File([contents], 'transactions.csv', { type: 'text/csv' }))
  expect(await screen.findByText('Selected file: transactions.csv')).toBeInTheDocument()
}

const picker = () => screen.getByLabelText('Import Setting')
const reviewButton = () => screen.getByRole('button', { name: 'Review Import' })

async function readyPicker(value = '') {
  await waitFor(() => expect(screen.getByRole('option', { name: 'Bankwest' })).toBeInTheDocument())
  await waitFor(() => expect(reviewButton()).toBeEnabled())
  expect(picker()).toHaveValue(value)
}

async function fillNewSettings(user: ReturnType<typeof userEvent.setup>, name = 'New Bank') {
  await user.click(await screen.findByRole('button', { name: 'Enter New Settings' }))
  await user.type(screen.getByLabelText('Setting Name'), name)
  await user.selectOptions(screen.getByLabelText('Transaction Date Column'), '0')
  await user.selectOptions(screen.getByLabelText('Description Column'), '1')
  await user.selectOptions(screen.getByLabelText('Date Format'), 'yyyy-MM-dd')
  await user.selectOptions(screen.getByLabelText('Signed Amount Column'), '2')
  await user.selectOptions(screen.getByLabelText('Incoming Transactions Use'), 'Positive')
  await user.selectOptions(
    screen.getByLabelText('Number Format Used in This File'),
    'dot-decimal-comma-grouping',
  )
}

async function reviewNewSettings(user: ReturnType<typeof userEvent.setup>) {
  await uploadCsv(user, signedCsv)
  await fillNewSettings(user)
  await waitFor(() => expect(reviewButton()).toBeEnabled())
  await user.click(reviewButton())
}

async function showOwnReview(onBack = vi.fn()) {
  vi.mocked(getAccountImportSettings).mockResolvedValue(remembering)
  const rendered = renderPage(onBack)
  const user = userEvent.setup()
  await uploadCsv(user, signedCsv)
  await readyPicker(myBank.id)
  await user.click(reviewButton())
  await waitFor(() => expect(screen.getByRole('button', { name: 'Confirm Import' })).toBeEnabled())
  return { ...rendered, user }
}

describe('ImportPage', () => {
  afterEach(() => {
    focusManager.setFocused(undefined)
    onlineManager.setOnline(true)
  })

  beforeEach(() => {
    vi.resetAllMocks()
    vi.mocked(getAccount).mockResolvedValue(account)
    vi.mocked(getCurrencies).mockResolvedValue([currency])
    vi.mocked(getAccountImportSettings).mockResolvedValue(nothingRemembered)
    vi.mocked(getImportStatus).mockImplementation(async (accountId, watchedId) => watchedId ? ({
      accountId, availability: 'Blocked',
      activeImport: { id: watchedId, stage: 'Preview', canEnd: true, expiresAtUtc: '2027-01-15T14:00:00Z' },
      watchedImport: { id: watchedId, state: 'Ready', expiresAtUtc: '2027-01-15T14:00:00Z' },
    }) : ({
      accountId, availability: 'Available', activeImport: null, watchedImport: null,
    }))
    vi.mocked(createImportReview).mockResolvedValue({
      id: '550e8400-e29b-41d4-a716-446655440002',
      accountId: account.id,
      currencyCode: 'AUD',
      rowCount: 1,
      importRowCount: 1,
      duplicateConfirmationRequired: false,
      expiresAtUtc: '2025-01-15T14:00:00.000Z',
      rows: [{
        sourceRowNumber: 2,
        transactionDate: '2025-01-15',
        description: 'Market',
        amount: '1234.50',
        direction: 'Outgoing',
        isPossibleDuplicate: false,
        isExcluded: false,
      }],
    })
    vi.mocked(cancelImportReview).mockResolvedValue(undefined)
    vi.mocked(cancelActiveImportReview).mockResolvedValue(undefined)
    vi.mocked(confirmImportReview).mockResolvedValue({
      importedCount: 1,
      completedAtUtc: '2025-01-15T13:50:00.000Z',
    })
    vi.mocked(deleteImportSetting).mockResolvedValue(undefined)
  })

  it('checks availability before file selection and never interprets a pending read as available', async () => {
    vi.mocked(getImportStatus).mockReturnValue(new Promise(() => {}))
    renderPage()
    expect(await screen.findByText('Checking Import Availability…')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Choose CSV File' })).toBeDisabled()
    expect(createImportReview).not.toHaveBeenCalled()
  })

  it('shows status errors with Retry and remains blocked until a successful check', async () => {
    vi.mocked(getImportStatus).mockRejectedValueOnce(new Error('Network failed'))
    const user = userEvent.setup()
    renderPage()
    const retry = await screen.findByRole('button', { name: 'Retry Availability Check' })
    expect(screen.getByRole('button', { name: 'Choose CSV File' })).toBeDisabled()
    await user.click(retry)
    await waitFor(() => expect(screen.getByRole('button', { name: 'Choose CSV File' })).toBeEnabled())
    expect(createImportReview).not.toHaveBeenCalled()
  })

  it('surfaces a bounded status timeout without treating it as availability', async () => {
    vi.mocked(getImportStatus).mockImplementation((_accountId, _reviewId, signal) => new Promise((_resolve, reject) => {
      signal?.addEventListener('abort', () => reject(signal.reason), { once: true })
    }))
    renderPage()
    expect(await screen.findByText('Checking Import Availability…')).toBeInTheDocument()
    expect(await screen.findByRole('button', { name: 'Retry Availability Check' }, { timeout: 3500 })).toBeVisible()
    expect(screen.getByRole('button', { name: 'Choose CSV File' })).toBeDisabled()
    expect(createImportReview).not.toHaveBeenCalled()
  })

  it('shows checking feedback while retrying a failed refresh with cached availability', async () => {
    const user = userEvent.setup()
    const { queryClient } = renderPage()
    await waitFor(() => expect(screen.getByRole('button', { name: 'Choose CSV File' })).toBeEnabled())
    vi.mocked(getImportStatus).mockRejectedValueOnce(new Error('Network failed'))
      .mockReturnValueOnce(new Promise(() => {}))
    await act(async () => { await queryClient.invalidateQueries({ queryKey: ['importStatus', account.id] }) })
    await user.click(await screen.findByRole('button', { name: 'Retry Availability Check' }))
    expect(await screen.findByRole('button', { name: 'Checking Import Availability…' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Choose CSV File' })).toBeDisabled()
  })

  it('retains a selected file and validated controls while a background recheck is pending', async () => {
    vi.mocked(getAccountImportSettings).mockResolvedValue(remembering)
    const user = userEvent.setup()
    const { queryClient } = renderPage()
    await waitFor(() => expect(screen.getByRole('button', { name: 'Choose CSV File' })).toBeEnabled())
    let release = () => {}
    vi.mocked(getImportStatus).mockReturnValueOnce(new Promise((resolve) => {
      release = () => resolve({ accountId: account.id, availability: 'Available', activeImport: null, watchedImport: null })
    }))
    act(() => { void queryClient.invalidateQueries({ queryKey: ['importStatus', account.id] }) })
    const file = new File(['Date,Description,Amount\n2026-01-15,Market,10.00'], 'selected.csv', { type: 'text/csv' })
    fireEvent.change(screen.getByLabelText('CSV File'), { target: { files: [file] } })
    expect(await screen.findByText('Selected file: selected.csv')).toBeInTheDocument()
    expect(reviewButton()).toBeEnabled()
    expect(picker()).toHaveValue(myBank.id)
    expect(createImportReview).not.toHaveBeenCalled()
    await act(async () => release())
    await user.click(reviewButton())
    expect(createImportReview).toHaveBeenCalledTimes(1)
  })

  it.each([false, true])('leaves the UI unchanged during an identical periodic check (preview: %s)', async (preview) => {
    const { container, queryClient } = preview
      ? await showOwnReview()
      : renderPage()
    const buttonName = preview ? 'Confirm Import' : 'Choose CSV File'
    const button = await screen.findByRole('button', { name: buttonName })
    await waitFor(() => expect(button).toBeEnabled())
    button.focus()
    const reviewId = '550e8400-e29b-41d4-a716-446655440002'
    const unchanged: ImportStatus = preview ? {
      accountId: account.id, availability: 'Blocked',
      activeImport: { id: reviewId, stage: 'Preview', canEnd: true, expiresAtUtc: '2027-01-15T14:00:00Z' },
      watchedImport: { id: reviewId, state: 'Ready', expiresAtUtc: '2027-01-15T14:00:00Z' },
    } : { accountId: account.id, availability: 'Available', activeImport: null, watchedImport: null }
    let finish = () => {}
    vi.mocked(getImportStatus).mockReturnValueOnce(new Promise((resolve) => {
      finish = () => resolve(unchanged)
    }))
    const requests = vi.mocked(getImportStatus).mock.calls.length
    const mutations: MutationRecord[] = []
    const observer = new MutationObserver((records) => mutations.push(...records))
    observer.observe(container, { attributes: true, childList: true, characterData: true, subtree: true })
    try {
      await waitFor(() => expect(vi.mocked(getImportStatus).mock.calls.length).toBeGreaterThan(requests), { timeout: 3500 })
      expect(button).toBeEnabled()
      expect(button).toHaveFocus()
      expect(screen.queryByText('Checking Import Availability…')).not.toBeInTheDocument()
      await act(async () => finish())
      await waitFor(() => expect(queryClient.isFetching({ queryKey: ['importStatus', account.id] })).toBe(0))
      expect(mutations).toHaveLength(0)
    } finally {
      observer.disconnect()
    }

    vi.mocked(getImportStatus).mockResolvedValue({
      accountId: account.id, availability: 'Blocked',
      activeImport: { id: reviewId, stage: 'Processing', canEnd: false, expiresAtUtc: null },
      watchedImport: preview ? { id: reviewId, state: 'Processing' } : null,
    })
    await act(async () => { await queryClient.invalidateQueries({ queryKey: ['importStatus', account.id] }) })
    await waitFor(() => expect(button).toBeDisabled())
    expect(screen.getByText(preview
      ? 'This import is processing transactions. Wait for it to finish.'
      : 'Another import is processing transactions for this account. Wait for it to finish.')).toBeInTheDocument()
    expect(createImportReview).toHaveBeenCalledTimes(preview ? 1 : 0)
  })

  it.each(['Processing', 'Unknown'] as const)('blocks early without end controls during %s', async (stage) => {
    vi.mocked(getImportStatus).mockResolvedValue({
      accountId: account.id, availability: 'Blocked',
      activeImport: { id: '550e8400-e29b-41d4-a716-446655440002', stage, canEnd: false, expiresAtUtc: null },
      watchedImport: null,
    })
    renderPage()
    expect(await screen.findByText(/Another import is/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Choose CSV File' })).toBeDisabled()
    expect(screen.queryByRole('button', { name: 'End Other Import' })).not.toBeInTheDocument()
    expect(cancelActiveImportReview).not.toHaveBeenCalled()
    expect(createImportReview).not.toHaveBeenCalled()
  })

  it('refreshes a blocked screen automatically without automatically creating an import', async () => {
    vi.mocked(getImportStatus).mockResolvedValueOnce({
      accountId: account.id, availability: 'Blocked',
      activeImport: { id: '550e8400-e29b-41d4-a716-446655440002', stage: 'Processing', canEnd: false, expiresAtUtc: null },
      watchedImport: null,
    })
    renderPage()
    await screen.findByText(/Another import is/)
    await waitFor(() => expect(screen.getByRole('button', { name: 'Choose CSV File' })).toBeEnabled(), { timeout: 5000 })
    expect(createImportReview).not.toHaveBeenCalled()
  })

  it.each(['focus', 'online'])('requires fresh availability after %s restoration', async (kind) => {
    renderPage()
    await waitFor(() => expect(screen.getByRole('button', { name: 'Choose CSV File' })).toBeEnabled())
    const setActive = (active: boolean) => kind === 'focus' ? focusManager.setFocused(active) : onlineManager.setOnline(active)
    act(() => setActive(false))
    vi.mocked(getImportStatus).mockReturnValue(new Promise(() => {}))
    act(() => setActive(true))
    await waitFor(() => expect(vi.mocked(getImportStatus).mock.calls.length).toBeGreaterThanOrEqual(2))
    expect(screen.getByRole('button', { name: 'Choose CSV File' })).toBeDisabled()
  })

  it('rechecks a stale create conflict instead of offering blind cancellation or automatically retrying', async () => {
    vi.mocked(getAccountImportSettings).mockResolvedValue(remembering)
    vi.mocked(createImportReview).mockImplementation(async () => {
      vi.mocked(getImportStatus).mockResolvedValue({
        accountId: account.id, availability: 'Blocked',
        activeImport: { id: '550e8400-e29b-41d4-a716-446655440099', stage: 'Processing', canEnd: false, expiresAtUtc: null },
        watchedImport: null,
      })
      throw new ApiError(409, { errors: { code: ['ConcurrentImport'] } })
    })
    const user = userEvent.setup()
    renderPage()
    await uploadCsv(user, signedCsv)
    await readyPicker(myBank.id)
    await user.click(reviewButton())
    expect(await screen.findByText(/Another import is processing/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Choose CSV File' })).toBeDisabled()
    expect(screen.queryByRole('button', { name: 'Discard active review' })).not.toBeInTheDocument()
    expect(createImportReview).toHaveBeenCalledTimes(1)
  })

  it('ends the displayed preview only on request, then revalidates before enabling a new import', async () => {
    const target = '550e8400-e29b-41d4-a716-446655440099'
    vi.mocked(getImportStatus).mockResolvedValue({
      accountId: account.id, availability: 'Blocked',
      activeImport: { id: target, stage: 'Preview', canEnd: true, expiresAtUtc: '2027-01-15T14:00:00Z' },
      watchedImport: null,
    })
    let releaseCheck = () => {}
    vi.mocked(cancelActiveImportReview).mockImplementation(async () => {
      vi.mocked(getImportStatus).mockReturnValue(new Promise((resolve) => {
        releaseCheck = () => resolve({ accountId: account.id, availability: 'Available', activeImport: null, watchedImport: null })
      }))
    })
    const user = userEvent.setup()
    renderPage()
    const end = await screen.findByRole('button', { name: 'End Other Import' })
    expect(cancelActiveImportReview).not.toHaveBeenCalled()
    await user.click(end)
    await waitFor(() => expect(cancelActiveImportReview).toHaveBeenCalledWith(account.id, target))
    expect(screen.getByRole('button', { name: 'Choose CSV File' })).toBeDisabled()
    await waitFor(() => expect(vi.mocked(getImportStatus).mock.calls.length).toBeGreaterThanOrEqual(2))
    vi.mocked(getImportStatus).mockResolvedValue({ accountId: account.id, availability: 'Available', activeImport: null, watchedImport: null })
    await act(async () => releaseCheck())
    await waitFor(() => expect(screen.getByRole('button', { name: 'Choose CSV File' })).toBeEnabled())
    expect(createImportReview).not.toHaveBeenCalled()
  })

  it('keeps a replacement protected and reports a failed end with a retry path', async () => {
    const target = '550e8400-e29b-41d4-a716-446655440099'
    vi.mocked(getImportStatus).mockResolvedValue({
      accountId: account.id, availability: 'Blocked',
      activeImport: { id: target, stage: 'Preview', canEnd: true, expiresAtUtc: '2027-01-15T14:00:00Z' },
      watchedImport: null,
    })
    vi.mocked(cancelActiveImportReview).mockImplementation(async () => {
      vi.mocked(getImportStatus).mockResolvedValue({
        accountId: account.id, availability: 'Blocked',
        activeImport: { id: '550e8400-e29b-41d4-a716-446655440088', stage: 'Processing', canEnd: false, expiresAtUtc: null },
        watchedImport: null,
      })
      throw new ApiError(409, { detail: 'The import changed. Check its current status.', errors: { code: ['ImportChanged'] } })
    })
    const user = userEvent.setup()
    renderPage()
    await user.click(await screen.findByRole('button', { name: 'End Other Import' }))
    expect(await screen.findByText('The import changed. Check its current status.')).toBeInTheDocument()
    expect(await screen.findByText(/Another import is processing/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'End Other Import' })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Choose CSV File' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Retry Availability Check' })).toBeInTheDocument()
  })

  it('latches the ended notice despite a replacement and stops polling until acknowledgement', async () => {
    const onBack = vi.fn()
    const { user, queryClient } = await showOwnReview(onBack)
    const invalidate = vi.spyOn(queryClient, 'invalidateQueries')
    const watchedId = '550e8400-e29b-41d4-a716-446655440002'
    vi.mocked(getImportStatus).mockResolvedValue({
      accountId: account.id, availability: 'Blocked',
      activeImport: { id: '550e8400-e29b-41d4-a716-446655440099', stage: 'Processing', canEnd: false, expiresAtUtc: null },
      watchedImport: { id: watchedId, state: 'Ended', endedAtUtc: '2026-11-17T09:00:00Z', endedBy: { userId: 'owner', userName: 'owner@example.test' } },
    })
    await act(async () => { await queryClient.invalidateQueries({ queryKey: ['importStatus', account.id] }) })
    expect(await screen.findByRole('dialog', { name: 'Import Ended' })).toHaveTextContent('owner@example.test')
    expect(screen.queryByRole('button', { name: 'Confirm Import' })).not.toBeInTheDocument()
    const reads = vi.mocked(getImportStatus).mock.calls.length
    await act(async () => { await queryClient.invalidateQueries({ queryKey: ['importStatus', account.id] }) })
    expect(getImportStatus).toHaveBeenCalledTimes(reads)
    expect(onBack).not.toHaveBeenCalled()
    await user.click(screen.getByRole('button', { name: 'Return to Transactions' }))
    await waitFor(() => expect(onBack).toHaveBeenCalledOnce())
    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['account', account.id] })
    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['transactions', account.id] })
    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['mortgage-period-balances'] })
    expect(cancelImportReview).not.toHaveBeenCalled()
  })

  it.each(['Expired', 'Unavailable'] as const)('explains %s without an actor and returns without cancellation', async (state) => {
    const onBack = vi.fn()
    const { user, queryClient } = await showOwnReview(onBack)
    vi.mocked(getImportStatus).mockResolvedValue({
      accountId: account.id, availability: 'Available', activeImport: null,
      watchedImport: { id: '550e8400-e29b-41d4-a716-446655440002', state },
    })
    await act(async () => { await queryClient.invalidateQueries({ queryKey: ['importStatus', account.id] }) })
    expect(await screen.findByText(state === 'Expired' ? 'This import preview has expired.' : 'This import preview is no longer available.')).toBeInTheDocument()
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Confirm Import' })).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Return to Transactions' }))
    await waitFor(() => expect(onBack).toHaveBeenCalledOnce())
    expect(cancelImportReview).not.toHaveBeenCalled()
  })

  it('refreshes ImportEndedElsewhere and does not retry confirmation', async () => {
    const { user } = await showOwnReview()
    vi.mocked(confirmImportReview).mockImplementation(async () => {
      vi.mocked(getImportStatus).mockResolvedValue({
        accountId: account.id, availability: 'Available', activeImport: null,
        watchedImport: { id: '550e8400-e29b-41d4-a716-446655440002', state: 'Ended', endedAtUtc: '2026-11-17T09:00:00Z', endedBy: { userId: 'owner', userName: 'owner@example.test' } },
      })
      throw new ApiError(409, { errors: { code: ['ImportEndedElsewhere'] } })
    })
    await user.click(screen.getByRole('button', { name: 'Confirm Import' }))
    expect(await screen.findByRole('dialog', { name: 'Import Ended' })).toBeVisible()
    expect(confirmImportReview).toHaveBeenCalledTimes(1)
  })

  it('explains a protected watched preview after foreground restoration', async () => {
    await showOwnReview()
    act(() => focusManager.setFocused(false))
    vi.mocked(getImportStatus).mockResolvedValue({
      accountId: account.id, availability: 'Blocked',
      activeImport: { id: '550e8400-e29b-41d4-a716-446655440002', stage: 'Processing', canEnd: false, expiresAtUtc: null },
      watchedImport: { id: '550e8400-e29b-41d4-a716-446655440002', state: 'Processing' },
    })
    act(() => focusManager.setFocused(true))
    expect(await screen.findByText('This import is processing transactions. Wait for it to finish.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Confirm Import' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Cancel Review' })).toBeDisabled()
    expect(screen.queryByRole('button', { name: 'End Other Import' })).not.toBeInTheDocument()
    expect(createImportReview).toHaveBeenCalledTimes(1)
    expect(confirmImportReview).not.toHaveBeenCalled()
  })

  it('preserves an unknown confirmation outcome when the watched review is unavailable', async () => {
    const { user } = await showOwnReview()
    vi.mocked(confirmImportReview).mockImplementation(async () => {
      vi.mocked(getImportStatus).mockResolvedValue({
        accountId: account.id, availability: 'Available', activeImport: null,
        watchedImport: { id: '550e8400-e29b-41d4-a716-446655440002', state: 'Unavailable' },
      })
      throw new ApiError(503, {
        detail: 'The import outcome could not be established. Check transactions before trying again.',
        errors: { code: ['ImportOutcomeUnknown'] },
      })
    })
    await user.click(screen.getByRole('button', { name: 'Confirm Import' }))
    expect(await screen.findByText('The import outcome could not be established. Check transactions before trying again.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Confirm Import' })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Return to Transactions' })).toBeEnabled()
    expect(confirmImportReview).toHaveBeenCalledTimes(1)
  })

  it('displays the safe row and field from an import validation error', async () => {
    vi.mocked(createImportReview).mockRejectedValue(new ApiError(400, {
      detail: 'A transaction date does not match the selected date format.',
      errors: { rowNumber: ['2'], field: ['TransactionDate'] },
    }))
    const user = userEvent.setup()
    renderPage()
    await reviewNewSettings(user)

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'A transaction date does not match the selected date format. (Row 2, field: TransactionDate)',
    )
    expect(screen.getByLabelText('Setting Name')).toHaveValue('New Bank')
  })

  it('maps, reviews, and explicitly confirms a CSV import', async () => {
    const user = userEvent.setup()
    renderPage()

    await screen.findByRole('heading', { name: 'Import Transactions' })
    expect(screen.getByRole('button', { name: 'Back to Account' })).toHaveFocus()
    expect(await screen.findByRole('button', { name: 'Choose CSV File' })).toBeInTheDocument()
    await uploadCsv(user, 'Date,Description,Amount\n2025-01-15,Market,-1234.50')
    await fillNewSettings(user)
    await waitFor(() => expect(reviewButton()).toBeEnabled())
    await user.click(reviewButton())

    await waitFor(() =>
      expect(createImportReview).toHaveBeenCalledWith(
        account.id,
        expect.any(File),
        { settingName: 'New Bank', mapping: savedMapping },
      ),
    )
    expect(await screen.findByText('Market')).toBeInTheDocument()
    expect(screen.getByText(formatCurrencyAmount('1234.50', 'AUD'))).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Confirm Import' }))

    await waitFor(() =>
      expect(confirmImportReview).toHaveBeenCalledWith(
        '550e8400-e29b-41d4-a716-446655440002',
        false,
      ),
    )
    expect(await screen.findByText('1 transactions imported successfully.'))
      .toBeInTheDocument()
  })

  describe('saved setting mode', () => {
    it('offers an empty drop-down for an account with no remembered setting', async () => {
      renderPage()
      await readyPicker('')
      expect(screen.queryByRole('button', { name: 'View Setting' })).not.toBeInTheDocument()
      expect(screen.queryByRole('button', { name: 'Delete Setting' })).not.toBeInTheDocument()
      expect(screen.queryByRole('heading', { name: 'Map CSV Columns' })).not.toBeInTheDocument()
    })

    it('reports both missing choices on activation and sends nothing', async () => {
      const user = userEvent.setup()
      renderPage()
      await readyPicker('')
      expect(screen.queryByText('Select an import setting.')).not.toBeInTheDocument()

      await user.click(reviewButton())

      expect(picker()).toHaveAccessibleDescription('Select an import setting.')
      expect(picker()).toHaveAttribute('aria-invalid', 'true')
      expect(screen.getByRole('alert')).toHaveTextContent('Choose a CSV file to import.')
      expect(screen.getByRole('button', { name: 'Choose CSV File' })).toHaveFocus()
      expect(createImportReview).not.toHaveBeenCalled()
    })

    it('requires a setting when only a file is chosen', async () => {
      const user = userEvent.setup()
      renderPage()
      await uploadCsv(user, signedCsv)
      await readyPicker('')

      await user.click(reviewButton())

      expect(picker()).toHaveFocus()
      expect(picker()).toHaveAccessibleDescription('Select an import setting.')
      expect(createImportReview).not.toHaveBeenCalled()
    })

    it('preselects the remembered setting and reviews with only its ID', async () => {
      vi.mocked(getAccountImportSettings).mockResolvedValue(remembering)
      const user = userEvent.setup()
      renderPage()
      await uploadCsv(user, signedCsv)
      await readyPicker(myBank.id)

      await user.click(reviewButton())

      await waitFor(() => expect(createImportReview).toHaveBeenCalledWith(
        account.id, expect.any(File), { settingId: myBank.id },
      ))
    })

    it('reviews with a different setting once it is selected', async () => {
      vi.mocked(getAccountImportSettings).mockResolvedValue({ ...remembering, rememberedSettingId: bankwest.id })
      const user = userEvent.setup()
      renderPage()
      await uploadCsv(user, signedCsv)
      await readyPicker(bankwest.id)

      await user.selectOptions(picker(), myBank.id)
      await user.click(reviewButton())

      await waitFor(() => expect(createImportReview).toHaveBeenCalledWith(
        account.id, expect.any(File), { settingId: myBank.id },
      ))
    })

    it('keeps the selection when a later refresh reports another remembered setting', async () => {
      vi.mocked(getAccountImportSettings).mockResolvedValue(remembering)
      const { queryClient } = renderPage()
      await readyPicker(myBank.id)
      vi.mocked(getAccountImportSettings).mockResolvedValue({ ...remembering, rememberedSettingId: bankwest.id })

      await act(async () => { await queryClient.invalidateQueries({ queryKey: ['accountImportSettings'] }) })

      expect(picker()).toHaveValue(myBank.id)
    })

    it('says when the remembered setting cannot be read and sends nothing', async () => {
      vi.mocked(getAccountImportSettings).mockResolvedValue({
        rememberedSettingId: unreadable.id, settings: [bankwest, unreadable],
      })
      const user = userEvent.setup()
      renderPage()
      await uploadCsv(user, signedCsv)
      await readyPicker(unreadable.id)

      expect(picker()).toHaveAccessibleDescription(
        'This import setting cannot be read. Select another or enter new settings.')
      expect(screen.queryByRole('button', { name: 'View Setting' })).not.toBeInTheDocument()
      expect(screen.getByRole('button', { name: 'Delete Setting' })).toBeInTheDocument()
      await user.click(reviewButton())
      expect(createImportReview).not.toHaveBeenCalled()
    })

    it.each([
      ['a column the file lacks', { ...savedMapping, signedAmountColumn: 3 }],
      ['a balance column the file lacks', { ...savedMapping, balanceColumn: 5 }],
      ['a number format the currency lacks', { ...savedMapping, numberFormat: 'space-grouping' }],
    ])('says when the setting has %s and sends nothing', async (_case, mapping) => {
      vi.mocked(getAccountImportSettings).mockResolvedValue({
        rememberedSettingId: myBank.id, settings: [bankwest, { ...myBank, mapping }],
      })
      const user = userEvent.setup()
      renderPage()
      await uploadCsv(user, signedCsv)
      await readyPicker(myBank.id)

      expect(screen.getByRole('alert')).toHaveTextContent(
        'This setting does not match this file or account currency. Select another or enter new settings.')
      await user.click(reviewButton())
      expect(createImportReview).not.toHaveBeenCalled()
    })

    it('empties the selection and reloads when the setting was deleted elsewhere', async () => {
      vi.mocked(getAccountImportSettings).mockResolvedValue(remembering)
      vi.mocked(createImportReview).mockImplementation(async () => {
        vi.mocked(getAccountImportSettings).mockResolvedValue({ rememberedSettingId: null, settings: [bankwest] })
        throw new ApiError(409, { errors: { code: ['ImportSettingUnavailable'] } })
      })
      const user = userEvent.setup()
      renderPage()
      await uploadCsv(user, signedCsv)
      await readyPicker(myBank.id)

      await user.click(reviewButton())

      await waitFor(() => expect(screen.queryByRole('option', { name: 'My Bank' })).not.toBeInTheDocument())
      expect(picker()).toHaveValue('')
      expect(picker()).toHaveAccessibleDescription(
        'This import setting no longer exists. Select another or enter new settings.')
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    })

    it('shows a server report that the setting cannot be read on the drop-down', async () => {
      vi.mocked(getAccountImportSettings).mockResolvedValue(remembering)
      vi.mocked(createImportReview).mockRejectedValue(new ApiError(409, {
        errors: { code: ['ImportSettingUnreadable'] },
      }))
      const user = userEvent.setup()
      renderPage()
      await uploadCsv(user, signedCsv)
      await readyPicker(myBank.id)

      await user.click(reviewButton())

      await waitFor(() => expect(picker()).toHaveAccessibleDescription(
        'This import setting cannot be read. Select another or enter new settings.'))
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    })

    it.each([
      [{ signedAmountColumn: ['Select a column that is in the file.'], field: ['Columns'] }, false],
      [{ rowNumber: ['2'], field: ['TransactionDate'] }, true],
    ])('says the setting does not match when the server rejects the file: %j', async (errors, namesRow) => {
      vi.mocked(getAccountImportSettings).mockResolvedValue(remembering)
      vi.mocked(createImportReview).mockRejectedValue(new ApiError(400, {
        detail: 'The file value is invalid.', errors,
      }))
      const user = userEvent.setup()
      renderPage()
      await uploadCsv(user, signedCsv)
      await readyPicker(myBank.id)

      await user.click(reviewButton())

      expect(await screen.findByText(
        'This setting does not match this file or account currency. Select another or enter new settings.'))
        .toBeInTheDocument()
      expect(screen.queryByText('The file value is invalid. (Row 2, field: TransactionDate)') !== null)
        .toBe(namesRow)
    })

    it('shows other review failures as the server describes them', async () => {
      vi.mocked(getAccountImportSettings).mockResolvedValue(remembering)
      vi.mocked(createImportReview).mockRejectedValue(new ApiError(400, {
        detail: 'The file does not contain any transaction rows.',
      }))
      const user = userEvent.setup()
      renderPage()
      await uploadCsv(user, signedCsv)
      await readyPicker(myBank.id)

      await user.click(reviewButton())

      expect(await screen.findByRole('alert')).toHaveTextContent(
        'The file does not contain any transaction rows.')
      expect(screen.queryByText(/does not match this file/)).not.toBeInTheDocument()
    })

    it('shows settings progress inside the card while the page is usable', async () => {
      vi.mocked(getAccountImportSettings).mockReturnValue(new Promise(() => {}))
      renderPage()

      expect(await screen.findByText('Loading import settings…')).toHaveAttribute('role', 'status')
      expect(screen.getByRole('button', { name: 'Choose CSV File' })).toBeInTheDocument()
      expect(picker()).toHaveValue('')
      expect(screen.getByRole('button', { name: 'Enter New Settings' })).toBeInTheDocument()
    })

    it('reports a failed load with nothing selected and retries', async () => {
      vi.mocked(getAccountImportSettings).mockRejectedValueOnce(new ApiError(500, { title: 'Failed' }))
        .mockResolvedValue(remembering)
      const user = userEvent.setup()
      renderPage()

      expect(await screen.findByRole('alert')).toHaveTextContent(
        'Saved import settings could not be retrieved. Retry, or enter new settings.')
      expect(picker()).toHaveValue('')
      await user.click(screen.getByRole('button', { name: 'Retry Loading Settings' }))
      await readyPicker(myBank.id)
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    })

    it('refreshes every account’s settings after a successful import', async () => {
      const { user, queryClient } = await showOwnReview()
      const invalidate = vi.spyOn(queryClient, 'invalidateQueries')

      await user.click(screen.getByRole('button', { name: 'Confirm Import' }))

      expect(await screen.findByText('1 transactions imported successfully.')).toBeInTheDocument()
      expect(invalidate).toHaveBeenCalledWith({ queryKey: ['accountImportSettings'] })
    })
  })

  describe('entering new settings', () => {
    it('starts filled in from the selected setting with a blank name, and returns unchanged', async () => {
      vi.mocked(getAccountImportSettings).mockResolvedValue(remembering)
      const user = userEvent.setup()
      renderPage()
      await readyPicker(myBank.id)

      await user.click(screen.getByRole('button', { name: 'Enter New Settings' }))

      expect(screen.getByLabelText('Setting Name')).toHaveValue('')
      expect(screen.getByLabelText('Transaction Date Column')).toHaveValue('0')
      expect(screen.getByLabelText('Date Format')).toHaveValue('yyyy-MM-dd')
      expect(picker()).toHaveValue(myBank.id)
      expect(screen.queryByRole('button', { name: 'View Setting' })).not.toBeInTheDocument()
      expect(screen.queryByRole('button', { name: 'Delete Setting' })).not.toBeInTheDocument()

      await user.click(screen.getByRole('button', { name: 'Use Saved Setting' }))
      expect(screen.queryByLabelText('Setting Name')).not.toBeInTheDocument()
      expect(picker()).toHaveValue(myBank.id)
    })

    it('still preselects the remembered setting after entry mode is left while loading', async () => {
      let release = () => {}
      vi.mocked(getAccountImportSettings).mockReturnValue(new Promise((resolve) => {
        release = () => resolve(remembering)
      }))
      const user = userEvent.setup()
      renderPage()
      await user.click(await screen.findByRole('button', { name: 'Enter New Settings' }))
      await user.click(screen.getByRole('button', { name: 'Use Saved Setting' }))

      await act(async () => release())

      await readyPicker(myBank.id)
    })

    it('starts blank with nothing selected and returns when a setting is chosen', async () => {
      const user = userEvent.setup()
      renderPage()
      await readyPicker('')

      await user.click(screen.getByRole('button', { name: 'Enter New Settings' }))
      expect(screen.getByLabelText('Transaction Date Column')).toHaveValue('')
      expect(screen.getByLabelText('Date Format')).toHaveValue('')

      await user.selectOptions(picker(), bankwest.id)
      expect(screen.queryByLabelText('Setting Name')).not.toBeInTheDocument()
      expect(picker()).toHaveValue(bankwest.id)
    })

    it('keeps edits when a file is chosen and sends the changed values under the new name', async () => {
      vi.mocked(getAccountImportSettings).mockResolvedValue(remembering)
      const user = userEvent.setup()
      renderPage()
      await readyPicker(myBank.id)
      await user.click(screen.getByRole('button', { name: 'Enter New Settings' }))
      expect(reviewButton()).toBeDisabled()
      await user.type(screen.getByLabelText('Setting Name'), 'Changed Bank')
      await user.selectOptions(screen.getByLabelText('Incoming Transactions Use'), 'Positive')

      await uploadCsv(user, signedCsv)
      expect(screen.getByLabelText('Setting Name')).toHaveValue('Changed Bank')
      await waitFor(() => expect(reviewButton()).toBeEnabled())
      await user.click(reviewButton())

      await waitFor(() => expect(createImportReview).toHaveBeenCalledWith(
        account.id, expect.any(File), { settingName: 'Changed Bank', mapping: savedMapping },
      ))
    })

    it('rejects a name already listed before sending it', async () => {
      const user = userEvent.setup()
      renderPage()
      await readyPicker('')
      await uploadCsv(user, signedCsv)
      await fillNewSettings(user, ' bankWEST ')

      await user.click(reviewButton())

      expect(screen.getByLabelText('Setting Name')).toHaveFocus()
      expect(screen.getByLabelText('Setting Name')).toHaveAccessibleDescription(
        'A setting with this name already exists. Enter a different name.')
      expect(createImportReview).not.toHaveBeenCalled()
    })

    it('shows server field errors on their fields and focuses the first', async () => {
      vi.mocked(createImportReview).mockRejectedValue(new ApiError(409, {
        detail: 'A setting with this name already exists. Enter a different name.',
        errors: {
          code: ['ImportSettingNameTaken'],
          settingName: ['A setting with this name already exists. Enter a different name.'],
        },
      }))
      const user = userEvent.setup()
      renderPage()
      await reviewNewSettings(user)

      const name = screen.getByLabelText('Setting Name')
      await waitFor(() => expect(name).toHaveFocus())
      expect(name).toHaveAccessibleDescription(
        'A setting with this name already exists. Enter a different name.')
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    })

    it('survives a settings refetch with what was typed', async () => {
      vi.mocked(getAccountImportSettings).mockRejectedValueOnce(new ApiError(500, { title: 'Failed' }))
        .mockReturnValueOnce(new Promise(() => {}))
      const user = userEvent.setup()
      renderPage()
      await screen.findByRole('button', { name: 'Retry Loading Settings' })
      await user.click(screen.getByRole('button', { name: 'Enter New Settings' }))
      await user.type(screen.getByLabelText('Setting Name'), 'Kept')

      await user.click(screen.getByRole('button', { name: 'Retry Loading Settings' }))

      expect(await screen.findByText('Loading import settings…')).toBeInTheDocument()
      expect(screen.getByLabelText('Setting Name')).toHaveValue('Kept')
    })

    it('explains a name taken at confirmation on the unavailable preview', async () => {
      const user = userEvent.setup()
      renderPage()
      await reviewNewSettings(user)
      await waitFor(() => expect(screen.getByRole('button', { name: 'Confirm Import' })).toBeEnabled())
      vi.mocked(confirmImportReview).mockImplementation(async () => {
        vi.mocked(getImportStatus).mockResolvedValue({
          accountId: account.id, availability: 'Available', activeImport: null,
          watchedImport: { id: '550e8400-e29b-41d4-a716-446655440002', state: 'Unavailable' },
        })
        throw new ApiError(409, {
          detail: 'A setting with this name already exists. Start the import again and enter a different name.',
          errors: { code: ['ImportSettingNameTaken'] },
        })
      })

      await user.click(screen.getByRole('button', { name: 'Confirm Import' }))

      expect(await screen.findByText('This import preview is no longer available.')).toBeInTheDocument()
      expect(screen.getByRole('alert')).toHaveTextContent('A setting with this name already exists.')
    })
  })

  describe('setting details', () => {
    it('shows and hides the selected setting without changing it', async () => {
      vi.mocked(getAccountImportSettings).mockResolvedValue(remembering)
      const user = userEvent.setup()
      renderPage()
      await readyPicker(myBank.id)
      const toggle = screen.getByRole('button', { name: 'View Setting' })
      expect(toggle).toHaveAttribute('aria-expanded', 'false')
      expect(screen.queryByText('Your Setting')).not.toBeInTheDocument()

      await user.click(toggle)

      const hide = screen.getByRole('button', { name: 'Hide Setting' })
      expect(hide).toHaveAttribute('aria-expanded', 'true')
      expect(document.getElementById(hide.getAttribute('aria-controls')!)).toHaveTextContent('Your Setting')
      expect(screen.getByText('Column 3')).toBeInTheDocument()
      expect(picker()).toHaveValue(myBank.id)

      await user.click(hide)
      expect(screen.queryByText('Your Setting')).not.toBeInTheDocument()
    })

    it('follows the selection and names the file’s columns', async () => {
      vi.mocked(getAccountImportSettings).mockResolvedValue(remembering)
      const user = userEvent.setup()
      renderPage()
      await uploadCsv(user, signedCsv)
      await readyPicker(myBank.id)
      await user.click(screen.getByRole('button', { name: 'View Setting' }))
      expect(screen.getByText('3: Amount')).toBeInTheDocument()

      await user.selectOptions(picker(), bankwest.id)

      expect(screen.getByText('System Setting')).toBeInTheDocument()
      expect(screen.getByText('3: Amount')).toBeInTheDocument()
      expect(screen.getByText('8: Not in This File')).toBeInTheDocument()
      await user.selectOptions(picker(), '')
      expect(screen.queryByText('System Setting')).not.toBeInTheDocument()
      expect(screen.queryByRole('button', { name: /Setting$/, expanded: true })).not.toBeInTheDocument()
    })
  })

  describe('deleting a setting', () => {
    it('is offered for a user setting only', async () => {
      const user = userEvent.setup()
      renderPage()
      await readyPicker('')

      await user.selectOptions(picker(), bankwest.id)
      expect(screen.queryByRole('button', { name: 'Delete Setting' })).not.toBeInTheDocument()
      await user.selectOptions(picker(), myBank.id)
      expect(screen.getByRole('button', { name: 'Delete Setting' })).toBeInTheDocument()
    })

    it('empties and focuses the drop-down after deletion and refreshes every account', async () => {
      vi.mocked(getAccountImportSettings).mockResolvedValue(remembering)
      vi.mocked(deleteImportSetting).mockImplementation(async () => {
        vi.mocked(getAccountImportSettings).mockResolvedValue({ rememberedSettingId: null, settings: [bankwest] })
      })
      const user = userEvent.setup()
      const { queryClient } = renderPage()
      const invalidate = vi.spyOn(queryClient, 'invalidateQueries')
      await readyPicker(myBank.id)

      await user.click(screen.getByRole('button', { name: 'Delete Setting' }))
      await user.click(screen.getByRole('button', { name: 'Delete' }))

      expect(await screen.findByText('“My Bank” was deleted.')).toBeInTheDocument()
      await waitFor(() => expect(picker()).toHaveFocus())
      expect(picker()).toHaveValue('')
      expect(screen.queryByRole('option', { name: 'My Bank' })).not.toBeInTheDocument()
      expect(deleteImportSetting).toHaveBeenCalledWith(myBank.id)
      expect(invalidate).toHaveBeenCalledWith({ queryKey: ['accountImportSettings'] })
    })

    it('changes nothing when cancelled', async () => {
      vi.mocked(getAccountImportSettings).mockResolvedValue(remembering)
      const user = userEvent.setup()
      renderPage()
      await readyPicker(myBank.id)

      await user.click(screen.getByRole('button', { name: 'Delete Setting' }))
      await user.click(screen.getByRole('button', { name: 'Cancel' }))

      expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument()
      expect(picker()).toHaveValue(myBank.id)
      expect(deleteImportSetting).not.toHaveBeenCalled()
    })

    it('empties the drop-down after closing a dialog for a setting already gone', async () => {
      vi.mocked(getAccountImportSettings).mockResolvedValue(remembering)
      vi.mocked(deleteImportSetting).mockRejectedValue(new ApiError(404, {
        errors: { code: ['ImportSettingUnavailable'] },
      }))
      const user = userEvent.setup()
      renderPage()
      await readyPicker(myBank.id)

      await user.click(screen.getByRole('button', { name: 'Delete Setting' }))
      await user.click(screen.getByRole('button', { name: 'Delete' }))
      expect(await screen.findByText('This import setting no longer exists.')).toBeInTheDocument()
      await user.click(screen.getByRole('button', { name: 'Close' }))

      await waitFor(() => expect(picker()).toHaveFocus())
      expect(picker()).toHaveValue('')
    })
  })

  it.each([
    { importRowCount: 1, excluded: [false, true] },
    { importRowCount: 0, excluded: [true, true] },
  ])('confirms a review with excluded rows, leaving $importRowCount to import', async ({ importRowCount, excluded }) => {
    vi.mocked(createImportReview).mockResolvedValue({
      id: '550e8400-e29b-41d4-a716-446655440005',
      accountId: account.id,
      currencyCode: 'AUD',
      rowCount: excluded.length,
      importRowCount,
      duplicateConfirmationRequired: false,
      expiresAtUtc: '2025-01-15T14:00:00.000Z',
      rows: excluded.map((isExcluded, index) => ({
        sourceRowNumber: index + 2,
        transactionDate: '2025-01-15',
        description: `Purchase ${index + 1}`,
        amount: '10.00',
        direction: 'Outgoing' as const,
        isPossibleDuplicate: false,
        isExcluded,
      })),
    })
    vi.mocked(confirmImportReview).mockResolvedValue({
      importedCount: importRowCount,
      completedAtUtc: '2025-01-15T13:50:00.000Z',
    })
    const { user } = await showOwnReview()

    expect(screen.getByText(`${importRowCount} transactions will be imported into this account in AUD.`))
      .toBeInTheDocument()
    expect(screen.getAllByText('Will Not Be Imported')).toHaveLength(excluded.filter(Boolean).length)
    expect(screen.queryByRole('checkbox')).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Confirm Import' }))

    expect(await screen.findByText(`${importRowCount} transactions imported successfully.`))
      .toBeInTheDocument()
    expect(confirmImportReview).toHaveBeenCalledWith('550e8400-e29b-41d4-a716-446655440005', false)
  })

  it('requires explicit confirmation to import flagged rows and keeps cancellation available', async () => {
    vi.mocked(createImportReview).mockResolvedValue({
      id: '550e8400-e29b-41d4-a716-446655440003',
      accountId: account.id,
      currencyCode: 'AUD',
      rowCount: 1,
      importRowCount: 1,
      duplicateConfirmationRequired: true,
      expiresAtUtc: '2025-01-15T14:00:00.000Z',
      rows: [{
        sourceRowNumber: 2,
        transactionDate: '2025-01-15',
        description: 'Market',
        amount: '1234.50',
        direction: 'Outgoing',
        isPossibleDuplicate: true,
        isExcluded: false,
      }],
    })

    const user = userEvent.setup()
    renderPage()
    await reviewNewSettings(user)

    expect(await screen.findByText(/Confirming will import these possible duplicates/))
      .toBeInTheDocument()
    const confirmButton = screen.getByRole('button', { name: 'Confirm Import' })
    expect(confirmButton).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Cancel Review' })).toBeEnabled()

    await user.click(screen.getByRole('checkbox', {
      name: 'I reviewed the possible duplicates and want to import them.',
    }))
    expect(confirmButton).toBeEnabled()
    await user.click(confirmButton)
    await waitFor(() =>
      expect(confirmImportReview).toHaveBeenCalledWith(
        '550e8400-e29b-41d4-a716-446655440003',
        true,
      ),
    )
  })

  it('cancels a duplicate review without confirming it', async () => {
    vi.mocked(createImportReview).mockResolvedValue({
      id: '550e8400-e29b-41d4-a716-446655440004',
      accountId: account.id,
      currencyCode: 'AUD',
      rowCount: 1,
      importRowCount: 1,
      duplicateConfirmationRequired: true,
      expiresAtUtc: '2025-01-15T14:00:00.000Z',
      rows: [{
        sourceRowNumber: 2,
        transactionDate: '2025-01-15',
        description: 'Market',
        amount: '1234.50',
        direction: 'Outgoing',
        isPossibleDuplicate: true,
        isExcluded: false,
      }],
    })

    const onBack = vi.fn()
    const user = userEvent.setup()
    renderPage(onBack)
    await reviewNewSettings(user)
    await screen.findByText(/Confirming will import these possible duplicates/)
    await user.click(screen.getByRole('button', { name: 'Cancel Review' }))

    await waitFor(() =>
      expect(cancelImportReview).toHaveBeenCalledWith(
        '550e8400-e29b-41d4-a716-446655440004',
      ),
    )
    expect(onBack).toHaveBeenCalledOnce()
    expect(confirmImportReview).not.toHaveBeenCalled()
  })
})
