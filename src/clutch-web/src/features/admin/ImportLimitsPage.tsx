import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { flushSync } from 'react-dom'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { ErrorMessage } from '@/components/ui/error-message'
import { PageHeading } from '@/components/ui/page-heading'
import { FormattedNumberField, formatWholeNumber } from '@/features/mortgages/FormattedNumberField'
import { ApiError } from '@/lib/api/client'
import type { ImportLimits } from '@/lib/api/schemas'
import { getImportLimits, updateImportLimits } from './api'

type ImportLimitsPageProps = {
  onBack: () => void
}

type LimitKey = keyof ImportLimits
type Draft = Record<LimitKey, string>
type FieldErrors = Partial<Record<LimitKey, string>>

const fields: { key: LimitKey; id: string; label: string }[] = [
  { key: 'maxFileSizeBytes', id: 'max-file-size', label: 'Maximum File Size (Bytes)' },
  { key: 'maxRowsPerImport', id: 'max-rows', label: 'Maximum Rows per Import' },
  { key: 'maxImportAttemptsPerUserPerMinute', id: 'max-attempts', label: 'Maximum Attempts per User per Minute' },
]

// The largest value the server can store.
const MAXIMUM_LIMIT = 2_147_483_647

export function ImportLimitsPage({ onBack }: ImportLimitsPageProps) {
  const queryClient = useQueryClient()
  const [draft, setDraft] = useState<Draft | null>(null)
  const [errors, setErrors] = useState<FieldErrors>({})
  const limitsQuery = useQuery({
    queryKey: ['admin', 'import-limits'],
    queryFn: getImportLimits,
  })
  const updateMutation = useMutation({
    mutationFn: updateImportLimits,
    onSuccess: async (limits) => {
      setDraft(null)
      queryClient.setQueryData(['admin', 'import-limits'], limits)
      await queryClient.invalidateQueries({ queryKey: ['admin', 'import-limits'] })
    },
    onError: (error) => showErrors(serverFieldErrors(error)),
  })

  if (limitsQuery.isPending) {
    return <p className="text-fg-secondary" role="status">Loading import limits…</p>
  }

  if (limitsQuery.isError) {
    return <ErrorMessage>{getErrorMessage(limitsQuery.error)}</ErrorMessage>
  }

  const limits = limitsQuery.data
  if (!limits) {
    return <ErrorMessage>Import limits are unavailable.</ErrorMessage>
  }

  const displayedValues = draft ?? toDraft(limits)

  /** Shows the errors and moves to the first failing field, which then reads its message out. */
  function showErrors(found: FieldErrors) {
    // Rendered first, so the field is already described by its message when it takes focus.
    flushSync(() => setErrors(found))
    const first = fields.find((field) => found[field.key])
    if (first) {
      document.getElementById(first.id)?.focus()
    }
  }

  function changeValue(key: LimitKey, value: string) {
    setDraft({ ...displayedValues, [key]: value })
    setErrors((current) => ({ ...current, [key]: undefined }))
  }

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!draft || updateMutation.isPending) {
      return
    }

    const found = validate(draft)
    showErrors(found)
    if (Object.keys(found).length > 0) {
      updateMutation.reset()
      return
    }

    updateMutation.mutate(toLimits(draft))
  }

  return (
    <section aria-labelledby="admin-limits-heading" className="max-w-xl space-y-4">
      <Button onClick={onBack} type="button" variant="secondary">
        Back to the Application
      </Button>
      <div>
        <PageHeading id="admin-limits-heading">
          Import Limits
        </PageHeading>
        <p className="mt-2 text-fg-secondary">
          These shared settings take effect immediately for all imports.
        </p>
      </div>
      <Card as="form" className="space-y-4" noValidate onSubmit={submit}>
        {fields.map(({ key, id, label }) => (
          <FormattedNumberField
            autoComplete="off"
            decimals={0}
            error={errors[key]}
            format={formatWholeNumber}
            id={id}
            inputMode="numeric"
            key={key}
            label={label}
            onValueChange={(value) => changeValue(key, value)}
            value={displayedValues[key]}
          />
        ))}
        <Button disabled={!draft || updateMutation.isPending} type="submit">
          {updateMutation.isPending ? 'Saving…' : 'Save Limits'}
        </Button>
        {updateMutation.isError && namesNoField(updateMutation.error) && (
          <ErrorMessage>{getErrorMessage(updateMutation.error)}</ErrorMessage>
        )}
      </Card>
    </section>
  )
}

function toDraft(limits: ImportLimits): Draft {
  return {
    maxFileSizeBytes: String(limits.maxFileSizeBytes),
    maxRowsPerImport: String(limits.maxRowsPerImport),
    maxImportAttemptsPerUserPerMinute: String(limits.maxImportAttemptsPerUserPerMinute),
  }
}

function toLimits(draft: Draft): ImportLimits {
  return {
    maxFileSizeBytes: Number(draft.maxFileSizeBytes),
    maxRowsPerImport: Number(draft.maxRowsPerImport),
    maxImportAttemptsPerUserPerMinute: Number(draft.maxImportAttemptsPerUserPerMinute),
  }
}

// The fields admit digits only, so a draft is empty or a whole number of 0 or more.
function validate(draft: Draft): FieldErrors {
  const errors: FieldErrors = {}
  for (const { key } of fields) {
    const value = Number(draft[key])
    if (value < 1) {
      errors[key] = 'Enter a whole number of 1 or more'
    } else if (value > MAXIMUM_LIMIT) {
      errors[key] = 'Enter a whole number no larger than 2,147,483,647'
    }
  }
  return errors
}

/** The field a server error key names; the server's keys differ only in letter case. */
function fieldFor(serverKey: string) {
  return fields.find((field) => field.key.toLowerCase() === serverKey.toLowerCase())
}

function serverFieldErrors(error: Error): FieldErrors {
  const errors: FieldErrors = {}
  if (error instanceof ApiError) {
    for (const [serverKey, messages] of Object.entries(error.problem.errors ?? {})) {
      const field = fieldFor(serverKey)
      if (field) {
        errors[field.key] = messages[0]
      }
    }
  }
  return errors
}

/** Whether any part of a rejection has no field to show it, so the form must. */
function namesNoField(error: Error): boolean {
  const keys = error instanceof ApiError ? Object.keys(error.problem.errors ?? {}) : []
  return keys.length === 0 || keys.some((key) => !fieldFor(key))
}

function getErrorMessage(error: Error): string {
  return error instanceof ApiError
    ? error.problem.detail ?? error.problem.title ?? 'The request could not be completed.'
    : 'The request could not be completed.'
}
