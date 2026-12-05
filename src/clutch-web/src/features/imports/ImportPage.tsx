import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useMemo, useRef, useState } from 'react'
import { Button } from '@/components/ui/button'
import { Card, CardTitle } from '@/components/ui/card'
import { ErrorMessage } from '@/components/ui/error-message'
import { PageHeading } from '@/components/ui/page-heading'
import { getAccount, getCurrencies } from '@/features/accounts/api'
import { periodBalancesQueryKey } from '@/features/mortgages/api'
import { ApiError } from '@/lib/api/client'
import type { CsvFileConfiguration, ImportReview } from '@/lib/api/schemas'
import { trimLikeServer } from '@/lib/serverText'
import {
  cancelActiveImportReview,
  cancelImportReview,
  confirmImportReview,
  createImportReview,
  getAccountCsvFileConfigurations,
  getImportUploadLimits,
  type CsvFileConfigurationSelection,
  type ImportMapping,
} from './api'
import { CsvFileConfigurationPicker, csvFileConfigurationPickerId } from './CsvFileConfigurationPicker'
import {
  csvFileConfigurationFieldNames,
  emptyCsvFileConfigurationFields,
  fieldsFromMapping,
  isSameConfiguration,
  isStepTwoComplete,
  otherConfigurationNames,
  toImportMapping,
  validateCsvFileConfiguration,
  type CsvFileConfigurationErrors,
  type CsvFileConfigurationFields,
} from './csvFileConfigurationValidation'
import { DeleteCsvFileConfigurationDialog } from './DeleteCsvFileConfigurationDialog'
import { checkImportFile, type ImportContentRules } from './importContentValidation'
import { detectDateFormat, type DateDetection } from './importDateFormats'
import { detectNumberFormat, type AmountColumnField, type AmountValue } from './importNumberFormat'
import { csvFileConfigurationFieldIds, ImportMappingForm } from './ImportMappingForm'
import { ImportReviewTable } from './ImportReviewTable'
import { readCsvHeaders, readCsvRows } from './readCsvHeaders'
import { useImportStatus } from './useImportStatus'
import { ImportEndedDialog } from './ImportEndedDialog'

const configurationMessages = {
  changed: 'This CSV file configuration was changed elsewhere. Its latest values are shown.',
  gone: 'This CSV file configuration no longer exists. Select another or enter a new configuration.',
  unreadable: 'This CSV file configuration cannot be read. Select another or enter a new configuration.',
}
type ConfigurationProblem = keyof typeof configurationMessages
const configurationProblemCodes: Record<string, ConfigurationProblem> = {
  CsvFileConfigurationChanged: 'changed',
  CsvFileConfigurationUnavailable: 'gone',
  CsvFileConfigurationUnreadable: 'unreadable',
}
const everyAccountsConfigurations = { queryKey: ['accountCsvFileConfigurations'] }

/**
 * Unsaved changes in the panel, the version of the user configuration they started from, and whether
 * the date column has been changed, after which the file decides the date format.
 */
type Draft = { fields: CsvFileConfigurationFields; version: number | null; dateChanged: boolean }

/**
 * A review request, with the panel's values as they were when it was sent and the rules the file
 * is checked against first.
 */
type ReviewRequest = {
  selection: CsvFileConfigurationSelection
  sent: CsvFileConfigurationFields
  rules: ImportContentRules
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
  /** The chosen file's data rows, from which its formats are worked out. */
  const [rows, setRows] = useState<string[][] | null>(null)
  const [readingHeaders, setReadingHeaders] = useState(false)
  const [fileError, setFileError] = useState<string | null>(null)
  /** The size of the file last chosen, known before its header row has been read. */
  const [chosenSize, setChosenSize] = useState<number | null>(null)
  const [review, setReview] = useState<ImportReview | null>(null)
  const [confirmDuplicates, setConfirmDuplicates] = useState(false)
  const [importedCount, setImportedCount] = useState<number | null>(null)
  /** Null until the first load supplies the remembered configuration; empty when none is selected. */
  const [chosenId, setChosenId] = useState<string | null>(null)
  /** Null while the panel shows the selected configuration, or is blank. */
  const [draft, setDraft] = useState<Draft | null>(null)
  /** Whether a review has been asked for: the panel's rules are shown from then on. */
  const [attempted, setAttempted] = useState(false)
  const [problem, setProblem] = useState<ConfigurationProblem | null>(null)
  const [pendingDelete, setPendingDelete] = useState<CsvFileConfiguration | null>(null)
  const pauseStatus = () => queryClient.cancelQueries({ queryKey: ['importStatus', accountId] })

  const accountQuery = useQuery({
    queryKey: ['account', accountId],
    queryFn: () => getAccount(accountId),
  })
  const currenciesQuery = useQuery({
    queryKey: ['currencies'],
    queryFn: getCurrencies,
  })
  const configurationsQuery = useQuery({
    queryKey: ['accountCsvFileConfigurations', accountId],
    queryFn: () => getAccountCsvFileConfigurations(accountId),
    // Always read afresh, so a remembered configuration is never shown from an earlier visit.
    gcTime: 0,
  })
  const listed = configurationsQuery.data
  // If they cannot be read, the size and row limits are left to the server.
  const uploadLimitsQuery = useQuery({
    queryKey: ['importUploadLimits'],
    queryFn: getImportUploadLimits,
    // Read afresh on each visit, as an administrator may have changed them.
    gcTime: 0,
  })
  // Fixed at the first load, so a later refresh never moves the user's selection. A configuration
  // entered before the list arrived stays a new one.
  if (chosenId === null && listed) {
    setChosenId(draft ? '' : listed.rememberedConfigurationId ?? '')
  }
  // The selected configuration was removed elsewhere.
  if (chosenId && listed && !configurationsQuery.isError && !configurationsQuery.isFetching
    && !listed.configurations.some((configuration) => configuration.id === chosenId)) {
    setChosenId('')
    setDraft(null)
    setProblem('gone')
  }
  const createReviewMutation = useMutation({
    onMutate: pauseStatus,
    mutationFn: async ({ selection, rules }: ReviewRequest) => {
      if (!file) {
        throw new Error('Choose a CSV file before creating a review.')
      }

      const refused = await checkImportFile(file, rules)
      if (refused) {
        // Checked against values read earlier, so read them again in case they have changed.
        void queryClient.invalidateQueries({ queryKey: ['importUploadLimits'] })
        if (!('configurationName' in selection)) {
          void queryClient.invalidateQueries(everyAccountsConfigurations)
        }

        throw refused
      }

      return createImportReview(accountId, file, selection)
    },
    onSuccess: (createdReview, { selection }) => {
      setReview(createdReview)
      setFile(null)
      setHeaders(null)
      setRows(null)
      setChosenSize(null)
      setConfirmDuplicates(false)
      if (fileInput.current) {
        fileInput.current.value = ''
      }

      if ('configurationName' in selection) {
        // Saved with the review, so it is listed for every account and selected here.
        setChosenId(createdReview.configurationId)
        setDraft(null)
        setAttempted(false)
        void queryClient.invalidateQueries(everyAccountsConfigurations)
      }
    },
    onError: (error, { selection }) => {
      void statusQuery.refetch()
      const found = configurationProblemCodes[errorCode(error) ?? '']
      if (!found || selection.configurationId === undefined) {
        return
      }

      if (found === 'gone') {
        setChosenId('')
      }

      setDraft(null)
      setAttempted(false)
      setProblem(found)
      void queryClient.invalidateQueries(everyAccountsConfigurations)
    },
  })
  const reviewError = createReviewMutation.error
  // Once for each server response, after the controls are enabled again.
  useEffect(() => {
    if (!reviewError) {
      return
    }

    if (configurationProblemCodes[errorCode(reviewError) ?? '']) {
      focusElement(csvFileConfigurationPickerId)
    } else {
      focusFirstInvalid(serverFieldErrors(reviewError) ?? {})
    }
  }, [reviewError])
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
        queryClient.invalidateQueries(everyAccountsConfigurations),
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

  // Configurations that could not be retrieved are never offered or shown as selected.
  const configurations = configurationsQuery.isError ? [] : listed?.configurations ?? []
  const selected = configurations.find((configuration) => configuration.id === chosenId) ?? null
  const savedFields = selected ? fieldsFromMapping(selected.mapping, selected.name) : null
  const enteredFields = draft?.fields ?? savedFields ?? emptyCsvFileConfigurationFields

  const currency = currenciesQuery.data?.find(
    (supportedCurrency) => supportedCurrency.code === accountQuery.data?.currencyCode,
  )
  const maximumFileSize = uploadLimitsQuery.data?.maxFileSizeBytes
  const sizeError = chosenSize !== null && maximumFileSize !== undefined && chosenSize > maximumFileSize
    ? `Choose a file of up to ${formatFileSize(maximumFileSize)}`
    : null
  const usableRows = sizeError ? null : rows

  // A saved date format is used as it is until the date column changes.
  const dateIsSaved = savedFields !== null && draft?.dateChanged !== true
  const detectedColumn = dateIsSaved ? '' : enteredFields.dateColumn
  const dateDetection = useMemo(
    () => detectDates(usableRows, detectedColumn),
    [usableRows, detectedColumn],
  )
  const { amountMode, signedAmountColumn, incomingAmountColumn, outgoingAmountColumn,
    amountColumn, balanceColumn } = enteredFields
  const numberDetection = useMemo(() => {
    const amounts: [AmountColumnField, string][] = amountMode === 'Signed'
      ? [['signedAmountColumn', signedAmountColumn]]
      : amountMode === 'SeparateIncomingOutgoing'
        ? [['incomingAmountColumn', incomingAmountColumn],
          ['outgoingAmountColumn', outgoingAmountColumn]]
        : amountMode === 'AmountWithDirection' ? [['amountColumn', amountColumn]] : []
    if (!usableRows || !currency || amounts.every(([, column]) => column === '')) {
      return null
    }

    return detectNumberFormat(
      amountValues(usableRows, [...amounts, ['balanceColumn', balanceColumn]]),
      currency.amountFormats,
      { currency, currencyCodes: currenciesQuery.data!.map(({ code }) => code) },
    )
  }, [usableRows, currency, currenciesQuery.data, amountMode, signedAmountColumn,
    incomingAmountColumn, outgoingAmountColumn, amountColumn, balanceColumn])
  const fields = dateIsSaved
    ? enteredFields
    : withDetectedDate(enteredFields, dateDetection)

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
  if (!currency) {
    return <ErrorMessage>This account has a currency that is not supported.</ErrorMessage>
  }

  // A rejection of the file's contents, by the browser or the server, belongs to the file.
  const fileRejected = isFileRejection(reviewError)
  const shownFileError = sizeError ?? fileError
    ?? (fileRejected ? getErrorMessage(reviewError!) : null)
  // The header row of a file too large to send is not used.
  const usableHeaders = sizeError ? null : headers
  // With nothing selected there is nothing the panel could be equal to.
  const changed = savedFields === null
    || (draft !== null && !isSameConfiguration(fields, savedFields))
  const fileReady = file !== null && usableHeaders !== null
  const inputsDisabled = !fileReady || busy
  const canSubmit = fileReady && isStepTwoComplete(fields) && canStart

  // Shown as soon as a column is chosen, and holding the review back.
  const unreadable: CsvFileConfigurationErrors = {}
  if (dateDetection?.kind === 'unreadable') {
    unreadable.dateColumn =
      `The dates in this column could not be read. Row ${dateDetection.rowNumber} fits no date format.`
  }

  if (numberDetection?.kind === 'unreadable') {
    unreadable[numberDetection.column] = 'The amounts in this column could not be read. '
      + `Row ${numberDetection.rowNumber} fits no number format.`
  }

  function validate(): CsvFileConfigurationErrors {
    const errors = validateCsvFileConfiguration(fields, {
      headerCount: usableHeaders?.length ?? null,
      existingNames: otherConfigurationNames(configurations, selected?.id ?? null),
    })
    // An unchanged configuration is reviewed by its ID, so its own name is not judged again.
    if (!changed) {
      delete errors.configurationName
    }

    return { ...errors, ...unreadable }
  }

  const sent = createReviewMutation.variables
  const sentChanges = sent !== undefined && 'configurationName' in sent.selection
  const serverErrors = serverFieldErrors(reviewError)
  // A server error stays until its field changes from what was sent.
  const outstandingErrors = Object.fromEntries(Object.entries(serverErrors ?? {}).filter(([name]) => {
    const field = name as keyof CsvFileConfigurationFields
    return fields[field] === sent?.sent[field]
  })) as CsvFileConfigurationErrors
  const errors: CsvFileConfigurationErrors = attempted
    ? { ...outstandingErrors, ...validate() }
    : unreadable
  const serverMismatch = !sentChanges && isFileMismatch(reviewError)
  // Said of the selected configuration only: changed values are judged on their own fields.
  const mismatch = !changed && (serverMismatch || (selected?.mapping != null && usableHeaders !== null
    && !isMappingCompatible(selected.mapping, usableHeaders)))
  const reportedOnPicker = sent?.selection.configurationId !== undefined
    && configurationProblemCodes[errorCode(reviewError) ?? ''] !== undefined
  // Errors already shown on a control, or by the mismatch message, are not repeated.
  const showReviewError = reviewError !== null
    && !reportedOnPicker
    && !fileRejected
    && !(serverErrors || serverMismatch)
  const pickerError = problem
    ? configurationMessages[problem]
    : selected?.mapping === null && draft === null ? configurationMessages.unreadable : undefined

  function selectConfiguration(configurationId: string) {
    // Unsaved changes are discarded without a warning.
    setChosenId(configurationId)
    setDraft(null)
    setAttempted(false)
    setProblem(null)
    createReviewMutation.reset()
  }

  function changeFields(changedFields: CsvFileConfigurationFields) {
    // A changed date column has its format worked out again, even when it is the saved one once more.
    const columnChanged = changedFields.dateColumn !== fields.dateColumn
    const dateChanged = columnChanged || draft?.dateChanged === true
    const next = columnChanged ? { ...changedFields, dateFormat: '' } : changedFields
    setProblem(null)
    // The file was judged by the values as they were.
    if (fileRejected) {
      createReviewMutation.reset()
    }

    // Changes made while the drop-down shows nothing describe a new configuration.
    if (!selected && chosenId) {
      setChosenId('')
    }

    if (savedFields && !dateChanged
      && csvFileConfigurationFieldNames.every((name) => next[name] === savedFields[name])) {
      setDraft(null)
      return
    }

    setDraft((current) => ({
      fields: next,
      version: current ? current.version : selected?.version ?? null,
      dateChanged,
    }))
  }

  function selectionToSend(): CsvFileConfigurationSelection {
    if (!changed && selected) {
      return { configurationId: selected.id }
    }

    const values = {
      configurationName: trimLikeServer(fields.configurationName),
      mapping: toImportMapping(fields),
    }
    if (!selected) {
      return values
    }

    // A system configuration is only copied. A user configuration is updated, if unchanged since.
    return selected.isSystem
      ? { ...values, configurationId: selected.id }
      : { ...values, configurationId: selected.id, configurationVersion: draft?.version ?? selected.version }
  }

  function requestReview() {
    if (!canSubmit) return
    createReviewMutation.reset()
    setProblem(null)
    setAttempted(true)
    const invalid = validate()
    if (Object.keys(invalid).length > 0) {
      focusFirstInvalid(invalid)
      return
    }

    createReviewMutation.mutate(
      { selection: selectionToSend(), sent: fields, rules: contentRules() })
  }

  /** What the file must satisfy. Call it for fields that pass validation. */
  function contentRules(): ImportContentRules {
    const mapping = toImportMapping(fields)
    return {
      mapping,
      currency: currency!,
      amountFormats: currency!.amountFormats,
      currencyCodes: currenciesQuery.data!.map(({ code }) => code),
      maximumRows: uploadLimitsQuery.data?.maxRowsPerImport,
    }
  }

  function handleConfigurationRemoved() {
    setPendingDelete(null)
    selectConfiguration('')
    focusSoon(csvFileConfigurationPickerId)
  }

  function handleFileChange(selectedFile: File | undefined) {
    createReviewMutation.reset()
    setFileError(null)
    setFile(null)
    setHeaders(null)
    setRows(null)
    setReadingHeaders(false)
    setChosenSize(selectedFile?.size ?? null)
    // An unsaved date format belongs to the file it came from, so the next one decides again.
    setDraft((current) => current && (selected === null || current.dateChanged)
      ? { ...current, fields: { ...current.fields, dateFormat: '' } }
      : current)
    if (!selectedFile) {
      return
    }

    setReadingHeaders(true)
    // A file over the size limit is refused, so its rows are never needed.
    const tooLarge = maximumFileSize !== undefined && selectedFile.size > maximumFileSize
    void readCsvHeaders(selectedFile)
      .then(async (parsedHeaders) => {
        // A file that cannot be read in full is reported when it is checked before sending.
        const parsedRows = tooLarge ? null : await readCsvRows(selectedFile).catch(() => null)
        setFile(selectedFile)
        setHeaders(parsedHeaders)
        setRows(parsedRows)
        setReadingHeaders(false)
      })
      .catch((error: unknown) => {
        setReadingHeaders(false)
        setFileError(error instanceof Error
          ? error.message
          : 'The selected CSV header could not be read.')
      })
  }

  function reviewButtonLabel(): string {
    if (createReviewMutation.isPending) {
      return sentChanges ? 'Saving & Creating Review…' : 'Creating Review…'
    }

    return changed ? 'Save Configuration & Review Import' : 'Review Import'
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
            <CardTitle as="h2">
              <label htmlFor="csv-file">Step 1: Select A CSV File To Import</label>
            </CardTitle>
            <Button
              aria-describedby={shownFileError ? 'csv-file-error' : undefined}
              disabled={!canStart}
              onClick={() => fileInput.current?.click()}
              type="button"
              variant="secondary"
            >
              Choose CSV File
            </Button>
            <input
              ref={fileInput}
              accept=".csv,text/csv"
              aria-describedby={shownFileError
                ? 'csv-file-description csv-file-error'
                : 'csv-file-description'}
              aria-invalid={shownFileError ? true : undefined}
              className="sr-only"
              disabled={!canStart}
              id="csv-file"
              onChange={(event) => handleFileChange(event.currentTarget.files?.[0])}
              tabIndex={-1}
              type="file"
            />
            {file && !sizeError && (
              <p aria-live="polite" className="text-sm">Selected file: {file.name}</p>
            )}
            <p className="text-sm text-fg-secondary" id="csv-file-description">
              Your browser checks the file before sending it. The server checks it again.
            </p>
          </div>
          {readingHeaders && <p className="text-fg-secondary" role="status">Reading CSV headers…</p>}
          {shownFileError && <ErrorMessage id="csv-file-error">{shownFileError}</ErrorMessage>}
          <CardTitle as="h2">Step 2: Select The Configuration of The CSV File</CardTitle>
          <CsvFileConfigurationPicker
            configurations={configurations}
            disabled={inputsDisabled}
            error={pickerError}
            onChange={selectConfiguration}
            value={selected?.id ?? ''}
          />
          {configurationsQuery.isPending && (
            <p className="text-fg-secondary" role="status">Loading CSV file configurations…</p>
          )}
          {configurationsQuery.isError && (
            <div className="space-y-2">
              <ErrorMessage>
                Saved CSV file configurations could not be retrieved. Retry, or enter a new
                configuration.
              </ErrorMessage>
              <Button type="button" variant="secondary"
                onClick={() => void configurationsQuery.refetch()}>
                Retry Loading Configurations
              </Button>
            </div>
          )}
          {selected && !selected.isSystem && (
            <Button disabled={inputsDisabled} onClick={() => setPendingDelete(selected)}
              type="button" variant="secondary">
              Delete Configuration
            </Button>
          )}
          <ImportMappingForm
            dateDetection={dateDetection}
            disabled={inputsDisabled}
            errors={errors}
            fields={fields}
            headers={usableHeaders}
            kind={selected ? (selected.isSystem ? 'system' : 'user') : null}
            onChange={changeFields}
            savedFields={savedFields ?? undefined}
          />
          {mismatch && (
            <ErrorMessage>
              This configuration does not match this file or account currency. Change its values or
              select another configuration.
            </ErrorMessage>
          )}
          {showReviewError && (
            <ErrorMessage>{getErrorMessage(reviewError)}</ErrorMessage>
          )}
          <Button disabled={!canSubmit} onClick={requestReview} type="button">
            {reviewButtonLabel()}
          </Button>
        </Card>
      )}
      {pendingDelete && (
        <DeleteCsvFileConfigurationDialog
          configuration={pendingDelete}
          onClose={() => setPendingDelete(null)}
          onRemoved={handleConfigurationRemoved}
        />
      )}
    </section>
  )
}

function detectDates(rows: string[][] | null, column: string): DateDetection | null {
  return rows === null || column === ''
    ? null
    : detectDateFormat(rows.map((row, index) =>
      ({ value: row[Number(column)] ?? '', rowNumber: index + 2 })))
}

/** Each row's values in the chosen columns, in the order the server reads them. */
function* amountValues(
  rows: string[][],
  columns: [AmountColumnField, string][],
): Generator<AmountValue> {
  const chosen = columns.filter(([, column]) => column !== '')
  for (const [index, row] of rows.entries()) {
    for (const [field, column] of chosen) {
      yield { value: row[Number(column)] ?? '', rowNumber: index + 2, column: field }
    }
  }
}

/** The values with the date format the file decides; only an ambiguous one is the user's. */
function withDetectedDate(
  fields: CsvFileConfigurationFields,
  detection: DateDetection | null,
): CsvFileConfigurationFields {
  if (detection === null) {
    return fields
  }

  const dateFormat = detection.kind === 'determined'
    ? detection.format
    : detection.kind === 'ambiguous'
      && detection.options.some((option) => option.format === fields.dateFormat)
      ? fields.dateFormat
      : ''
  return dateFormat === fields.dateFormat ? fields : { ...fields, dateFormat }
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

/** In KB below 1 MB, rounded down so a file of the size shown is never refused. */
function formatFileSize(bytes: number): string {
  const megabyte = 1024 * 1024
  const [size, unit] = bytes < megabyte ? [bytes / 1024, 'KB'] : [bytes / megabyte, 'MB']
  // A very small limit keeps two figures rather than showing as 0.
  const digits = size < 1 ? { maximumSignificantDigits: 2 } : { maximumFractionDigits: 2 }
  return `${size.toLocaleString('en-US', { ...digits, roundingMode: 'floor' })} ${unit}`
}

function focusElement(id: string) {
  document.getElementById(id)?.focus()
}

// After the next render, and after a closing dialog has returned focus.
function focusSoon(id: string) {
  window.setTimeout(() => focusElement(id))
}

// The first in the order the panel shows them.
function focusFirstInvalid(errors: CsvFileConfigurationErrors) {
  const first = csvFileConfigurationFieldNames.find((name) => errors[name])
  if (first) {
    focusElement(csvFileConfigurationFieldIds[first])
  }
}

function errorCode(error: Error | null): string | undefined {
  return error instanceof ApiError ? error.problem.errors?.code?.[0] : undefined
}

function errorRow(error: Error | null): string | undefined {
  return error instanceof ApiError ? error.problem.errors?.rowNumber?.[0] : undefined
}

/** Whether the file itself, or one of its rows, was refused. */
function isFileRejection(error: Error | null): boolean {
  return errorRow(error) !== undefined
    || (error instanceof ApiError && error.problem.errors?.file !== undefined)
}

/** The server's failures for the panel's values, keyed by field, if it reported any. */
function serverFieldErrors(error: Error | null): CsvFileConfigurationErrors | undefined {
  if (!(error instanceof ApiError)) {
    return undefined
  }

  const found = csvFileConfigurationFieldNames.flatMap((name) => {
    const message = error.problem.errors?.[name]?.[0]
    return message ? [[name, message] as const] : []
  })
  return found.length > 0 ? Object.fromEntries(found) : undefined
}

// The file was rejected against a saved configuration's columns, formats or values.
function isFileMismatch(error: Error | null): boolean {
  return error instanceof ApiError && error.status === 400
    && (errorRow(error) !== undefined || serverFieldErrors(error) !== undefined)
}

function isMappingCompatible(mapping: ImportMapping, headers: string[]): boolean {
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
}
