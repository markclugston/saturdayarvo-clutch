import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { flushSync } from 'react-dom'
import { Button } from '@/components/ui/button'
import { Card, CardTitle } from '@/components/ui/card'
import { ErrorMessage } from '@/components/ui/error-message'
import { FloatingField } from '@/components/ui/floating-field'
import { PageHeading } from '@/components/ui/page-heading'
import { ApiError } from '@/lib/api/client'
import {
  maximumDescriptionLength,
  validateAccountDescription,
  validateCurrencyCode,
} from './accountDescriptionValidation'
import { createAccount, getAccounts, getCurrencies } from './api'

type AccountsPageProps = {
  onSelectAccount: (accountId: string) => void
}

type FieldErrors = { description?: string; currencyCode?: string }

export function AccountsPage({ onSelectAccount }: AccountsPageProps) {
  const queryClient = useQueryClient()
  const [description, setDescription] = useState('')
  const [currencyCode, setCurrencyCode] = useState('')
  const [errors, setErrors] = useState<FieldErrors>({})
  const accountsQuery = useQuery({
    queryKey: ['accounts'],
    queryFn: getAccounts,
  })
  const currenciesQuery = useQuery({
    queryKey: ['currencies'],
    queryFn: getCurrencies,
  })
  const createMutation = useMutation({
    mutationFn: () => createAccount(description, currencyCode),
    onSuccess: async (account) => {
      setDescription('')
      await queryClient.invalidateQueries({ queryKey: ['accounts'] })
      onSelectAccount(account.id)
    },
  })

  /** Shows the errors and moves to the first failing field, which then reads its message out. */
  function showErrors(form: HTMLFormElement, found: FieldErrors) {
    // Rendered first, so the field is already described by its message when it takes focus.
    flushSync(() => setErrors(found))
    form.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus()
  }

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (createMutation.isPending) {
      return
    }

    const form = event.currentTarget
    const found: FieldErrors = {
      description: validateAccountDescription(description),
      currencyCode: validateCurrencyCode(currencyCode),
    }
    showErrors(form, found)
    if (found.description || found.currencyCode) {
      createMutation.reset()
      return
    }

    createMutation.mutate(undefined, {
      onError: (error) => showErrors(form, serverFieldErrors(error)),
    })
  }

  if (accountsQuery.isPending || currenciesQuery.isPending) {
    return <p className="text-fg-secondary" role="status">Loading accounts…</p>
  }

  if (accountsQuery.isError) {
    return <ErrorMessage>{getErrorMessage(accountsQuery.error)}</ErrorMessage>
  }

  if (currenciesQuery.isError) {
    return <ErrorMessage>{getErrorMessage(currenciesQuery.error)}</ErrorMessage>
  }

  const accountRows = accountsQuery.data.flatMap((account) => {
    const currency = currenciesQuery.data.find(
      (supportedCurrency) => supportedCurrency.code === account.currencyCode,
    )
    return currency ? [{ account, currency }] : []
  })

  if (accountRows.length !== accountsQuery.data.length) {
    return <ErrorMessage>An account has a currency that is not supported.</ErrorMessage>
  }

  return (
    <section aria-labelledby="accounts-heading" className="max-w-5xl space-y-4">
      <div>
        <PageHeading id="accounts-heading">
          Your Accounts
        </PageHeading>
        <p className="mt-2 text-fg-secondary">Each account keeps its own currency and transactions.</p>
      </div>

      {accountRows.length > 0 && (
        <Card className="w-fit max-w-full">
          <ul className="flex flex-wrap gap-3">
            {accountRows.map(({ account, currency }) => (
              <li className="w-full min-w-0 sm:w-[16.875rem] xl:w-[16.375rem]" key={account.id}>
                <button
                  className="w-full cursor-pointer rounded-control bg-raised p-4 text-left transition-colors hover:bg-hover focus-visible:focus-ring"
                  onClick={() => onSelectAccount(account.id)}
                  type="button"
                >
                  <span className="block break-words font-medium">{account.description}</span>
                  <span className="mt-1 block break-words text-sm text-fg-secondary">
                    {currency.name} ({account.currencyCode})
                  </span>
                </button>
              </li>
            ))}
          </ul>
        </Card>
      )}

      <Card as="form" className="max-w-xl space-y-4" noValidate onSubmit={submit}>
        <CardTitle as="h2">Add an Account</CardTitle>
        <FloatingField
          autoComplete="off"
          error={errors.description}
          id="account-description"
          label="Account Description"
          maxLength={maximumDescriptionLength}
          onChange={(event) => {
            setDescription(event.currentTarget.value)
            setErrors((current) => ({ ...current, description: undefined }))
          }}
          required
          value={description}
        />
        <FloatingField
          as="select"
          error={errors.currencyCode}
          id="account-currency"
          label="Currency"
          onChange={(event) => {
            setCurrencyCode(event.currentTarget.value)
            setErrors((current) => ({ ...current, currencyCode: undefined }))
          }}
          required
          value={currencyCode}
        >
          <option value="">Select a currency</option>
          {currenciesQuery.data.map((currency) => (
            <option key={currency.code} value={currency.code}>
              {currency.name} ({currency.code})
            </option>
          ))}
        </FloatingField>
        <Button disabled={createMutation.isPending} type="submit">
          {createMutation.isPending ? 'Saving…' : 'Add Account'}
        </Button>
        {createMutation.isError && namesNoField(createMutation.error) && (
          <ErrorMessage>{getErrorMessage(createMutation.error)}</ErrorMessage>
        )}
      </Card>
    </section>
  )
}

function serverFieldErrors(error: Error): FieldErrors {
  const errors = error instanceof ApiError ? error.problem.errors : undefined
  return {
    description: errors?.description?.[0],
    currencyCode: errors?.currencyCode?.[0],
  }
}

/** Whether any part of a rejection has no field to show it, so the form must. */
function namesNoField(error: Error): boolean {
  const keys = error instanceof ApiError ? Object.keys(error.problem.errors ?? {}) : []
  return keys.length === 0 || keys.some((key) => key !== 'description' && key !== 'currencyCode')
}

function getErrorMessage(error: Error): string {
  return error instanceof ApiError
    ? error.problem.detail ?? error.problem.title ?? 'The request could not be completed.'
    : 'The request could not be completed.'
}
