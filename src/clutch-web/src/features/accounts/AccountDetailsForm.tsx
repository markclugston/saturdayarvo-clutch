import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { flushSync } from 'react-dom'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { ErrorMessage } from '@/components/ui/error-message'
import { FloatingField } from '@/components/ui/floating-field'
import { FormattedNumberField } from '@/features/mortgages/FormattedNumberField'
import { localToday } from '@/features/mortgages/loanDraft'
import { parseDate } from '@/features/mortgages/repaymentDates'
import { ApiError } from '@/lib/api/client'
import type { Account, AvailableBalanceItem, Currency } from '@/lib/api/schemas'
import { formatCurrencyAmount } from '@/lib/formatCurrencyAmount'
import { maximumDescriptionLength, validateAccountDescription } from './accountDescriptionValidation'
import { updateAccountDescription } from './api'
import { DeleteAccountControl } from './DeleteAccountControl'
import { useAvailableBalances, useCreateAvailableBalance } from './useAvailableBalances'

export const FORM_NAME = 'Account and Available Balance'
export const DESCRIPTION_FAILED_MESSAGE = 'The description could not be saved. Please try again.'
export const BALANCE_FAILED_MESSAGE = 'The available balance could not be saved. Please try again.'

const MAXIMUM_AMOUNT = 999999999999.99
/** A typed amount that stands for a number; a lone sign or point does not. */
const completeAmount = /^-?(\d+(\.\d*)?|\.\d+)$/

type BalanceDraft = { balanceDate: string; amount: string }
type FieldErrors = { description?: string; balanceDate?: string; amount?: string }

const emptyBalance: BalanceDraft = { balanceDate: '', amount: '' }

type AccountDetailsFormProps = {
  account: Pick<Account, 'id' | 'description'>
  currency: Pick<Currency, 'code' | 'minorUnits'>
  onDeleted: () => void
}

/**
 * The account's description and, on the line beneath, an optional available balance, saved
 * together by one Save (spec FR-003, FR-004). Each is its own request, so one can fail alone.
 */
export function AccountDetailsForm({ account, currency, onDeleted }: AccountDetailsFormProps) {
  const accountId = account.id
  const queryClient = useQueryClient()
  const [description, setDescription] = useState<string | null>(null)
  const [balance, setBalance] = useState(emptyBalance)
  const [errors, setErrors] = useState<FieldErrors>({})
  const balances = useAvailableBalances(accountId)
  const createBalance = useCreateAvailableBalance(accountId)
  const updateDescription = useMutation({
    mutationFn: (updated: string) => updateAccountDescription(accountId, updated),
    onSuccess: async () => {
      setDescription(null)
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['account', accountId] }),
        queryClient.invalidateQueries({ queryKey: ['accounts'] }),
      ])
    },
  })
  const today = localToday()

  const displayedDescription = description ?? account.description
  const descriptionChanged = displayedDescription !== account.description
  const balanceEntered = balance.balanceDate !== '' || balance.amount !== ''
  const pending = updateDescription.isPending || createBalance.isPending

  function changeBalance(field: keyof BalanceDraft, value: string) {
    setBalance((current) => ({ ...current, [field]: value }))
    setErrors((current) => ({ ...current, [field]: undefined }))
  }

  /** Shows the errors and moves to the first failing field, which then reads its message out. */
  function showErrors(form: HTMLFormElement, update: (current: FieldErrors) => FieldErrors) {
    // Rendered first, so the field is already described by its message when it takes focus.
    flushSync(() => setErrors(update))
    form.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus()
  }

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (pending || (!descriptionChanged && !balanceEntered)) {
      return
    }

    const form = event.currentTarget
    const found: FieldErrors = {
      description: descriptionChanged ? validateAccountDescription(displayedDescription) : undefined,
      ...(balanceEntered ? validateBalance(balance, today, balances.data ?? []) : {}),
    }
    showErrors(form, () => found)
    if (hasErrors(found)) {
      updateDescription.reset()
      createBalance.reset()
      return
    }

    if (descriptionChanged) {
      updateDescription.mutate(displayedDescription, {
        onError: (error) => showErrors(form, (current) => ({
          ...current,
          ...serverFieldErrors(error, ['description']),
        })),
      })
    } else {
      updateDescription.reset()
    }

    if (balanceEntered) {
      createBalance.mutate(
        { balanceDate: balance.balanceDate, amount: Number(balance.amount) },
        {
          onSuccess: () => setBalance(emptyBalance),
          onError: (error) => showErrors(form, (current) => ({
            ...current,
            ...serverFieldErrors(error, ['balanceDate', 'amount']),
          })),
        },
      )
    } else {
      createBalance.reset()
    }
  }

  // A rejection that names no field is shown for the whole form.
  const failures = [
    formFailure(updateDescription.error, ['description'], DESCRIPTION_FAILED_MESSAGE),
    formFailure(createBalance.error, ['balanceDate', 'amount'], BALANCE_FAILED_MESSAGE),
  ].filter((message): message is string => message !== null)

  return (
    <Card aria-label={FORM_NAME} as="form" className="space-y-4" noValidate onSubmit={submit}>
      <FloatingField
        error={errors.description}
        id="edit-account-description"
        label="Account Description"
        maxLength={maximumDescriptionLength}
        onChange={(event) => {
          setDescription(event.currentTarget.value)
          setErrors((current) => ({ ...current, description: undefined }))
        }}
        required
        value={displayedDescription}
      />
      {/* Wraps onto further lines when the card is too narrow for one. */}
      <div className="flex flex-wrap items-start gap-4" data-testid="available-balance-line">
        <FloatingField
          className="w-44 max-w-full"
          error={errors.balanceDate}
          id="available-balance-date"
          label="Available Balance Date"
          max={today}
          onChange={(event) => changeBalance('balanceDate', event.currentTarget.value)}
          type="date"
          value={balance.balanceDate}
        />
        <FormattedNumberField
          allowNegative
          autoComplete="off"
          className="w-56 max-w-full"
          decimals={currency.minorUnits}
          error={errors.amount}
          format={(raw) => formatEntry(raw, currency.code)}
          id="available-balance-amount"
          label="Available Balance"
          onValueChange={(value) => changeBalance('amount', value)}
          value={balance.amount}
        />
        <Button disabled={pending || (!descriptionChanged && !balanceEntered)} type="submit">
          {pending ? 'Saving…' : 'Save'}
        </Button>
        <DeleteAccountControl account={account} onDeleted={onDeleted} />
      </div>
      {failures.map((message) => <ErrorMessage key={message}>{message}</ErrorMessage>)}
    </Card>
  )
}

/** A complete amount in the account currency; anything partial is shown as typed. */
function formatEntry(raw: string, currencyCode: string): string {
  if (!completeAmount.test(raw)) {
    return raw
  }
  // `-.5` and `12.` are amounts; the formatter wants `-0.5` and `12`.
  return formatCurrencyAmount(raw.replace(/^(-?)\./, '$10.').replace(/\.$/, ''), currencyCode)
}

// The server's rules (contracts/available-balances.md). The amount field already refuses more
// decimal places than the currency has.
function validateBalance(draft: BalanceDraft, today: string, saved: AvailableBalanceItem[]): FieldErrors {
  const errors: FieldErrors = {}

  if (parseDate(draft.balanceDate) === null) {
    errors.balanceDate = 'Enter a valid date'
  } else if (draft.balanceDate > today) {
    errors.balanceDate = 'Enter a date that is not in the future'
  } else if (saved.some((item) => item.balanceDate === draft.balanceDate)) {
    errors.balanceDate = 'An available balance already exists for this date'
  }

  if (!completeAmount.test(draft.amount)) {
    errors.amount = 'Enter an amount'
  } else if (Math.abs(Number(draft.amount)) > MAXIMUM_AMOUNT) {
    errors.amount = 'Enter an amount between -999,999,999,999.99 and 999,999,999,999.99'
  }

  return errors
}

function serverFieldErrors(error: Error, fields: (keyof FieldErrors)[]): FieldErrors {
  if (!(error instanceof ApiError)) {
    return {}
  }
  return Object.fromEntries(fields.map((field) => [field, error.problem.errors?.[field]?.[0]]))
}

function hasErrors(errors: FieldErrors): boolean {
  return Boolean(errors.description ?? errors.balanceDate ?? errors.amount)
}

function formFailure(error: Error | null, fields: (keyof FieldErrors)[], fallback: string): string | null {
  if (!error || hasErrors(serverFieldErrors(error, fields))) {
    return null
  }
  return error instanceof ApiError
    ? error.problem.detail ?? error.problem.title ?? fallback
    : fallback
}
