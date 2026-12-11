import { useEffect, useId, useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { ErrorMessage } from '@/components/ui/error-message'
import { FloatingField } from '@/components/ui/floating-field'
import { useUnsavedChanges } from '@/components/unsaved-changes/UnsavedChangesProvider'
import type { AccountMortgage } from '@/lib/api/schemas'
import {
  MortgageChangedError,
  MortgageGoneError,
  MortgageUnauthorizedError,
  MortgageValidationError,
  saveAccountMortgage,
} from './api'
import { FormattedNumberField, formatCurrency, formatWholeNumber } from './FormattedNumberField'
import { InterestRatesControl } from './InterestRatesControl'
import {
  canEditDisbursalDate,
  draftToInput,
  draftsEqual,
  localToday,
  openingRowKey,
  mapServerErrors,
  mortgageToDraft,
  validateDraft,
  type DraftErrors,
  type LoanDraft,
} from './loanDraft'

export const DISBURSAL_LOCK_HINT = 'Delete all interest rate changes to edit the disbursal date'
export const SAVE_FAILED_MESSAGE = 'The mortgage could not be saved. Please try again.'
export const CONFLICT_MESSAGE = 'This mortgage was changed elsewhere; reload to see the latest'
export const RELOAD_FAILED_MESSAGE = 'The latest version could not be loaded. Please try again.'

type LoanDetailsFormProps = {
  accountId: string
  /** The account's saved mortgage details, or the empty details (all null, version 0). */
  mortgage: AccountMortgage
  /** A save succeeded; receives the saved details with their new version. */
  onSaved:(mortgage: AccountMortgage) => void
  /** The account is gone (404 on save). */
  onGone: () => void
  /** A save returned 401. */
  onUnauthorized: () => void
  /** Fetches the latest saved details. Rejects when they cannot be loaded. */
  onReload: () => Promise<AccountMortgage>
}

// Errors without a field of their own; the set-level interestRateChanges message also shows in the
// Interest Rates dialog.
const nonFieldKeys = ['version', 'interestRateChanges']
const rateRowKey = /\.(newInterestRate|effectiveDate)$/

/** The Mortgage Details card of an account: its details, the Interest Rates dialog and Save. */
export function LoanDetailsForm({
  accountId,
  mortgage,
  onSaved,
  onGone,
  onUnauthorized,
  onReload,
}: LoanDetailsFormProps) {
  const idPrefix = useId()
  const { isDirty: guardDirty, setDirty, run } = useUnsavedChanges()
  const [baseline, setBaseline] = useState<AccountMortgage>(mortgage)
  const [draft, setDraft] = useState<LoanDraft>(() => mortgageToDraft(mortgage))
  const [seenMortgage, setSeenMortgage] = useState(mortgage)
  const [errors, setErrors] = useState<DraftErrors>({})
  const [saving, setSaving] = useState(false)
  const [saveFailed, setSaveFailed] = useState(false)
  const [conflict, setConflict] = useState(false)
  const [reloading, setReloading] = useState(false)
  const [reloadFailed, setReloadFailed] = useState(false)

  const dirty = !draftsEqual(draft, mortgageToDraft(baseline))

  // Saved values load on first load, a successful save or Reload. A background refetch replaces
  // them only while nothing is being edited, so it never overwrites the user's entries.
  if (mortgage !== seenMortgage) {
    setSeenMortgage(mortgage)
    if (!dirty) {
      setBaseline(mortgage)
      setDraft(mortgageToDraft(mortgage))
    }
  }

  useEffect(() => {
    setDirty(dirty)
  }, [dirty, guardDirty, setDirty])
  useEffect(() => () => setDirty(false), [setDirty])

  const today = localToday()

  function change(patch: Partial<LoanDraft>) {
    setDraft((current) => ({ ...current, ...patch }))
  }

  function adopt(saved: AccountMortgage) {
    setBaseline(saved)
    setDraft(mortgageToDraft(saved))
    setErrors({})
    setSaveFailed(false)
    setConflict(false)
    setReloadFailed(false)
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const clientErrors = validateDraft(draft, today)
    setSaveFailed(false)
    if (Object.keys(clientErrors).length > 0) {
      setErrors(clientErrors)
      return
    }

    setErrors({})
    setSaving(true)
    const { input, rowKeys } = draftToInput(draft)
    try {
      const saved = await saveAccountMortgage(accountId, baseline.version, input)
      setSaving(false)
      adopt(saved)
      onSaved(saved)
    } catch (error) {
      setSaving(false)
      if (error instanceof MortgageValidationError) {
        setErrors(mapServerErrors(error.fieldErrors, rowKeys))
      } else if (error instanceof MortgageChangedError) {
        setConflict(true)
      } else if (error instanceof MortgageGoneError) {
        onGone()
      } else if (error instanceof MortgageUnauthorizedError) {
        onUnauthorized()
      } else {
        setSaveFailed(true)
      }
    }
  }

  async function reload() {
    setReloading(true)
    setReloadFailed(false)
    try {
      const latest = await onReload()
      setReloading(false)
      adopt(latest)
    } catch (error) {
      setReloading(false)
      if (error instanceof MortgageUnauthorizedError) {
        onUnauthorized()
      } else {
        setReloadFailed(true)
      }
    }
  }

  const nonFieldMessages = nonFieldKeys
    .map((key) => errors[key])
    .filter((message): message is string => Boolean(message))
  const fieldErrorKeys = Object.keys(errors).filter((key) => !nonFieldKeys.includes(key))
  const hasFieldErrors = fieldErrorKeys.length > 0
  // Rate rows are only visible in the dialog, so point there when they are the only fields to fix.
  const onlyRateRowErrors = hasFieldErrors && fieldErrorKeys.every((key) => rateRowKey.test(key))
  const showSummary = hasFieldErrors || nonFieldMessages.length > 0

  return (
    <form
      aria-labelledby={`${idPrefix}-heading`}
      className="space-y-4 rounded-card bg-card p-4 xl:p-5"
      noValidate
      onSubmit={(event) => void submit(event)}
    >
      <div className="flex items-center justify-between gap-3">
        <h2 className="text-base font-semibold" id={`${idPrefix}-heading`}>Mortgage Details</h2>
      </div>

      <div className="flex flex-wrap items-start gap-3">
        <FormattedNumberField
          autoComplete="off"
          className="w-full sm:w-56"
          disabled={saving}
          error={errors.openingBalance}
          format={formatCurrency}
          id={`${idPrefix}-balance`}
          inputMode="decimal"
          label="Opening Balance"
          onValueChange={(openingBalance) => change({ openingBalance })}
          value={draft.openingBalance}
        />
        <FloatingField
          className="w-full sm:w-52"
          description={canEditDisbursalDate(draft) ? undefined : { id: `${idPrefix}-disbursal-hint`, text: DISBURSAL_LOCK_HINT }}
          disabled={saving || !canEditDisbursalDate(draft)}
          error={errors.disbursalDate}
          id={`${idPrefix}-disbursal-date`}
          label="Disbursal Date"
          onChange={(event) => change({ disbursalDate: event.currentTarget.value })}
          type="date"
          value={draft.disbursalDate}
        />
        <FormattedNumberField
          autoComplete="off"
          className="w-full sm:w-44"
          decimals={0}
          disabled={saving}
          error={errors.duration}
          format={formatWholeNumber}
          id={`${idPrefix}-duration`}
          inputMode="numeric"
          label="Duration"
          onValueChange={(duration) => change({ duration })}
          value={draft.duration}
        />
        <FloatingField
          as="select"
          className="w-full sm:w-52"
          disabled={saving}
          error={errors.paymentFrequency}
          id={`${idPrefix}-frequency`}
          label="Payment Frequency"
          onChange={(event) => change({
            paymentFrequency: event.currentTarget.value as LoanDraft['paymentFrequency'],
          })}
          value={draft.paymentFrequency}
        >
          <option value="">Choose…</option>
          <option value="Weekly">Weekly</option>
          <option value="Fortnightly">Fortnightly</option>
          <option value="Monthly">Monthly</option>
        </FloatingField>
        <div className="flex min-h-10 items-center">
          <InterestRatesControl
            draft={draft}
            errors={errors}
            onRowsChange={(rows) => {
              change({ rows })
              // The "add the opening interest rate" message goes as soon as that rate exists.
              if (openingRowKey({ ...draft, rows }) !== undefined) {
                setErrors((current) => {
                  const rest = { ...current }
                  delete rest.interestRateChanges
                  return rest
                })
              }
            }}
            saving={saving}
            today={today}
          >
            <Button disabled={saving} type="submit">{saving ? 'Saving…' : 'Save'}</Button>
          </InterestRatesControl>
        </div>
      </div>

      {showSummary && (
        <div className="space-y-1 text-sm text-danger" role="alert">
          {hasFieldErrors && (
            <p>
              {onlyRateRowErrors
                ? 'Correct the interest rate changes in Interest Rates and try again.'
                : 'Correct the highlighted fields and try again.'}
            </p>
          )}
          {nonFieldMessages.map((message) => <p key={message}>{message}</p>)}
        </div>
      )}
      {conflict && (
        <div className="flex flex-wrap items-center gap-3" role="alert">
          <ErrorMessage role="presentation">{CONFLICT_MESSAGE}</ErrorMessage>
          <Button
            disabled={reloading}
            onClick={() => run(() => void reload())}
            type="button"
            variant="secondary"
          >
            {reloading ? 'Reloading…' : 'Reload'}
          </Button>
        </div>
      )}
      {reloadFailed && <ErrorMessage>{RELOAD_FAILED_MESSAGE}</ErrorMessage>}
      {saveFailed && <ErrorMessage>{SAVE_FAILED_MESSAGE}</ErrorMessage>}
    </form>
  )
}
