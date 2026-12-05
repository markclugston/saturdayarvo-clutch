import { act, fireEvent, screen, waitFor } from '@testing-library/react'
import { focusManager, onlineManager } from '@tanstack/react-query'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ToastProvider } from '@/components/ui/toast'
import { getAccount, getCurrencies } from '@/features/accounts/api'
import { ApiError } from '@/lib/api/client'
import type { AccountCsvFileConfigurations, ImportReview, ImportStatus } from '@/lib/api/schemas'
import { formatCurrencyAmount } from '@/lib/formatCurrencyAmount'
import { renderWithQueryClient } from '@/test/renderWithQueryClient'
import {
  cancelActiveImportReview,
  cancelImportReview,
  confirmImportReview,
  createImportReview,
  deleteCsvFileConfiguration,
  getAccountCsvFileConfigurations,
  getImportUploadLimits,
  getImportStatus,
  type ImportMapping,
} from './api'
import { ImportPage } from './ImportPage'
import { readCsvRows } from './readCsvHeaders'

vi.mock('@/features/accounts/api', () => ({
  getAccount: vi.fn(),
  getCurrencies: vi.fn(),
}))

// The real reader, counted.
vi.mock('./readCsvHeaders', async (importOriginal) => {
  const actual = await importOriginal<typeof import('./readCsvHeaders')>()
  return { ...actual, readCsvRows: vi.fn(actual.readCsvRows) }
})

vi.mock('./api', () => ({
  cancelActiveImportReview: vi.fn(),
  cancelImportReview: vi.fn(),
  confirmImportReview: vi.fn(),
  createImportReview: vi.fn(),
  deleteCsvFileConfiguration: vi.fn(),
  getAccountCsvFileConfigurations: vi.fn(),
  getImportUploadLimits: vi.fn(),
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
}

const bankwest = {
  id: '6f0d8c0e-2b1a-4c55-9d53-0a6b4f0b7a11',
  name: 'Bankwest',
  isSystem: true,
  version: 1,
  mapping: {
    dateColumn: 2,
    descriptionColumn: 3,
    dateFormat: 'dd/MM/yyyy',
    amountMode: 'SeparateIncomingOutgoing' as const,
    incomingAmountColumn: 6,
    outgoingAmountColumn: 5,
    balanceColumn: 7,
  },
}
const myBank = {
  id: '550e8400-e29b-41d4-a716-4466554400a1',
  name: 'My Bank',
  isSystem: false,
  version: 3,
  mapping: savedMapping,
}
const unreadable = {
  id: '550e8400-e29b-41d4-a716-4466554400a2',
  name: 'Old Bank',
  isSystem: false,
  version: 1,
  mapping: null,
}
const savedId = '550e8400-e29b-41d4-a716-4466554400b9'
const nothingRemembered = { rememberedConfigurationId: null, configurations: [bankwest, myBank] }
const remembering = { rememberedConfigurationId: myBank.id, configurations: [bankwest, myBank] }
const rememberingBankwest = { ...remembering, rememberedConfigurationId: bankwest.id }
const everyAccount = { queryKey: ['accountCsvFileConfigurations'] }
const signedCsv = 'Date,Description,Amount\n2026-01-15,Market,10.00'
const limitsOf = (maxFileSizeBytes: number) => ({ maxFileSizeBytes, maxRowsPerImport: 10_000 })
const bankwestCsv = 'BSB,Number,Transaction Date,Narration,Cheque,Debit,Credit,Balance\n'
  + 'x,x,15/01/2025,Market,,12.34,,100.00'

const fileLabel = 'Step 1: Select A CSV File To Import'
const stepTwo = 'Step 2: Select The Configuration of The CSV File'
const saveLabel = 'Save Configuration & Review Import'
const mismatchMessage =
  'This configuration does not match this file or account currency. Change its values or select another configuration.'
const unreadableMessage =
  'This CSV file configuration cannot be read. Select another or enter a new configuration.'
const goneMessage =
  'This CSV file configuration no longer exists. Select another or enter a new configuration.'
const changedMessage =
  'This CSV file configuration was changed elsewhere. Its latest values are shown.'
const takenMessage = 'A configuration with this name already exists. Enter a different name.'

const createdReview: ImportReview = {
  id: '550e8400-e29b-41d4-a716-446655440002',
  accountId: account.id,
  currencyCode: 'AUD',
  rowCount: 1,
  importRowCount: 1,
  duplicateConfirmationRequired: false,
  expiresAtUtc: '2025-01-15T14:00:00.000Z',
  configurationId: myBank.id,
  rows: [{
    sourceRowNumber: 2,
    transactionDate: '2025-01-15',
    description: 'Market',
    amount: '1234.50',
    direction: 'Outgoing',
    isPossibleDuplicate: false,
    isExcluded: false,
  }],
}

type User = ReturnType<typeof userEvent.setup>

function renderPage(onBack = vi.fn()) {
  return renderWithQueryClient(
    <ToastProvider><ImportPage accountId={account.id} onBack={onBack} /></ToastProvider>,
  )
}

const chooseButton = () => screen.getByRole('button', { name: 'Choose CSV File' })
const picker = () => screen.getByLabelText('CSV File Configuration')
const nameBox = () => screen.getByLabelText('Configuration Name')
const field = (label: string) => screen.getByLabelText(label)
const reviewButton = () => screen.getByRole('button', { name: 'Review Import' })
const saveButton = () => screen.getByRole('button', { name: saveLabel })
const panelControls = () => [
  'Configuration Name', 'Transaction Date Column', 'Description Column', 'Date Format',
  'Amount Mapping', 'Balance Column (Optional)',
].map(field)

// The header row is read after upload() returns. "Selected file" appears once it has been read, which
// is when the controls that depend on the headers are ready.
async function uploadCsv(user: User, contents: string, fileName = 'transactions.csv') {
  await waitFor(() => expect(chooseButton()).toBeEnabled())
  await user.upload(screen.getByLabelText(fileLabel),
    new File([contents], fileName, { type: 'text/csv' }))
  expect(await screen.findByText(`Selected file: ${fileName}`)).toBeInTheDocument()
}

/** Waits for the saved configurations, with the given one selected. */
async function listed(value = '') {
  await waitFor(() => expect(screen.getByRole('option', { name: 'Bankwest' })).toBeInTheDocument())
  expect(picker()).toHaveValue(value)
}

/** A rendered page with a signed file chosen and the given list loaded. */
async function pageWithFile(
  list: AccountCsvFileConfigurations = remembering,
  contents = signedCsv,
  onBack = vi.fn(),
) {
  vi.mocked(getAccountCsvFileConfigurations).mockResolvedValue(list)
  const rendered = renderPage(onBack)
  const user = userEvent.setup()
  await uploadCsv(user, contents)
  await listed(list.rememberedConfigurationId ?? '')
  return { ...rendered, user, onBack }
}

async function fillConfiguration(user: User, name = 'New Bank') {
  await user.type(nameBox(), name)
  await user.selectOptions(field('Transaction Date Column'), '0')
  await user.selectOptions(field('Description Column'), '1')
  await user.selectOptions(field('Amount Mapping'), 'Signed')
  await user.selectOptions(field('Signed Amount Column'), '2')
  await user.selectOptions(field('Incoming Transactions Use'), 'Positive')
}

async function rename(user: User, name: string) {
  await user.clear(nameBox())
  await user.type(nameBox(), name)
}

async function reviewNewConfiguration(user: User) {
  await uploadCsv(user, signedCsv)
  await listed()
  await fillConfiguration(user)
  await waitFor(() => expect(saveButton()).toBeEnabled())
  await user.click(saveButton())
}

async function showOwnReview(onBack = vi.fn()) {
  const rendered = await pageWithFile(remembering, signedCsv, onBack)
  await waitFor(() => expect(reviewButton()).toBeEnabled())
  await rendered.user.click(reviewButton())
  await waitFor(() => expect(screen.getByRole('button', { name: 'Confirm Import' })).toBeEnabled())
  return rendered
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
    vi.mocked(getAccountCsvFileConfigurations).mockResolvedValue(nothingRemembered)
    vi.mocked(getImportStatus).mockImplementation(async (accountId, watchedId) => watchedId ? ({
      accountId, availability: 'Blocked',
      activeImport: { id: watchedId, stage: 'Preview', canEnd: true, expiresAtUtc: '2027-01-15T14:00:00Z' },
      watchedImport: { id: watchedId, state: 'Ready', expiresAtUtc: '2027-01-15T14:00:00Z' },
    }) : ({
      accountId, availability: 'Available', activeImport: null, watchedImport: null,
    }))
    vi.mocked(getImportUploadLimits).mockResolvedValue(limitsOf(10 * 1024 * 1024))
    vi.mocked(createImportReview).mockResolvedValue(createdReview)
    vi.mocked(cancelImportReview).mockResolvedValue(undefined)
    vi.mocked(cancelActiveImportReview).mockResolvedValue(undefined)
    vi.mocked(confirmImportReview).mockResolvedValue({
      importedCount: 1,
      completedAtUtc: '2025-01-15T13:50:00.000Z',
    })
    vi.mocked(deleteCsvFileConfiguration).mockResolvedValue(undefined)
  })

  it('checks availability before file selection and never interprets a pending read as available', async () => {
    vi.mocked(getImportStatus).mockReturnValue(new Promise(() => {}))
    renderPage()
    expect(await screen.findByText('Checking Import Availability…')).toBeInTheDocument()
    expect(chooseButton()).toBeDisabled()
    expect(createImportReview).not.toHaveBeenCalled()
  })

  describe('maximum file size', () => {
    const fileOf = (bytes: number) =>
      new File([signedCsv.padEnd(bytes, ' ')], 'transactions.csv', { type: 'text/csv' })

    async function choose(file: File) {
      vi.mocked(getAccountCsvFileConfigurations).mockResolvedValue(remembering)
      const user = userEvent.setup()
      renderPage()
      await waitFor(() => expect(chooseButton()).toBeEnabled())
      await listed(myBank.id)
      await user.upload(screen.getByLabelText(fileLabel), file)
      return user
    }

    it.each([
      [10, 11, 'Choose a file of up to 0.0097 KB'],
      [1_000, 2_000, 'Choose a file of up to 0.97 KB'],
      [10 * 1024, 10 * 1024 + 1, 'Choose a file of up to 10 KB'],
      [1536 * 1024, 2 * 1024 * 1024, 'Choose a file of up to 1.5 MB'],
    ])('with a limit of %i bytes, refuses a %i byte file on the file field', async (limit, size, message) => {
      vi.mocked(getImportUploadLimits).mockResolvedValue(limitsOf(limit))

      const user = await choose(fileOf(size))

      expect(await screen.findByRole('alert')).toHaveTextContent(message)
      const input = screen.getByLabelText(fileLabel)
      expect(input).toHaveAttribute('aria-invalid', 'true')
      expect(input).toHaveAccessibleDescription(expect.stringContaining(message) as unknown as string)
      expect(chooseButton()).toHaveAccessibleDescription(message)
      expect(chooseButton()).toBeEnabled()
      expect(screen.queryByText(/^Selected file/)).not.toBeInTheDocument()
      expect(reviewButton()).toBeDisabled()
      expect(picker()).toBeDisabled()
      await user.click(reviewButton())
      expect(createImportReview).not.toHaveBeenCalled()
    })

    it('accepts a file of exactly the limit', async () => {
      vi.mocked(getImportUploadLimits).mockResolvedValue(limitsOf(1_000))

      await choose(fileOf(1_000))

      expect(await screen.findByText('Selected file: transactions.csv')).toBeInTheDocument()
      await waitFor(() => expect(reviewButton()).toBeEnabled())
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
      expect(screen.getByLabelText(fileLabel)).not.toHaveAttribute('aria-invalid')
    })

    it('clears the error when a smaller file is chosen', async () => {
      vi.mocked(getImportUploadLimits).mockResolvedValue(limitsOf(1_000))
      const user = await choose(fileOf(2_000))
      expect(await screen.findByRole('alert')).toBeInTheDocument()

      await user.upload(screen.getByLabelText(fileLabel),
        new File([signedCsv], 'small.csv', { type: 'text/csv' }))

      expect(await screen.findByText('Selected file: small.csv')).toBeInTheDocument()
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
      expect(chooseButton()).not.toHaveAccessibleDescription()
    })

    it('refuses a file chosen before the limit arrived', async () => {
      let arrive: (limits: ReturnType<typeof limitsOf>) => void = () => {}
      vi.mocked(getImportUploadLimits).mockReturnValue(new Promise((resolve) => { arrive = resolve }))
      await choose(fileOf(2_000))
      await waitFor(() => expect(reviewButton()).toBeEnabled())

      await act(async () => arrive(limitsOf(1_000)))

      expect(await screen.findByRole('alert')).toHaveTextContent('Choose a file of up to 0.97 KB')
      expect(reviewButton()).toBeDisabled()
    })

    it('leaves the size to the server when the limit cannot be read', async () => {
      vi.mocked(getImportUploadLimits).mockRejectedValue(new Error('Network failed'))

      const user = await choose(fileOf(11 * 1024 * 1024))

      expect(await screen.findByText('Selected file: transactions.csv')).toBeInTheDocument()
      await waitFor(() => expect(reviewButton()).toBeEnabled())
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
      await user.click(reviewButton())
      await waitFor(() => expect(createImportReview).toHaveBeenCalled())
    })

    it('reads the limit again on each visit', async () => {
      const { queryClient, unmount } = renderPage()
      await waitFor(() => expect(getImportUploadLimits).toHaveBeenCalledTimes(1))
      unmount()
      await waitFor(() =>
        expect(queryClient.getQueryData(['importUploadLimits'])).toBeUndefined())
    })
  })

  describe('file contents', () => {
    const limits = { maxFileSizeBytes: 10 * 1024 * 1024, maxRowsPerImport: 2 }
    const rows = (...lines: string[]) => ['Date,Description,Amount', ...lines].join('\n')
    const row = '2026-01-15,Market,10.00'
    const badDate = rows(row, '15/01/2026,Market,10.00')
    const badDateMessage =
      'A transaction date does not match the selected date format. (Row 3, field: TransactionDate)'

    beforeEach(() => {
      vi.mocked(getImportUploadLimits).mockResolvedValue(limits)
    })

    async function review(contents: string) {
      const rendered = await pageWithFile(remembering, contents)
      await waitFor(() => expect(reviewButton()).toBeEnabled())
      await rendered.user.click(reviewButton())
      return rendered
    }

    it.each([
      ['too many rows', rows(row, row, row), 'The file exceeds the configured row limit. (Row 4)'],
      ['a date in another format', badDate, badDateMessage],
      ['a card number', rows('2026-01-15,Paid 4111 1111 1111 1111,10.00'),
        'A transaction description must be non-empty, at most 200 characters, and must not contain financial identifiers. (Row 2, field: Description)'],
      ['a stray quote', rows('2026-01-15,Mar"ket,10.00'),
        'The file is malformed or does not match the selected delimiter.'],
      ['no transaction rows', rows(), 'The file does not contain any transaction rows.'],
    ])('refuses %s on the file field without sending it', async (_, contents, message) => {
      await review(contents)

      expect(await screen.findByText(message)).toBeInTheDocument()
      const input = screen.getByLabelText(fileLabel)
      expect(input).toHaveAttribute('aria-invalid', 'true')
      expect(input).toHaveAccessibleDescription(expect.stringContaining(message) as unknown as string)
      expect(chooseButton()).toHaveAccessibleDescription(message)
      expect(screen.getAllByText(message)).toHaveLength(1)
      expect(createImportReview).not.toHaveBeenCalled()
    })

    it('says a saved configuration does not match a file it cannot read', async () => {
      await review(badDate)

      expect(await screen.findByText(mismatchMessage)).toBeInTheDocument()
    })

    it('sends a file the server would accept', async () => {
      await review(rows(row, row))

      await waitFor(() => expect(createImportReview).toHaveBeenCalled())
      expect(screen.queryByText(/does not match|row limit/)).not.toBeInTheDocument()
    })

    it('shows progress while the file is checked and sent', async () => {
      vi.mocked(createImportReview).mockReturnValue(new Promise(() => {}))

      await review(rows(row))

      expect(await screen.findByRole('button', { name: 'Creating Review…' })).toBeDisabled()
    })

    it('leaves the row limit to the server when the limits cannot be read', async () => {
      vi.mocked(getImportUploadLimits).mockRejectedValue(new Error('Network failed'))

      await review(rows(row, row, row))

      await waitFor(() => expect(createImportReview).toHaveBeenCalled())
    })

    it('still checks the contents when the limits cannot be read', async () => {
      vi.mocked(getImportUploadLimits).mockRejectedValue(new Error('Network failed'))

      await review(badDate)

      expect(await screen.findByText(badDateMessage)).toBeInTheDocument()
      expect(createImportReview).not.toHaveBeenCalled()
    })

    it('reads the limits again after refusing a file, in case they changed', async () => {
      vi.mocked(getImportUploadLimits).mockResolvedValueOnce(limits)
        .mockResolvedValue({ ...limits, maxRowsPerImport: 3 })
      const { user } = await review(rows(row, row, row))
      expect(await screen.findByText(/row limit/)).toBeInTheDocument()

      await waitFor(() => expect(getImportUploadLimits).toHaveBeenCalledTimes(2))
      await waitFor(() => expect(reviewButton()).toBeEnabled())
      await user.click(reviewButton())

      await waitFor(() => expect(createImportReview).toHaveBeenCalled())
    })

    it('clears the failure when another file is chosen', async () => {
      const { user } = await review(badDate)
      expect(await screen.findByText(badDateMessage)).toBeInTheDocument()
      await waitFor(() => expect(chooseButton()).toBeEnabled())

      await user.upload(screen.getByLabelText(fileLabel),
        new File([rows(row)], 'good.csv', { type: 'text/csv' }))

      expect(await screen.findByText('Selected file: good.csv')).toBeInTheDocument()
      expect(screen.queryByText(badDateMessage)).not.toBeInTheDocument()
      expect(screen.getByLabelText(fileLabel)).not.toHaveAttribute('aria-invalid')
    })

    it('clears the failure when a value of the configuration changes', async () => {
      const { user } = await review(badDate)
      expect(await screen.findByText(badDateMessage)).toBeInTheDocument()
      await waitFor(() => expect(picker()).toBeEnabled())

      await user.selectOptions(field('Incoming Transactions Use'), 'Negative')

      expect(screen.queryByText(badDateMessage)).not.toBeInTheDocument()
    })

    it('clears the failure when another configuration is selected', async () => {
      const { user } = await review(badDate)
      expect(await screen.findByText(badDateMessage)).toBeInTheDocument()
      await waitFor(() => expect(picker()).toBeEnabled())

      await user.selectOptions(picker(), bankwest.id)

      expect(screen.queryByText(badDateMessage)).not.toBeInTheDocument()
    })

    it('reports a file that cannot be read, without sending it', async () => {
      vi.mocked(getAccountCsvFileConfigurations).mockResolvedValue(remembering)
      const file = new File([rows(row)], 'transactions.csv', { type: 'text/csv' })
      Object.defineProperty(file, 'arrayBuffer', {
        value: () => Promise.reject(new Error('gone')),
      })
      const user = userEvent.setup()
      renderPage()
      await waitFor(() => expect(chooseButton()).toBeEnabled())
      await listed(myBank.id)
      await user.upload(screen.getByLabelText(fileLabel), file)
      await waitFor(() => expect(reviewButton()).toBeEnabled())

      await user.click(reviewButton())

      expect(await screen.findByText('The selected file could not be read.')).toBeInTheDocument()
      expect(createImportReview).not.toHaveBeenCalled()
    })

    it('shows a rejection of the contents by the server on the file field', async () => {
      vi.mocked(createImportReview).mockRejectedValue(new ApiError(400, {
        detail: 'A transaction date does not match the selected date format.',
        errors: { rowNumber: ['2'], field: ['TransactionDate'] },
      }))

      await review(rows(row))

      await waitFor(() => expect(chooseButton()).toHaveAccessibleDescription(
        'A transaction date does not match the selected date format. (Row 2, field: TransactionDate)'))
    })
  })

  it('shows status errors with Retry and remains blocked until a successful check', async () => {
    vi.mocked(getImportStatus).mockRejectedValueOnce(new Error('Network failed'))
    const user = userEvent.setup()
    renderPage()
    const retry = await screen.findByRole('button', { name: 'Retry Availability Check' })
    expect(chooseButton()).toBeDisabled()
    await user.click(retry)
    await waitFor(() => expect(chooseButton()).toBeEnabled())
    expect(createImportReview).not.toHaveBeenCalled()
  })

  it('surfaces a bounded status timeout without treating it as availability', async () => {
    vi.mocked(getImportStatus).mockImplementation((_accountId, _reviewId, signal) => new Promise((_resolve, reject) => {
      signal?.addEventListener('abort', () => reject(signal.reason), { once: true })
    }))
    renderPage()
    expect(await screen.findByText('Checking Import Availability…')).toBeInTheDocument()
    expect(await screen.findByRole('button', { name: 'Retry Availability Check' }, { timeout: 3500 })).toBeVisible()
    expect(chooseButton()).toBeDisabled()
    expect(createImportReview).not.toHaveBeenCalled()
  })

  it('shows checking feedback while retrying a failed refresh with cached availability', async () => {
    const user = userEvent.setup()
    const { queryClient } = renderPage()
    await waitFor(() => expect(chooseButton()).toBeEnabled())
    vi.mocked(getImportStatus).mockRejectedValueOnce(new Error('Network failed'))
      .mockReturnValueOnce(new Promise(() => {}))
    await act(async () => { await queryClient.invalidateQueries({ queryKey: ['importStatus', account.id] }) })
    await user.click(await screen.findByRole('button', { name: 'Retry Availability Check' }))
    expect(await screen.findByRole('button', { name: 'Checking Import Availability…' })).toBeDisabled()
    expect(chooseButton()).toBeDisabled()
  })

  it('retains a selected file and validated controls while a background recheck is pending', async () => {
    vi.mocked(getAccountCsvFileConfigurations).mockResolvedValue(remembering)
    const user = userEvent.setup()
    const { queryClient } = renderPage()
    await waitFor(() => expect(chooseButton()).toBeEnabled())
    let release = () => {}
    vi.mocked(getImportStatus).mockReturnValueOnce(new Promise((resolve) => {
      release = () => resolve({ accountId: account.id, availability: 'Available', activeImport: null, watchedImport: null })
    }))
    act(() => { void queryClient.invalidateQueries({ queryKey: ['importStatus', account.id] }) })
    const file = new File([signedCsv], 'selected.csv', { type: 'text/csv' })
    fireEvent.change(screen.getByLabelText(fileLabel), { target: { files: [file] } })
    expect(await screen.findByText('Selected file: selected.csv')).toBeInTheDocument()
    await listed(myBank.id)
    expect(reviewButton()).toBeEnabled()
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
    // Settled before observing, so a late list response is not read as a change.
    await waitFor(() => expect(queryClient.isFetching()).toBe(0))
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
    expect(chooseButton()).toBeDisabled()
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
    await waitFor(() => expect(chooseButton()).toBeEnabled(), { timeout: 5000 })
    expect(createImportReview).not.toHaveBeenCalled()
  })

  it.each(['focus', 'online'])('requires fresh availability after %s restoration', async (kind) => {
    renderPage()
    await waitFor(() => expect(chooseButton()).toBeEnabled())
    const setActive = (active: boolean) => kind === 'focus' ? focusManager.setFocused(active) : onlineManager.setOnline(active)
    act(() => setActive(false))
    vi.mocked(getImportStatus).mockReturnValue(new Promise(() => {}))
    act(() => setActive(true))
    await waitFor(() => expect(vi.mocked(getImportStatus).mock.calls.length).toBeGreaterThanOrEqual(2))
    expect(chooseButton()).toBeDisabled()
  })

  it('rechecks a stale create conflict instead of offering blind cancellation or automatically retrying', async () => {
    vi.mocked(createImportReview).mockImplementation(async () => {
      vi.mocked(getImportStatus).mockResolvedValue({
        accountId: account.id, availability: 'Blocked',
        activeImport: { id: '550e8400-e29b-41d4-a716-446655440099', stage: 'Processing', canEnd: false, expiresAtUtc: null },
        watchedImport: null,
      })
      throw new ApiError(409, { errors: { code: ['ConcurrentImport'] } })
    })
    const { user } = await pageWithFile()
    await waitFor(() => expect(reviewButton()).toBeEnabled())
    await user.click(reviewButton())
    expect(await screen.findByText(/Another import is processing/)).toBeInTheDocument()
    expect(chooseButton()).toBeDisabled()
    await waitFor(() => expect(reviewButton()).toBeDisabled())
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
    expect(chooseButton()).toBeDisabled()
    await waitFor(() => expect(vi.mocked(getImportStatus).mock.calls.length).toBeGreaterThanOrEqual(2))
    vi.mocked(getImportStatus).mockResolvedValue({ accountId: account.id, availability: 'Available', activeImport: null, watchedImport: null })
    await act(async () => releaseCheck())
    await waitFor(() => expect(chooseButton()).toBeEnabled())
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
    expect(chooseButton()).toBeDisabled()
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
    await reviewNewConfiguration(user)

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'A transaction date does not match the selected date format. (Row 2, field: TransactionDate)',
    )
    expect(nameBox()).toHaveValue('New Bank')
  })

  it('maps, saves, reviews, and explicitly confirms a CSV import', async () => {
    vi.mocked(createImportReview).mockResolvedValue({ ...createdReview, configurationId: savedId })
    const user = userEvent.setup()
    const { queryClient } = renderPage()
    const invalidate = vi.spyOn(queryClient, 'invalidateQueries')

    await screen.findByRole('heading', { name: 'Import Transactions' })
    expect(screen.getByRole('button', { name: 'Back to Account' })).toHaveFocus()
    await uploadCsv(user, 'Date,Description,Amount\n2025-01-15,Market,-1234.50')
    await listed()
    await fillConfiguration(user)
    await waitFor(() => expect(saveButton()).toBeEnabled())
    await user.click(saveButton())

    await waitFor(() =>
      expect(createImportReview).toHaveBeenCalledWith(
        account.id,
        expect.any(File),
        { configurationName: 'New Bank', mapping: savedMapping },
      ),
    )
    expect(await screen.findByText('Market')).toBeInTheDocument()
    expect(screen.getByText(formatCurrencyAmount('1234.50', 'AUD'))).toBeInTheDocument()
    expect(invalidate).toHaveBeenCalledWith(everyAccount)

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

  describe('two guided steps', () => {
    it('heads the file section as step 1 and the configuration as step 2, above its drop-down', async () => {
      renderPage()
      await listed()

      expect(screen.getByRole('heading', { name: fileLabel })).toBeInTheDocument()
      expect(screen.getByLabelText(fileLabel)).toHaveAttribute('type', 'file')
      const heading = screen.getByRole('heading', { name: stepTwo })
      expect(heading.compareDocumentPosition(picker()) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
      expect(screen.queryByText('CSV File')).not.toBeInTheDocument()
    })

    it('disables the drop-down, every panel value and the button before a file is chosen', async () => {
      renderPage()
      await listed()
      await waitFor(() => expect(chooseButton()).toBeEnabled())

      expect(picker()).toBeDisabled()
      for (const control of panelControls()) {
        expect(control).toBeDisabled()
      }
      expect(saveButton()).toBeDisabled()
    })

    it('shows the remembered configuration, disabled, before a file is chosen', async () => {
      vi.mocked(getAccountCsvFileConfigurations).mockResolvedValue(remembering)
      renderPage()
      await listed(myBank.id)

      expect(nameBox()).toHaveValue('My Bank')
      expect(nameBox()).toBeDisabled()
      expect(field('Signed Amount Column')).toHaveValue('2')
      expect(field('Signed Amount Column')).toBeDisabled()
      expect(screen.getByRole('button', { name: 'Delete Configuration' })).toBeDisabled()
      expect(reviewButton()).toBeDisabled()
    })

    it('enables the inputs once the header row has been read', async () => {
      await pageWithFile(nothingRemembered)

      expect(picker()).toBeEnabled()
      for (const control of panelControls()) {
        expect(control).toBeEnabled()
      }
    })

    it('enables the button only once step 2 is complete', async () => {
      const { user } = await pageWithFile(nothingRemembered)
      await waitFor(() => expect(chooseButton()).toBeEnabled())
      expect(saveButton()).toBeDisabled()

      await fillConfiguration(user)
      await waitFor(() => expect(saveButton()).toBeEnabled())

      await user.clear(nameBox())
      expect(saveButton()).toBeDisabled()
      await user.type(nameBox(), '   ')
      expect(saveButton()).toBeDisabled()
      await user.type(nameBox(), 'Bank')
      await user.selectOptions(field('Signed Amount Column'), '')
      expect(saveButton()).toBeDisabled()
      expect(createImportReview).not.toHaveBeenCalled()
    })

    it('keeps the button disabled while another import is active', async () => {
      vi.mocked(getAccountCsvFileConfigurations).mockResolvedValue(remembering)
      const user = userEvent.setup()
      const { queryClient } = renderPage()
      await uploadCsv(user, signedCsv)
      await listed(myBank.id)
      await waitFor(() => expect(reviewButton()).toBeEnabled())
      vi.mocked(getImportStatus).mockResolvedValue({
        accountId: account.id, availability: 'Blocked',
        activeImport: { id: '550e8400-e29b-41d4-a716-446655440099', stage: 'Processing', canEnd: false, expiresAtUtc: null },
        watchedImport: null,
      })

      await act(async () => { await queryClient.invalidateQueries({ queryKey: ['importStatus', account.id] }) })

      await waitFor(() => expect(reviewButton()).toBeDisabled())
    })

    it.each([
      ['removed', undefined],
      ['replaced by one that cannot be read', new File([''], 'empty.csv', { type: 'text/csv' })],
    ])('disables the inputs and button again when the file is %s', async (_case, next) => {
      await pageWithFile()
      await waitFor(() => expect(reviewButton()).toBeEnabled())

      fireEvent.change(screen.getByLabelText(fileLabel), { target: { files: next ? [next] : [] } })

      await waitFor(() => expect(picker()).toBeDisabled())
      if (next) {
        expect(await screen.findByRole('alert'))
          .toHaveTextContent('The file does not contain a header row.')
      }
      expect(nameBox()).toBeDisabled()
      expect(reviewButton()).toBeDisabled()
      expect(screen.queryByText(/^Selected file:/)).not.toBeInTheDocument()
    })

    it.each([
      ['unchanged', 'Creating Review…', false],
      ['changed', 'Saving & Creating Review…', true],
    ])('shows progress and disables the inputs while a %s review is created', async (_case, label, change) => {
      vi.mocked(createImportReview).mockReturnValue(new Promise(() => {}))
      const { user } = await pageWithFile()
      if (change) {
        await rename(user, 'Renamed')
      }
      const button = change ? saveButton() : reviewButton()
      await waitFor(() => expect(button).toBeEnabled())

      await user.click(button)

      expect(await screen.findByRole('button', { name: label })).toBeDisabled()
      expect(picker()).toBeDisabled()
      expect(nameBox()).toBeDisabled()
      expect(screen.getByRole('button', { name: 'Delete Configuration' })).toBeDisabled()
    })
  })

  describe('configuration panel', () => {
    it('is always shown, with no button to view, hide or enter a configuration', async () => {
      renderPage()
      await listed()

      expect(nameBox()).toBeInTheDocument()
      expect(screen.queryByRole('button', { name: /^(View|Hide|Enter|Use)\b/ })).not.toBeInTheDocument()
    })

    it('is blank when nothing is selected', async () => {
      renderPage()
      await listed()

      for (const control of panelControls()) {
        expect(control).toHaveValue(control.id === 'import-date-format' ? 'Not Determined Yet' : '')
      }
      expect(screen.queryByText(/^(System|Your) Configuration$/)).not.toBeInTheDocument()
    })

    it('shows the selected configuration’s name and values in the entry controls', async () => {
      const user = userEvent.setup()
      renderPage()
      await uploadCsv(user, signedCsv)
      await listed()

      await user.selectOptions(picker(), bankwest.id)

      expect(nameBox()).toHaveValue('Bankwest')
      expect(field('Transaction Date Column')).toHaveValue('2')
      expect(field('Date Format')).toHaveValue('Day/Month/Year (DD/MM/YYYY)')
      expect(field('Amount Mapping')).toHaveValue('SeparateIncomingOutgoing')
      expect(field('Incoming Amount Column')).toHaveValue('6')
      expect(field('Balance Column (Optional)')).toHaveValue('7')
      expect(screen.getByText('System Configuration')).toBeInTheDocument()

      await user.selectOptions(picker(), myBank.id)
      expect(nameBox()).toHaveValue('My Bank')
      expect(field('Signed Amount Column')).toHaveValue('2')
      expect(screen.queryByLabelText('Incoming Amount Column')).not.toBeInTheDocument()
      expect(screen.getByText('Your Configuration')).toBeInTheDocument()
    })

    it('shows column numbers without a file and the file’s column names with one', async () => {
      vi.mocked(getAccountCsvFileConfigurations).mockResolvedValue(remembering)
      const user = userEvent.setup()
      renderPage()
      await listed(myBank.id)
      expect(field('Signed Amount Column')).toHaveDisplayValue('Column 3')

      await uploadCsv(user, signedCsv)

      expect(field('Signed Amount Column')).toHaveDisplayValue('3: Amount')
    })

    it('keeps changes when a new file is chosen and checks them against it', async () => {
      const { user } = await pageWithFile()
      await rename(user, 'Kept')

      await uploadCsv(user, 'Posted,Details,Value\n2026-01-15,Market,10.00', 'second.csv')

      expect(nameBox()).toHaveValue('Kept')
      expect(field('Signed Amount Column')).toHaveDisplayValue('3: Value')
      await waitFor(() => expect(saveButton()).toBeEnabled())
    })

    it('fills only the name of a configuration that cannot be read, and says so', async () => {
      await pageWithFile({ rememberedConfigurationId: unreadable.id, configurations: [bankwest, unreadable] })

      expect(picker()).toHaveAccessibleDescription(unreadableMessage)
      expect(nameBox()).toHaveValue('Old Bank')
      expect(field('Date Format')).toHaveValue('Not Determined Yet')
      expect(screen.getByRole('button', { name: 'Delete Configuration' })).toBeEnabled()
      expect(reviewButton()).toBeDisabled()
    })

    it('keeps the selection when a later refresh reports another remembered configuration', async () => {
      vi.mocked(getAccountCsvFileConfigurations).mockResolvedValue(remembering)
      const { queryClient } = renderPage()
      await listed(myBank.id)
      vi.mocked(getAccountCsvFileConfigurations).mockResolvedValue(rememberingBankwest)

      await act(async () => { await queryClient.invalidateQueries(everyAccount) })

      expect(picker()).toHaveValue(myBank.id)
    })

    it('shows loading progress inside the card while the page is usable', async () => {
      vi.mocked(getAccountCsvFileConfigurations).mockReturnValue(new Promise(() => {}))
      renderPage()

      expect(await screen.findByText('Loading CSV file configurations…')).toHaveAttribute('role', 'status')
      expect(chooseButton()).toBeInTheDocument()
      expect(picker()).toHaveValue('')
      expect(nameBox()).toHaveValue('')
    })

    it('starts blank after a failed load and retries', async () => {
      vi.mocked(getAccountCsvFileConfigurations).mockRejectedValueOnce(new ApiError(500, { title: 'Failed' }))
        .mockResolvedValue(remembering)
      const user = userEvent.setup()
      renderPage()

      expect(await screen.findByRole('alert')).toHaveTextContent(
        'Saved CSV file configurations could not be retrieved. Retry, or enter a new configuration.')
      expect(picker()).toHaveValue('')
      expect(nameBox()).toHaveValue('')
      await user.click(screen.getByRole('button', { name: 'Retry Loading Configurations' }))
      await listed(myBank.id)
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    })

    it('keeps a configuration entered after a failed load as a new one when the retry succeeds', async () => {
      vi.mocked(getAccountCsvFileConfigurations).mockRejectedValueOnce(new ApiError(500, { title: 'Failed' }))
        .mockResolvedValue(remembering)
      const user = userEvent.setup()
      renderPage()
      await screen.findByRole('button', { name: 'Retry Loading Configurations' })
      await uploadCsv(user, signedCsv)
      await fillConfiguration(user, 'Typed')

      await user.click(screen.getByRole('button', { name: 'Retry Loading Configurations' }))
      await listed('')
      expect(nameBox()).toHaveValue('Typed')
      await waitFor(() => expect(saveButton()).toBeEnabled())
      await user.click(saveButton())

      await waitFor(() => expect(createImportReview).toHaveBeenCalledWith(
        account.id, expect.any(File), { configurationName: 'Typed', mapping: savedMapping },
      ))
    })

    it('blanks the drop-down and panel when the selected configuration disappears', async () => {
      const { user, queryClient } = await pageWithFile()
      await rename(user, 'Half Typed')
      vi.mocked(getAccountCsvFileConfigurations).mockResolvedValue({
        rememberedConfigurationId: null, configurations: [bankwest],
      })

      await act(async () => { await queryClient.invalidateQueries(everyAccount) })

      await waitFor(() => expect(picker()).toHaveValue(''))
      expect(nameBox()).toHaveValue('')
      expect(picker()).toHaveAccessibleDescription(goneMessage)
    })

    it('refreshes every account’s configurations after a successful import', async () => {
      const { user, queryClient } = await showOwnReview()
      const invalidate = vi.spyOn(queryClient, 'invalidateQueries')

      await user.click(screen.getByRole('button', { name: 'Confirm Import' }))

      expect(await screen.findByText('1 transactions imported successfully.')).toBeInTheDocument()
      expect(invalidate).toHaveBeenCalledWith(everyAccount)
    })
  })

  describe('saving a changed configuration', () => {
    it('reviews an unchanged configuration by its ID only', async () => {
      const { user, queryClient } = await pageWithFile()
      const invalidate = vi.spyOn(queryClient, 'invalidateQueries')
      await waitFor(() => expect(reviewButton()).toBeEnabled())

      await user.click(reviewButton())

      await waitFor(() => expect(createImportReview).toHaveBeenCalledWith(
        account.id, expect.any(File), { configurationId: myBank.id },
      ))
      expect(await screen.findByText('Market')).toBeInTheDocument()
      expect(invalidate).not.toHaveBeenCalledWith(everyAccount)
    })

    it('reviews with a different configuration once it is selected', async () => {
      const { user } = await pageWithFile(rememberingBankwest, signedCsv)

      await user.selectOptions(picker(), myBank.id)
      await waitFor(() => expect(reviewButton()).toBeEnabled())
      await user.click(reviewButton())

      await waitFor(() => expect(createImportReview).toHaveBeenCalledWith(
        account.id, expect.any(File), { configurationId: myBank.id },
      ))
    })

    it.each([
      ['the name', async (user: User) => rename(user, 'My Bank 2')],
      ['the name’s letter case', async (user: User) => rename(user, 'my bank')],
      ['a value', async (user: User) =>
        user.selectOptions(field('Incoming Transactions Use'), 'Negative')],
      ['the balance column', async (user: User) => user.selectOptions(field('Balance Column (Optional)'), '1')],
    ])('offers to save once %s changes', async (_case, change) => {
      const { user } = await pageWithFile()
      expect(reviewButton()).toBeInTheDocument()

      await change(user)

      expect(saveButton()).toBeInTheDocument()
      expect(screen.queryByRole('button', { name: 'Review Import' })).not.toBeInTheDocument()
    })

    it('offers a plain review again once the exact name and values are restored', async () => {
      const { user } = await pageWithFile()

      await rename(user, 'My Bank 2')
      await user.selectOptions(field('Incoming Transactions Use'), 'Negative')
      await rename(user, 'My Bank')
      expect(saveButton()).toBeInTheDocument()
      await user.selectOptions(field('Incoming Transactions Use'), 'Positive')

      expect(reviewButton()).toBeInTheDocument()
    })

    it('ignores spaces around the name and values the chosen layout hides', async () => {
      const { user } = await pageWithFile()

      await user.type(nameBox(), '  ')
      expect(nameBox()).toHaveValue('My Bank  ')
      await user.selectOptions(field('Amount Mapping'), 'SeparateIncomingOutgoing')
      await user.selectOptions(field('Incoming Amount Column'), '2')
      await user.selectOptions(field('Amount Mapping'), 'Signed')

      expect(reviewButton()).toBeInTheDocument()
    })

    it('offers to save, enabled, once a name and values are entered with nothing selected', async () => {
      const { user } = await pageWithFile(nothingRemembered)

      await fillConfiguration(user)

      await waitFor(() => expect(saveButton()).toBeEnabled())
    })

    it('creates a new configuration from a changed system configuration under a new name', async () => {
      const { user } = await pageWithFile(
        rememberingBankwest, bankwestCsv)

      await rename(user, '  Bankwest Credit ')
      await user.selectOptions(field('Balance Column (Optional)'), '')
      await waitFor(() => expect(saveButton()).toBeEnabled())
      await user.click(saveButton())

      await waitFor(() => expect(createImportReview).toHaveBeenCalledWith(
        account.id, expect.any(File), {
          configurationId: bankwest.id,
          configurationName: 'Bankwest Credit',
          mapping: { ...bankwest.mapping, balanceColumn: undefined },
        },
      ))
    })

    it('says a changed system configuration needs a new name', async () => {
      const { user } = await pageWithFile(rememberingBankwest, bankwestCsv)
      await user.selectOptions(field('Balance Column (Optional)'), '')
      await waitFor(() => expect(saveButton()).toBeEnabled())

      await user.click(saveButton())

      expect(nameBox()).toHaveFocus()
      expect(nameBox()).toHaveAccessibleDescription(takenMessage)
      expect(createImportReview).not.toHaveBeenCalled()
    })

    it('updates a changed user configuration in place, naming the version it was changed from', async () => {
      const { user } = await pageWithFile()
      await user.selectOptions(field('Incoming Transactions Use'), 'Negative')
      await waitFor(() => expect(saveButton()).toBeEnabled())

      await user.click(saveButton())

      await waitFor(() => expect(createImportReview).toHaveBeenCalledWith(
        account.id, expect.any(File), {
          configurationId: myBank.id,
          configurationVersion: 3,
          configurationName: 'My Bank',
          mapping: { ...savedMapping, incomingSign: 'Negative' },
        },
      ))
    })

    it('sends the version the changes started from, not one refreshed since', async () => {
      const { user, queryClient } = await pageWithFile()
      await rename(user, 'My Bank 2')
      vi.mocked(getAccountCsvFileConfigurations).mockResolvedValue({
        ...remembering,
        configurations: [bankwest, { ...myBank, version: 4, name: 'Changed Elsewhere' }],
      })
      await act(async () => { await queryClient.invalidateQueries(everyAccount) })
      expect(nameBox()).toHaveValue('My Bank 2')
      await waitFor(() => expect(saveButton()).toBeEnabled())

      await user.click(saveButton())

      await waitFor(() => expect(createImportReview).toHaveBeenCalledWith(
        account.id, expect.any(File),
        expect.objectContaining({ configurationVersion: 3 }),
      ))
    })

    it('lists and selects the saved configuration for every account', async () => {
      const saved = { ...myBank, id: savedId, name: 'Fresh', version: 1 }
      vi.mocked(createImportReview).mockImplementation(async () => {
        vi.mocked(getAccountCsvFileConfigurations).mockResolvedValue({
          rememberedConfigurationId: null, configurations: [bankwest, saved, myBank],
        })
        return { ...createdReview, configurationId: savedId }
      })
      const { user, queryClient } = await pageWithFile(nothingRemembered)
      const invalidate = vi.spyOn(queryClient, 'invalidateQueries')
      await fillConfiguration(user, 'Fresh')
      await waitFor(() => expect(saveButton()).toBeEnabled())

      await user.click(saveButton())

      expect(await screen.findByRole('button', { name: 'Cancel Review' })).toBeInTheDocument()
      expect(invalidate).toHaveBeenCalledWith(everyAccount)
      await waitFor(() => expect(screen.getByRole('button', { name: 'Cancel Review' })).toBeEnabled())
      await user.click(screen.getByRole('button', { name: 'Cancel Review' }))

      // The page stays mounted here because leaving it is only reported to the caller.
      await waitFor(() => expect(picker()).toHaveValue(savedId))
      expect(screen.getByRole('option', { name: 'Fresh' })).toBeInTheDocument()
      expect(nameBox()).toHaveValue('Fresh')
      expect(reviewButton()).toBeInTheDocument()
      expect(screen.queryByText(goneMessage)).not.toBeInTheDocument()
    })

    it.each([
      ['another configuration', bankwest.id, 'Bankwest'],
      ['no configuration', '', ''],
    ])('discards changes without warning on selecting %s', async (_case, next, name) => {
      const { user } = await pageWithFile()
      await rename(user, 'Unsaved')

      await user.selectOptions(picker(), next)

      expect(nameBox()).toHaveValue(name)
      expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
      expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument()

      await user.selectOptions(picker(), myBank.id)
      expect(nameBox()).toHaveValue('My Bank')
      expect(reviewButton()).toBeInTheDocument()
    })

    it('keeps the changes and creates no review when the server rejects them', async () => {
      vi.mocked(createImportReview).mockRejectedValue(new ApiError(400, {
        detail: 'A transaction date does not match the selected date format.',
        errors: { rowNumber: ['2'], field: ['TransactionDate'] },
      }))
      const { user, queryClient } = await pageWithFile()
      const invalidate = vi.spyOn(queryClient, 'invalidateQueries')
      await rename(user, 'My Bank 2')
      await waitFor(() => expect(saveButton()).toBeEnabled())

      await user.click(saveButton())

      expect(await screen.findByRole('alert')).toHaveTextContent('(Row 2, field: TransactionDate)')
      expect(screen.queryByText(mismatchMessage)).not.toBeInTheDocument()
      expect(nameBox()).toHaveValue('My Bank 2')
      expect(screen.queryByRole('button', { name: 'Confirm Import' })).not.toBeInTheDocument()
      expect(invalidate).not.toHaveBeenCalledWith(everyAccount)
    })

    it('reports a configuration changed elsewhere and shows its latest values', async () => {
      vi.mocked(createImportReview).mockImplementation(async () => {
        vi.mocked(getAccountCsvFileConfigurations).mockResolvedValue({
          ...remembering,
          configurations: [bankwest, { ...myBank, version: 4, name: 'Latest' }],
        })
        throw new ApiError(409, { errors: { code: ['CsvFileConfigurationChanged'] } })
      })
      const { user } = await pageWithFile()
      await rename(user, 'Mine')
      await waitFor(() => expect(saveButton()).toBeEnabled())

      await user.click(saveButton())

      await waitFor(() => expect(nameBox()).toHaveValue('Latest'))
      expect(picker()).toHaveValue(myBank.id)
      expect(picker()).toHaveAccessibleDescription(changedMessage)
      expect(picker()).toHaveFocus()
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
      expect(reviewButton()).toBeInTheDocument()
    })

    it.each([
      ['an unchanged', false],
      ['a changed', true],
    ])('empties the selection and panel when %s configuration is gone', async (_case, change) => {
      vi.mocked(createImportReview).mockImplementation(async () => {
        vi.mocked(getAccountCsvFileConfigurations).mockResolvedValue({
          rememberedConfigurationId: null, configurations: [bankwest],
        })
        throw new ApiError(409, { errors: { code: ['CsvFileConfigurationUnavailable'] } })
      })
      const { user } = await pageWithFile()
      if (change) {
        await rename(user, 'Mine')
      }
      const button = change ? saveButton() : reviewButton()
      await waitFor(() => expect(button).toBeEnabled())

      await user.click(button)

      await waitFor(() => expect(screen.queryByRole('option', { name: 'My Bank' })).not.toBeInTheDocument())
      expect(picker()).toHaveValue('')
      expect(nameBox()).toHaveValue('')
      expect(picker()).toHaveAccessibleDescription(goneMessage)
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    })

    it('shows a server report that the configuration cannot be read on the drop-down', async () => {
      vi.mocked(createImportReview).mockRejectedValue(new ApiError(409, {
        errors: { code: ['CsvFileConfigurationUnreadable'] },
      }))
      const { user } = await pageWithFile()
      await waitFor(() => expect(reviewButton()).toBeEnabled())

      await user.click(reviewButton())

      await waitFor(() => expect(picker()).toHaveAccessibleDescription(unreadableMessage))
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    })

    it('explains a name taken at confirmation on the unavailable preview', async () => {
      const user = userEvent.setup()
      renderPage()
      await reviewNewConfiguration(user)
      await waitFor(() => expect(screen.getByRole('button', { name: 'Confirm Import' })).toBeEnabled())
      vi.mocked(confirmImportReview).mockImplementation(async () => {
        vi.mocked(getImportStatus).mockResolvedValue({
          accountId: account.id, availability: 'Available', activeImport: null,
          watchedImport: { id: '550e8400-e29b-41d4-a716-446655440002', state: 'Unavailable' },
        })
        throw new ApiError(409, {
          detail: 'A configuration with this name already exists. Start the import again and enter a different name.',
          errors: { code: ['CsvFileConfigurationNameTaken'] },
        })
      })

      await user.click(screen.getByRole('button', { name: 'Confirm Import' }))

      expect(await screen.findByText('This import preview is no longer available.')).toBeInTheDocument()
      expect(screen.getByRole('alert')).toHaveTextContent('A configuration with this name already exists.')
    })
  })

  describe('validation', () => {
    it.each([
      ['a column the file lacks', { ...savedMapping, signedAmountColumn: 3 }],
      ['a balance column the file lacks', { ...savedMapping, balanceColumn: 5 }],
    ])('says an unchanged configuration with %s does not fit, and sends nothing', async (_case, mapping) => {
      const { user } = await pageWithFile({
        rememberedConfigurationId: myBank.id, configurations: [bankwest, { ...myBank, mapping }],
      })
      expect(screen.getByRole('alert')).toHaveTextContent(mismatchMessage)
      await waitFor(() => expect(reviewButton()).toBeEnabled())

      await user.click(reviewButton())

      const failing = mapping.signedAmountColumn === 3
        ? field('Signed Amount Column') : field('Balance Column (Optional)')
      expect(failing).toHaveFocus()
      expect(failing).toHaveAccessibleDescription(/Select a column that is in the file\./)
      expect(createImportReview).not.toHaveBeenCalled()
    })

    it('drops the mismatch message once the values are changed to fit', async () => {
      const { user } = await pageWithFile({
        rememberedConfigurationId: myBank.id,
        configurations: [bankwest, { ...myBank, mapping: { ...savedMapping, balanceColumn: 5 } }],
      })

      await user.selectOptions(field('Balance Column (Optional)'), '')

      expect(screen.queryByText(mismatchMessage)).not.toBeInTheDocument()
      expect(saveButton()).toBeInTheDocument()
    })

    it.each([
      [' bankWEST ', takenMessage],
      ['my bank', takenMessage],
      ['a'.repeat(101), 'Use 100 characters or fewer.'],
      ['Account number 12345678', 'Do not include account or card numbers.'],
    ])('checks the new name %j on activation, focuses it and sends nothing', async (name, message) => {
      const { user } = await pageWithFile(nothingRemembered)
      await fillConfiguration(user, name)
      await waitFor(() => expect(saveButton()).toBeEnabled())
      expect(nameBox()).not.toHaveAttribute('aria-invalid')

      await user.click(saveButton())

      expect(nameBox()).toHaveFocus()
      expect(nameBox()).toHaveAccessibleDescription(message)
      expect(createImportReview).not.toHaveBeenCalled()
    })

    it('lets a user configuration keep its own name in another case', async () => {
      const { user } = await pageWithFile()
      await rename(user, 'MY BANK')
      await waitFor(() => expect(saveButton()).toBeEnabled())

      await user.click(saveButton())

      await waitFor(() => expect(createImportReview).toHaveBeenCalledWith(
        account.id, expect.any(File), expect.objectContaining({ configurationName: 'MY BANK' }),
      ))
    })

    it('shows every failing value, focuses the first and clears each as it is corrected', async () => {
      const { user } = await pageWithFile(nothingRemembered)
      await fillConfiguration(user)
      await user.selectOptions(field('Description Column'), '0')
      await user.selectOptions(field('Amount Mapping'), 'AmountWithDirection')
      await user.selectOptions(field('Amount Column'), '2')
      await user.selectOptions(field('Direction Column'), '1')
      await user.type(field('Incoming Direction Value'), '4111111111111111')
      await user.type(field('Outgoing Direction Value'), 'DR')
      await waitFor(() => expect(saveButton()).toBeEnabled())

      await user.click(saveButton())

      expect(field('Description Column')).toHaveFocus()
      expect(field('Description Column')).toHaveAccessibleDescription('Each column can be used only once.')
      expect(field('Incoming Direction Value'))
        .toHaveAccessibleDescription('Do not include account or card numbers.')
      expect(createImportReview).not.toHaveBeenCalled()

      await user.selectOptions(field('Description Column'), '')
      expect(field('Description Column'))
        .toHaveAccessibleDescription('Select the description column.')
      await user.selectOptions(field('Description Column'), '1')
      await user.selectOptions(field('Direction Column'), '0')
      expect(field('Description Column')).not.toHaveAttribute('aria-invalid')
    })

    it('shows server field errors on their fields, focuses the first and clears each when edited', async () => {
      vi.mocked(createImportReview).mockRejectedValue(new ApiError(409, {
        detail: takenMessage,
        errors: { code: ['CsvFileConfigurationNameTaken'], configurationName: [takenMessage] },
      }))
      const user = userEvent.setup()
      renderPage()
      await reviewNewConfiguration(user)

      await waitFor(() => expect(nameBox()).toHaveFocus())
      expect(nameBox()).toHaveAccessibleDescription(takenMessage)
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()

      await user.type(nameBox(), ' 2')
      expect(nameBox()).not.toHaveAttribute('aria-invalid')
    })

    it.each([
      [{ signedAmountColumn: ['Select a column that is in the file.'], field: ['Columns'] }, false],
      [{ rowNumber: ['2'], field: ['TransactionDate'] }, true],
    ])('says the configuration does not fit when the server rejects the file: %j', async (errors, namesRow) => {
      vi.mocked(createImportReview).mockRejectedValue(new ApiError(400, {
        detail: 'The file value is invalid.', errors,
      }))
      const { user } = await pageWithFile()
      await waitFor(() => expect(reviewButton()).toBeEnabled())

      await user.click(reviewButton())

      expect(await screen.findByText(mismatchMessage)).toBeInTheDocument()
      expect(screen.queryByText('The file value is invalid. (Row 2, field: TransactionDate)') !== null)
        .toBe(namesRow)
      if (!namesRow) {
        expect(field('Signed Amount Column'))
          .toHaveAccessibleDescription('Select a column that is in the file.')
        await waitFor(() => expect(field('Signed Amount Column')).toHaveFocus())
      }
    })

    it('drops the server’s mismatch message once the values are changed', async () => {
      vi.mocked(createImportReview).mockRejectedValue(new ApiError(400, {
        errors: { signedAmountColumn: ['Select a column that is in the file.'], field: ['Columns'] },
      }))
      const { user } = await pageWithFile()
      await waitFor(() => expect(reviewButton()).toBeEnabled())
      await user.click(reviewButton())
      expect(await screen.findByText(mismatchMessage)).toBeInTheDocument()

      await user.selectOptions(field('Signed Amount Column'), '1')

      expect(screen.queryByText(mismatchMessage)).not.toBeInTheDocument()
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    })

    it('shows other review failures as the server describes them', async () => {
      vi.mocked(createImportReview).mockRejectedValue(new ApiError(400, {
        detail: 'The file does not contain any transaction rows.',
      }))
      const { user } = await pageWithFile()
      await waitFor(() => expect(reviewButton()).toBeEnabled())

      await user.click(reviewButton())

      expect(await screen.findByRole('alert')).toHaveTextContent(
        'The file does not contain any transaction rows.')
      expect(screen.queryByText(mismatchMessage)).not.toBeInTheDocument()
    })

    it('forgets earlier errors when another configuration is selected', async () => {
      const { user } = await pageWithFile(rememberingBankwest, bankwestCsv)
      await user.selectOptions(field('Balance Column (Optional)'), '')
      await waitFor(() => expect(saveButton()).toBeEnabled())
      await user.click(saveButton())
      expect(nameBox()).toHaveAttribute('aria-invalid', 'true')

      await user.selectOptions(picker(), myBank.id)

      expect(nameBox()).not.toHaveAttribute('aria-invalid')
    })
  })

  describe('deleting a configuration', () => {
    const deleteButton = () => screen.getByRole('button', { name: 'Delete Configuration' })

    it('is offered for a user configuration only', async () => {
      const { user } = await pageWithFile(nothingRemembered)
      expect(screen.queryByRole('button', { name: 'Delete Configuration' })).not.toBeInTheDocument()

      await user.selectOptions(picker(), bankwest.id)
      expect(screen.queryByRole('button', { name: 'Delete Configuration' })).not.toBeInTheDocument()
      await user.selectOptions(picker(), myBank.id)
      expect(deleteButton()).toBeEnabled()
    })

    it('blanks and focuses the drop-down after deletion and refreshes every account', async () => {
      vi.mocked(deleteCsvFileConfiguration).mockImplementation(async () => {
        vi.mocked(getAccountCsvFileConfigurations).mockResolvedValue({
          rememberedConfigurationId: null, configurations: [bankwest],
        })
      })
      const { user, queryClient } = await pageWithFile()
      const invalidate = vi.spyOn(queryClient, 'invalidateQueries')

      await user.click(deleteButton())
      await user.click(screen.getByRole('button', { name: 'Delete' }))

      expect(await screen.findByText('“My Bank” was deleted.')).toBeInTheDocument()
      await waitFor(() => expect(picker()).toHaveFocus())
      expect(picker()).toHaveValue('')
      expect(nameBox()).toHaveValue('')
      await waitFor(() => expect(screen.queryByRole('option', { name: 'My Bank' })).not.toBeInTheDocument())
      expect(screen.queryByText(goneMessage)).not.toBeInTheDocument()
      expect(deleteCsvFileConfiguration).toHaveBeenCalledWith(myBank.id)
      expect(invalidate).toHaveBeenCalledWith(everyAccount)
    })

    it('changes nothing when cancelled', async () => {
      const { user } = await pageWithFile()

      await user.click(deleteButton())
      await user.click(screen.getByRole('button', { name: 'Cancel' }))

      expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument()
      expect(picker()).toHaveValue(myBank.id)
      expect(deleteCsvFileConfiguration).not.toHaveBeenCalled()
    })

    it('blanks the drop-down after closing a dialog for a configuration already gone', async () => {
      vi.mocked(deleteCsvFileConfiguration).mockImplementation(async () => {
        vi.mocked(getAccountCsvFileConfigurations).mockResolvedValue({
          rememberedConfigurationId: null, configurations: [bankwest],
        })
        throw new ApiError(404, { errors: { code: ['CsvFileConfigurationUnavailable'] } })
      })
      const { user } = await pageWithFile()

      await user.click(deleteButton())
      await user.click(screen.getByRole('button', { name: 'Delete' }))
      expect(await screen.findByText('This CSV file configuration no longer exists.')).toBeInTheDocument()
      await user.click(screen.getByRole('button', { name: 'Close' }))

      await waitFor(() => expect(picker()).toHaveFocus())
      expect(picker()).toHaveValue('')
      expect(nameBox()).toHaveValue('')
    })
  })

  it.each([
    { importRowCount: 1, excluded: [false, true] },
    { importRowCount: 0, excluded: [true, true] },
  ])('confirms a review with excluded rows, leaving $importRowCount to import', async ({ importRowCount, excluded }) => {
    vi.mocked(createImportReview).mockResolvedValue({
      ...createdReview,
      id: '550e8400-e29b-41d4-a716-446655440005',
      rowCount: excluded.length,
      importRowCount,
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

  const duplicateReview = (id: string): ImportReview => ({
    ...createdReview,
    id,
    duplicateConfirmationRequired: true,
    rows: [{ ...createdReview.rows[0]!, isPossibleDuplicate: true }],
  })

  it('requires explicit confirmation to import flagged rows and keeps cancellation available', async () => {
    vi.mocked(createImportReview)
      .mockResolvedValue(duplicateReview('550e8400-e29b-41d4-a716-446655440003'))

    const user = userEvent.setup()
    renderPage()
    await reviewNewConfiguration(user)

    expect(await screen.findByText(/Confirming will import these possible duplicates/))
      .toBeInTheDocument()
    const confirmButton = screen.getByRole('button', { name: 'Confirm Import' })
    expect(confirmButton).toBeDisabled()
    await waitFor(() => expect(screen.getByRole('button', { name: 'Cancel Review' })).toBeEnabled())

    await user.click(screen.getByRole('checkbox', {
      name: 'I reviewed the possible duplicates and want to import them.',
    }))
    await waitFor(() => expect(confirmButton).toBeEnabled())
    await user.click(confirmButton)
    await waitFor(() =>
      expect(confirmImportReview).toHaveBeenCalledWith(
        '550e8400-e29b-41d4-a716-446655440003',
        true,
      ),
    )
  })

  it('cancels a duplicate review without confirming it', async () => {
    vi.mocked(createImportReview)
      .mockResolvedValue(duplicateReview('550e8400-e29b-41d4-a716-446655440004'))

    const onBack = vi.fn()
    const user = userEvent.setup()
    renderPage(onBack)
    await reviewNewConfiguration(user)
    await screen.findByText(/Confirming will import these possible duplicates/)
    await waitFor(() => expect(screen.getByRole('button', { name: 'Cancel Review' })).toBeEnabled())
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

describe('ImportPage format detection', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    vi.mocked(getAccount).mockResolvedValue(account)
    vi.mocked(getCurrencies).mockResolvedValue([currency])
    vi.mocked(getAccountCsvFileConfigurations).mockResolvedValue(nothingRemembered)
    vi.mocked(getImportStatus).mockImplementation(async (accountId) => ({
      accountId, availability: 'Available', activeImport: null, watchedImport: null,
    }))
    vi.mocked(getImportUploadLimits).mockResolvedValue(limitsOf(10 * 1024 * 1024))
    vi.mocked(createImportReview).mockResolvedValue(createdReview)
  })

  const twoColumns = 'Date,Other,Amount\n14-Aug-2026,03/04/2026,"1.234,56"\nSoon,05/06/2026,"-12,00"'
  const mixed = 'Date,Other,Amount\n14-Aug-2026,03/04/2026,"1.234,56"\n03-Sep-2026,05/06/2026,"-12,00"'

  async function newPage(contents: string) {
    const rendered = await pageWithFile(nothingRemembered, contents)
    await rendered.user.type(nameBox(), 'New Bank')
    await rendered.user.selectOptions(field('Description Column'), '1')
    await rendered.user.selectOptions(field('Amount Mapping'), 'Signed')
    await rendered.user.selectOptions(field('Incoming Transactions Use'), 'Positive')
    return rendered
  }

  it('works the date format out again each time the date column changes', async () => {
    const { user } = await newPage(mixed)

    await user.selectOptions(field('Transaction Date Column'), '0')
    expect(field('Date Format')).toHaveValue('Day-Month-Year (DD-MMM-YYYY)')

    await user.selectOptions(field('Transaction Date Column'), '1')
    expect(field('Date Format')).toHaveValue('')
    // Detection runs again on rows already read.
    expect(readCsvRows).toHaveBeenCalledTimes(1)
    await user.selectOptions(field('Signed Amount Column'), '2')
    await user.click(saveButton())
    expect(field('Date Format')).toHaveAccessibleDescription(/Select a date format./)
    expect(createImportReview).not.toHaveBeenCalled()
  })

  const ambiguous = 'Date,Other,Amount\n03/04/2026,x,10.00'

  it.each([
    ['determined from the earlier file', 'Date,Other,Amount\n25/04/2026,x,10.00', undefined],
    ['chosen for the earlier file', ambiguous, 'MM/dd/yyyy'],
  ])('asks again for a new ambiguous file when the format was %s', async (_case, first, choice) => {
    const { user } = await newPage(first)
    await user.selectOptions(field('Transaction Date Column'), '0')
    if (choice) {
      await user.selectOptions(field('Date Format'), choice)
    }
    // Another change keeps the format among the unsaved values.
    await user.selectOptions(field('Signed Amount Column'), '2')

    await uploadCsv(user, ambiguous, 'second.csv')

    expect(field('Date Format')).toHaveValue('')
    expect(field('Date Format')).toHaveAccessibleDescription('These dates can be read more than one way.')
    expect(nameBox()).toHaveValue('New Bank')
    expect(field('Signed Amount Column')).toHaveValue('2')
  })

  it('keeps a saved date format for a new file while its column is unchanged', async () => {
    const mapping = { ...savedMapping, dateFormat: 'dd/MM/yyyy' }
    const { user } = await pageWithFile(
      { rememberedConfigurationId: myBank.id, configurations: [{ ...myBank, mapping }, bankwest] },
      ambiguous)
    await rename(user, 'Renamed')

    await uploadCsv(user, ambiguous, 'second.csv')

    expect(field('Date Format')).toHaveValue('Day/Month/Year (DD/MM/YYYY)')
  })

  it('never shows a number format, nor sends one or an undetermined date', async () => {
    const { user } = await newPage(mixed)
    await user.selectOptions(field('Transaction Date Column'), '0')
    expect(screen.queryByLabelText('Number Format')).not.toBeInTheDocument()

    await user.selectOptions(field('Signed Amount Column'), '2')

    expect(screen.queryByLabelText('Number Format')).not.toBeInTheDocument()
  })

  it('names the first unreadable date and amount rows and holds the review back', async () => {
    const { user } = await newPage(twoColumns)

    await user.selectOptions(field('Transaction Date Column'), '0')
    await user.selectOptions(field('Signed Amount Column'), '1')

    expect(field('Transaction Date Column')).toHaveAccessibleDescription(
      'The dates in this column could not be read. Row 3 fits no date format.')
    expect(field('Signed Amount Column')).toHaveAccessibleDescription(
      'The amounts in this column could not be read. Row 2 fits no number format.')
    await user.click(saveButton())
    expect(createImportReview).not.toHaveBeenCalled()
  })

  it.each(['yyyy-MM-dd', 'd/M/yyyy'])(
    'uses the saved date format %s until the date column changes', async (dateFormat) => {
      const { user } = await pageWithFile({
        rememberedConfigurationId: myBank.id,
        configurations: [{ ...myBank, mapping: { ...savedMapping, dateFormat } }, bankwest],
      }, 'Date,Description,Amount,Other\n03.04.2026,Market,10.00,14-Aug-2026')

      expect(field('Date Format')).toHaveValue(
        dateFormat === 'd/M/yyyy' ? 'Day/Month/Year (D/M/YYYY)' : 'Year-Month-Day (YYYY-MM-DD)')

      await user.selectOptions(field('Transaction Date Column'), '3')
      expect(field('Date Format')).toHaveValue('Day-Month-Year (DD-MMM-YYYY)')

      // Back on the saved column the file is read again; these dots now allow day or month first.
      await user.selectOptions(field('Transaction Date Column'), '0')
      expect(field('Date Format')).toHaveValue('')
    })
})
