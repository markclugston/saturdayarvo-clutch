import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { ErrorMessage } from '@/components/ui/error-message'
import { PageHeading } from '@/components/ui/page-heading'
import { getAccount, getCurrencies } from '@/features/accounts/api'
import { periodBalancesQueryKey } from '@/features/mortgages/api'
import { ApiError } from '@/lib/api/client'
import type { CurrencyAmountFormat, ImportReview, ImportSetting } from '@/lib/api/schemas'
import {
  cancelActiveImportReview,
  cancelImportReview,
  confirmImportReview,
  createImportReview,
  getAccountImportSettings,
  type ImportMapping,
  type ImportSettingSelection,
} from './api'
import { DeleteImportSettingDialog } from './DeleteImportSettingDialog'
import { ImportMappingForm } from './ImportMappingForm'
import { ImportReviewTable } from './ImportReviewTable'
import { ImportSettingDetails, importSettingDetailsId } from './ImportSettingDetails'
import { ImportSettingPicker, importSettingPickerId } from './ImportSettingPicker'
import { importSettingFieldNames, type ImportSettingErrors } from './importSettingValidation'
import { readCsvHeaders } from './readCsvHeaders'
import { useImportStatus } from './useImportStatus'
import { ImportEndedDialog } from './ImportEndedDialog'

const chooseFileId = 'choose-csv-file'

const settingMessages = {
  required: 'Select an import setting.',
  gone: 'This import setting no longer exists. Select another or enter new settings.',
  unreadable: 'This import setting cannot be read. Select another or enter new settings.',
}
const settingProblemCodes: Record<string, 'gone' | 'unreadable'> = {
  ImportSettingUnavailable: 'gone',
  ImportSettingUnreadable: 'unreadable',
}

type ImportPageProps = {
  accountId: string
  onBack: () => void
}

export function ImportPage({ accountId, onBack }: ImportPageProps) {
  const queryClient = useQueryClient()
  const fileInput = useRef<HTMLInputElement>(null)
  const [file, setFile] = useState<File | null>(null)
  const [headers, setHeaders] = useState<string[] | null>(null)
  const [readingHeaders, setReadingHeaders] = useState(false)
  const [fileError, setFileError] = useState<string | null>(null)
  const [review, setReview] = useState<ImportReview | null>(null)
  const [confirmDuplicates, setConfirmDuplicates] = useState(false)
  const [importedCount, setImportedCount] = useState<number | null>(null)
  /** Null until the first load supplies the remembered setting; empty when none is selected. */
  const [chosenSettingId, setChosenSettingId] = useState<string | null>(null)
  /** Set while new settings are being entered, with the values the form starts from. */
  const [entry, setEntry] = useState<{ prefill: ImportMapping | null } | null>(null)
  const [showDetails, setShowDetails] = useState(false)
  const [reviewAttempted, setReviewAttempted] = useState(false)
  const [settingProblem, setSettingProblem] = useState<'gone' | 'unreadable' | null>(null)
  const [pendingDelete, setPendingDelete] = useState<ImportSetting | null>(null)
  const pauseStatus = () => queryClient.cancelQueries({ queryKey: ['importStatus', accountId] })

  const accountQuery = useQuery({
    queryKey: ['account', accountId],
    queryFn: () => getAccount(accountId),
  })
  const currenciesQuery = useQuery({
    queryKey: ['currencies'],
    queryFn: getCurrencies,
  })
  const importSettingsQuery = useQuery({
    queryKey: ['accountImportSettings', accountId],
    queryFn: () => getAccountImportSettings(accountId),
    // Always read afresh, so a remembered setting is never shown from an earlier visit.
    gcTime: 0,
  })
  // Fixed at the first load, so a later refresh never moves the user's selection.
  if (chosenSettingId === null && importSettingsQuery.data) {
    setChosenSettingId(importSettingsQuery.data.rememberedSettingId ?? '')
  }
  const createReviewMutation = useMutation({
    onMutate: pauseStatus,
    mutationFn: (selection: ImportSettingSelection) => {
      if (!file) {
        throw new Error('Choose a CSV file before creating a review.')
      }

      return createImportReview(accountId, file, selection)
    },
    onSuccess: (createdReview) => {
      setReview(createdReview)
      setFile(null)
      setHeaders(null)
      setConfirmDuplicates(false)
      if (fileInput.current) {
        fileInput.current.value = ''
      }
    },
    onError: (error, selection) => {
      void statusQuery.refetch()
      const problem = settingProblemCodes[errorCode(error) ?? '']
      if (!('settingId' in selection) || !problem) {
        return
      }

      if (problem === 'gone') {
        setChosenSettingId('')
      }

      setSettingProblem(problem)
      void queryClient.invalidateQueries({ queryKey: ['accountImportSettings'] })
      focusSoon(importSettingPickerId)
    },
  })
  const confirmMutation = useMutation({
    onMutate: pauseStatus,
    mutationFn: (confirmPossibleDuplicates: boolean) => {
      if (!review) {
        throw new Error('The import review is no longer available.')
      }

      return confirmImportReview(review.id, confirmPossibleDuplicates)
    },
    onSuccess: async (result) => {
      setImportedCount(result.importedCount)
      setReview(null)
      setConfirmDuplicates(false)
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['accountImportSettings'] }),
        queryClient.invalidateQueries({ queryKey: ['account', accountId] }),
        queryClient.invalidateQueries({ queryKey: ['accounts'] }),
        queryClient.invalidateQueries({ queryKey: periodBalancesQueryKey }),
        queryClient.invalidateQueries({ queryKey: ['transactions', accountId] }),
      ])
    },
    onError: (error) => {
      void statusQuery.refetch()
      if (!(error instanceof ApiError)
        || error.problem.errors?.code?.[0] !== 'DuplicateConfirmationRequired') {
        return
      }

      const newDuplicateRows = new Set(
        (error.problem.errors.rowNumbers ?? [])
          .map(Number)
          .filter(Number.isInteger),
      )
      setConfirmDuplicates(false)
      setReview((current) => current && ({
        ...current,
        duplicateConfirmationRequired: true,
        rows: current.rows.map((row) => ({
          ...row,
          isPossibleDuplicate: row.isPossibleDuplicate
            || newDuplicateRows.has(row.sourceRowNumber),
        })),
      }))
    },
  })
  const cancelMutation = useMutation({
    onMutate: pauseStatus,
    mutationFn: () => {
      if (!review) {
        throw new Error('The import review is no longer available.')
      }

      return cancelImportReview(review.id)
    },
    onSuccess: () => {
      setReview(null)
      setConfirmDuplicates(false)
      setFileError(null)
      onBack()
    },
    onError: () => { void statusQuery.refetch() },
  })
  const recoverMutation = useMutation({
    onMutate: pauseStatus,
    mutationFn: (targetId: string) => cancelActiveImportReview(accountId, targetId),
    onSuccess: async () => {
      await statusQuery.refetch()
      createReviewMutation.reset()
    },
    onError: () => { void statusQuery.refetch() },
  })
  const busy = createReviewMutation.isPending || confirmMutation.isPending
    || cancelMutation.isPending || recoverMutation.isPending
  const statusQuery = useImportStatus(accountId, review?.id, importedCount === null && !busy)
  const canStart = statusQuery.fresh && statusQuery.data?.availability === 'Available' && !busy
  const canReview = statusQuery.fresh
    && statusQuery.data?.watchedImport?.state === 'Ready'
    && statusQuery.data.activeImport?.id === review?.id
    && statusQuery.data.activeImport?.stage === 'Preview'
    && !busy
  const returnMutation = useMutation({
    mutationFn: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['account', accountId] }),
        queryClient.invalidateQueries({ queryKey: ['accounts'] }),
        queryClient.invalidateQueries({ queryKey: periodBalancesQueryKey }),
        queryClient.invalidateQueries({ queryKey: ['transactions', accountId] }),
      ])
      onBack()
    },
  })

  const watched = statusQuery.data?.watchedImport
  if (watched?.state === 'Ended') {
    return <ImportEndedDialog userName={watched.endedBy.userName}
      busy={returnMutation.isPending}
      error={returnMutation.isError ? getErrorMessage(returnMutation.error) : undefined}
      onAcknowledge={() => returnMutation.mutate()} />
  }
  if (watched?.state === 'Expired' || watched?.state === 'Unavailable') {
    return (
      <section className="space-y-4" aria-labelledby="import-heading">
        <PageHeading id="import-heading">Import Transactions</PageHeading>
        <Card className="space-y-4">
          <p className="text-fg-secondary" role="status">{watched.state === 'Expired'
            ? 'This import preview has expired.' : 'This import preview is no longer available.'}</p>
          {confirmMutation.isError && <ErrorMessage>{getErrorMessage(confirmMutation.error)}</ErrorMessage>}
          {cancelMutation.isError && <ErrorMessage>{getErrorMessage(cancelMutation.error)}</ErrorMessage>}
          {returnMutation.isError && <ErrorMessage>{getErrorMessage(returnMutation.error)}</ErrorMessage>}
          <Button type="button" variant="secondary"
            disabled={returnMutation.isPending} onClick={() => returnMutation.mutate()}>
            {returnMutation.isPending ? 'Returning to Transactions…' : 'Return to Transactions'}
          </Button>
        </Card>
      </section>
    )
  }

  if (accountQuery.isPending || currenciesQuery.isPending) {
    return <p className="text-fg-secondary" role="status">Loading import details…</p>
  }

  if (accountQuery.isError) {
    return <ErrorMessage>{getErrorMessage(accountQuery.error)}</ErrorMessage>
  }

  if (currenciesQuery.isError) {
    return <ErrorMessage>{getErrorMessage(currenciesQuery.error)}</ErrorMessage>
  }

  const account = accountQuery.data
  const currency = currenciesQuery.data.find(
    (supportedCurrency) => supportedCurrency.code === account.currencyCode,
  )
  if (!currency) {
    return <ErrorMessage>This account has a currency that is not supported.</ErrorMessage>
  }

  // Settings that could not be retrieved are never offered or shown as selected.
  const settings = importSettingsQuery.isError ? [] : importSettingsQuery.data?.settings ?? []
  const selected = settings.find((setting) => setting.id === chosenSettingId) ?? null
  const reviewError = createReviewMutation.error
  const reviewedSaved = createReviewMutation.variables !== undefined
    && 'settingId' in createReviewMutation.variables
  const fieldErrors = reviewedSaved ? undefined : settingFieldErrors(reviewError)
  const serverMismatch = reviewedSaved && isFileMismatch(reviewError)
  const mismatch = serverMismatch || (selected?.mapping != null && headers !== null
    && !isMappingCompatible(selected.mapping, headers, currency.amountFormats))
  // Errors already shown on a control, or by the mismatch message, are not repeated.
  const showReviewError = reviewError !== null
    && !(reviewedSaved && settingProblemCodes[errorCode(reviewError) ?? ''])
    && !fieldErrors
    && !(serverMismatch && !errorRow(reviewError))
  const settingError = settingProblem === 'unreadable' || selected?.mapping === null
    ? settingMessages.unreadable
    : settingProblem === 'gone'
      ? settingMessages.gone
      : entry === null && reviewAttempted && !selected ? settingMessages.required : undefined
  const missingFile = entry === null && reviewAttempted && !file && !readingHeaders && !fileError
  const detailsSetting = entry === null && selected?.mapping
    ? { ...selected, mapping: selected.mapping }
    : null

  function leaveEntryMode() {
    setEntry(null)
    setSettingProblem(null)
    createReviewMutation.reset()
  }

  function selectSetting(settingId: string) {
    setChosenSettingId(settingId)
    leaveEntryMode()
  }

  function enterNewSettings() {
    setEntry({ prefill: selected?.mapping ?? null })
    setSettingProblem(null)
    setReviewAttempted(false)
    createReviewMutation.reset()
  }

  function reviewWithSelectedSetting() {
    if (!canStart) return
    setReviewAttempted(true)
    if (!file) {
      focusElement(chooseFileId)
    } else if (!selected?.mapping) {
      focusElement(importSettingPickerId)
    } else if (mismatch) {
      focusElement(importSettingPickerId)
    } else {
      createReviewMutation.mutate({ settingId: selected.id })
    }
  }

  function handleSettingRemoved() {
    setPendingDelete(null)
    selectSetting('')
    focusSoon(importSettingPickerId)
  }

  function handleFileChange(selectedFile: File | undefined) {
    createReviewMutation.reset()
    setFileError(null)
    setFile(null)
    setHeaders(null)
    setReadingHeaders(false)
    if (!selectedFile) {
      return
    }

    setReadingHeaders(true)
    void readCsvHeaders(selectedFile)
      .then((parsedHeaders) => {
        setFile(selectedFile)
        setHeaders(parsedHeaders)
        setReadingHeaders(false)
      })
      .catch((error: unknown) => {
        setReadingHeaders(false)
        setFileError(error instanceof Error
          ? error.message
          : 'The selected CSV header could not be read.')
      })
  }

  return (
    <section aria-labelledby="import-heading" className="space-y-4">
      <Button
        disabled={busy || (review !== null && !canReview)}
        onClick={() => review ? cancelMutation.mutate() : onBack()}
        type="button"
        variant="secondary"
      >
        {review ? 'Cancel Import Review' : 'Back to Account'}
      </Button>
      <div>
        <PageHeading id="import-heading">
          Import Transactions
        </PageHeading>
        <p className="mt-2 text-fg-secondary">
          Destination: {account.description} — {currency.name} ({account.currencyCode})
        </p>
      </div>

      {importedCount === null && statusQuery.isError ? (
        <Card className="space-y-2 text-danger" role="alert">
          <p>Import availability could not be checked. {getErrorMessage(statusQuery.error)}</p>
          <Button type="button" variant="secondary"
            onClick={() => {
              recoverMutation.reset()
              void statusQuery.refetch()
            }} disabled={statusQuery.isFetching}>
            {statusQuery.isFetching ? 'Checking Import Availability…' : 'Retry Availability Check'}
          </Button>
        </Card>
      ) : importedCount === null && !statusQuery.fresh && !busy ? (
        <p className="text-fg-secondary" role="status">Checking Import Availability…</p>
      ) : null}
      {!review && statusQuery.data?.availability === 'Blocked' && (
        <Card className="space-y-2">
          <p className="text-fg-secondary" role="status">
            {statusQuery.data.activeImport.stage === 'Processing'
              ? 'Another import is processing transactions for this account. Wait for it to finish.'
              : 'Another import is active for this account. A new import cannot start yet.'}
          </p>
          {(statusQuery.fresh || recoverMutation.isPending)
            && statusQuery.data.activeImport.canEnd && (
            <Button type="button" variant="secondary"
              disabled={busy} onClick={() => {
                if (statusQuery.fresh && statusQuery.data?.activeImport?.canEnd) {
                  recoverMutation.mutate(statusQuery.data.activeImport.id)
                }
              }}>
              {recoverMutation.isPending ? 'Ending Other Import…' : 'End Other Import'}
            </Button>
          )}
        </Card>
      )}
      {review && watched?.state === 'Processing' && (
        <p className="text-fg-secondary" role="status">This import is processing transactions. Wait for it to finish.</p>
      )}
      {recoverMutation.isError && (
        <Card role="alert" className="space-y-2 text-danger">
          <p>{getErrorMessage(recoverMutation.error)}</p>
          {!statusQuery.isError && <Button type="button" variant="secondary"
            disabled={statusQuery.isFetching} onClick={() => {
              recoverMutation.reset()
              void statusQuery.refetch()
            }}>{statusQuery.isFetching ? 'Checking Import Availability…' : 'Retry Availability Check'}</Button>}
        </Card>
      )}
      {importedCount !== null ? (
        <Card className="space-y-4">
          <p className="text-fg-secondary" role="status">{importedCount} transactions imported successfully.</p>
          <Button
            onClick={onBack}
            type="button"
            variant="secondary"
          >
            Return to Account
          </Button>
        </Card>
      ) : review ? (
        <>
          <ImportReviewTable review={review} currencyCode={account.currencyCode} />
          <Card className="space-y-4">
            {review.duplicateConfirmationRequired && (
              <label className="flex items-start gap-2">
                <input
                  checked={confirmDuplicates}
                  className="mt-1 accent-primary focus-visible:focus-ring"
                  disabled={!canReview}
                  onChange={(event) => setConfirmDuplicates(event.currentTarget.checked)}
                  type="checkbox"
                />
                <span>
                  I reviewed the possible duplicates and want to import them.
                </span>
              </label>
            )}
            {confirmMutation.isError && (
              <ErrorMessage>{getErrorMessage(confirmMutation.error)}</ErrorMessage>
            )}
            {cancelMutation.isError && (
              <ErrorMessage>{getErrorMessage(cancelMutation.error)}</ErrorMessage>
            )}
            <div className="flex flex-wrap gap-3">
              <Button
                disabled={
                  !canReview
                  || (review.duplicateConfirmationRequired && !confirmDuplicates)
                }
                onClick={() => confirmMutation.mutate(confirmDuplicates)}
              >
                {confirmMutation.isPending ? 'Importing…' : 'Confirm Import'}
              </Button>
              <Button
                disabled={!canReview}
                onClick={() => cancelMutation.mutate()}
                variant="secondary"
              >
                {cancelMutation.isPending ? 'Cancelling…' : 'Cancel Review'}
              </Button>
            </div>
          </Card>
        </>
      ) : (
        <Card className="space-y-4">
          <div className="space-y-2">
            <label className="block text-sm font-medium" htmlFor="csv-file">
              CSV File
            </label>
            <Button
              disabled={!canStart}
              id={chooseFileId}
              onClick={() => fileInput.current?.click()}
              type="button"
              variant="secondary"
            >
              Choose CSV File
            </Button>
            <input
              ref={fileInput}
              accept=".csv,text/csv"
              aria-describedby="csv-file-description"
              className="sr-only"
              disabled={!canStart}
              id="csv-file"
              onChange={(event) => handleFileChange(event.currentTarget.files?.[0])}
              tabIndex={-1}
              type="file"
            />
            {file && <p aria-live="polite" className="text-sm">Selected file: {file.name}</p>}
            <p className="text-sm text-fg-secondary" id="csv-file-description">
              Only the header row is read in your browser. The server validates the entire file.
            </p>
          </div>
          {readingHeaders && <p className="text-fg-secondary" role="status">Reading CSV headers…</p>}
          {fileError && <ErrorMessage>{fileError}</ErrorMessage>}
          {missingFile && <ErrorMessage>Choose a CSV file to import.</ErrorMessage>}
          <ImportSettingPicker
            disabled={createReviewMutation.isPending}
            error={settingError}
            onChange={selectSetting}
            settings={settings}
            value={selected?.id ?? ''}
          />
          {importSettingsQuery.isPending && (
            <p className="text-fg-secondary" role="status">Loading import settings…</p>
          )}
          {importSettingsQuery.isError && (
            <div className="space-y-2">
              <ErrorMessage>
                Saved import settings could not be retrieved. Retry, or enter new settings.
              </ErrorMessage>
              <Button type="button" variant="secondary"
                onClick={() => void importSettingsQuery.refetch()}>
                Retry Loading Settings
              </Button>
            </div>
          )}
          <div className="flex flex-wrap gap-3">
            {detailsSetting && (
              <Button
                aria-controls={showDetails ? importSettingDetailsId : undefined}
                aria-expanded={showDetails}
                onClick={() => setShowDetails((current) => !current)}
                type="button"
                variant="secondary"
              >
                {showDetails ? 'Hide Setting' : 'View Setting'}
              </Button>
            )}
            {entry === null && selected && !selected.isSystem && (
              <Button disabled={busy} onClick={() => setPendingDelete(selected)}
                type="button" variant="secondary">
                Delete Setting
              </Button>
            )}
            <Button
              disabled={busy}
              onClick={() => entry ? leaveEntryMode() : enterNewSettings()}
              type="button"
              variant="secondary"
            >
              {entry ? 'Use Saved Setting' : 'Enter New Settings'}
            </Button>
          </div>
          {detailsSetting && showDetails && (
            <ImportSettingDetails
              amountFormats={currency.amountFormats}
              headers={headers}
              setting={detailsSetting}
            />
          )}
          {entry === null && mismatch && (
            <ErrorMessage>
              This setting does not match this file or account currency. Select another or enter
              new settings.
            </ErrorMessage>
          )}
          {entry && (
            <ImportMappingForm
              amountFormats={currency.amountFormats}
              busy={createReviewMutation.isPending}
              disabled={!canStart}
              existingNames={settings.map((setting) => setting.name)}
              headers={headers}
              initialMapping={entry.prefill}
              onSubmit={(settingName, mapping) => {
                if (file && canStart) {
                  createReviewMutation.mutate({ settingName, mapping })
                }
              }}
              serverErrors={fieldErrors}
            />
          )}
          {showReviewError && (
            <ErrorMessage>{getErrorMessage(reviewError)}</ErrorMessage>
          )}
          {entry === null && (
            <Button disabled={!canStart} onClick={reviewWithSelectedSetting} type="button">
              {createReviewMutation.isPending ? 'Creating Review…' : 'Review Import'}
            </Button>
          )}
        </Card>
      )}
      {pendingDelete && (
        <DeleteImportSettingDialog
          onClose={() => setPendingDelete(null)}
          onRemoved={handleSettingRemoved}
          setting={pendingDelete}
        />
      )}
    </section>
  )
}

function getErrorMessage(error: Error): string {
  if (!(error instanceof ApiError)) {
    return 'The request could not be completed.'
  }

  const message = error.problem.detail ?? error.problem.title ?? 'The request could not be completed.'
  const row = error.problem.errors?.rowNumber?.[0]
  const field = error.problem.errors?.field?.[0]
  const location = [
    row && /^\d+$/.test(row) ? `Row ${row}` : null,
    field && /^[A-Za-z]+$/.test(field) ? `field: ${field}` : null,
  ].filter(Boolean).join(', ')

  return location ? `${message} (${location})` : message
}

function focusElement(id: string) {
  document.getElementById(id)?.focus()
}

// After the next render, and after a closing dialog has returned focus.
function focusSoon(id: string) {
  window.setTimeout(() => focusElement(id))
}

function errorCode(error: Error | null): string | undefined {
  return error instanceof ApiError ? error.problem.errors?.code?.[0] : undefined
}

function errorRow(error: Error | null): string | undefined {
  return error instanceof ApiError ? error.problem.errors?.rowNumber?.[0] : undefined
}

/** The server's failures for new settings, keyed by form field, if it reported any. */
function settingFieldErrors(error: Error | null): ImportSettingErrors | undefined {
  if (!(error instanceof ApiError)) {
    return undefined
  }

  const found = importSettingFieldNames.flatMap((name) => {
    const message = error.problem.errors?.[name]?.[0]
    return message ? [[name, message] as const] : []
  })
  return found.length > 0 ? Object.fromEntries(found) : undefined
}

// The file was rejected against a saved setting's columns, formats or values.
function isFileMismatch(error: Error | null): boolean {
  return error instanceof ApiError && error.status === 400
    && (errorRow(error) !== undefined || settingFieldErrors(error) !== undefined)
}

function isMappingCompatible(
  mapping: ImportMapping,
  headers: string[],
  amountFormats: CurrencyAmountFormat[],
): boolean {
  const amountColumns = mapping.amountMode === 'Signed'
    ? [mapping.signedAmountColumn]
    : mapping.amountMode === 'SeparateIncomingOutgoing'
      ? [mapping.incomingAmountColumn, mapping.outgoingAmountColumn]
      : [mapping.amountColumn, mapping.directionColumn]
  const columns = [mapping.dateColumn, mapping.descriptionColumn, ...amountColumns]
  if (mapping.balanceColumn !== null && mapping.balanceColumn !== undefined) {
    columns.push(mapping.balanceColumn)
  }

  return columns.every((column) =>
    typeof column === 'number' && column >= 0 && column < headers.length)
    && new Set(columns).size === columns.length
    && amountFormats.some((format) => format.id === mapping.numberFormat)
}
