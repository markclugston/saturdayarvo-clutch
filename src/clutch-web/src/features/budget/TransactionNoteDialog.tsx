import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogBackdrop, DialogPopup, DialogPortal, DialogTitle } from '@/components/ui/dialog'
import { ErrorMessage } from '@/components/ui/error-message'
import { FloatingField } from '@/components/ui/floating-field'
import { RadioGroup, RadioGroupItem } from '@/components/ui/radio-group'
import { ApiError } from '@/lib/api/client'
import type { BudgetTransaction, TransactionNote, TransactionNoteCoverage } from '@/lib/api/schemas'
import { addNote, saveNote } from './api'
import { TRANSACTION_NOTE_MAXIMUM_LENGTH, validateTransactionNote } from './transactionNoteValidation'
import { noteCoverageLabels } from './transactionNotes'

const CHANGED_MESSAGE = 'This note was changed elsewhere; reload to see the latest'
const FAILED_MESSAGE = 'Unable to save the note. Please try again.'
const FIELD_ID = 'transaction-note'
const field = () => document.getElementById(FIELD_ID)

type TransactionNoteDialogProps = {
  item: BudgetTransaction
  month: string
  /** The note opened from its line; absent from the row button, which opens the row's first note. */
  note?: TransactionNote
  onClose: () => void
}

/**
 * A transaction's notes, one coverage at a time: the chosen coverage's note to edit or clear, or an
 * empty box to add it (077 contracts/transaction-notes-ui.md).
 */
export function TransactionNoteDialog({ item, month, note, onClose }: TransactionNoteDialogProps) {
  const queryClient = useQueryClient()
  const choices = item.noteCoverages
  const [coverage, setCoverage] = useState<TransactionNoteCoverage>(
    () => note?.coverage ?? item.notes[0]?.coverage ?? choices[0]!,
  )
  // What has been typed for each coverage, so choosing another and back loses nothing.
  const [drafts, setDrafts] = useState<Partial<Record<TransactionNoteCoverage, string>>>({})
  const existing = note?.coverage === coverage ? note : item.notes.find((candidate) => candidate.coverage === coverage)
  const text = drafts[coverage] ?? existing?.text ?? ''
  const [clientError, setClientError] = useState<string>()

  const save = useMutation<unknown, Error, string>({
    mutationFn: (trimmed) => existing
      ? saveNote(existing.id, { text: trimmed, version: existing.version })
      : addNote({ transactionId: item.id, coverage, text: trimmed }),
    onSuccess: async () => {
      // Every covered row shows the change.
      await queryClient.invalidateQueries({ queryKey: ['budget-review', month] })
      onClose()
    },
  })

  const failure = save.error instanceof ApiError ? save.error : undefined
  const serverErrors = failure?.status === 400 ? failure.problem.errors : undefined
  const textError = clientError ?? serverErrors?.text?.join(' ')
  const otherErrors = [serverErrors?.transactionId, serverErrors?.version].flatMap((messages) => messages ?? [])
  const message = !save.isError
    ? undefined
    : failure?.status === 409
      ? CHANGED_MESSAGE
      : serverErrors ? otherErrors.join(' ') || undefined : FAILED_MESSAGE
  const length = validateTransactionNote(text).text.length

  function submit(event: FormEvent) {
    event.preventDefault()
    const validated = validateTransactionNote(text)
    // A cleared note is removed; a new one needs text.
    const error = existing && validated.text === '' ? undefined : validated.error
    setClientError(error)
    save.reset()
    if (error) {
      field()?.focus()
      return
    }
    save.mutate(validated.text)
  }

  return (
    <Dialog
      open
      modal
      disablePointerDismissal
      onOpenChange={(_open, details) => {
        details.cancel()
        if (!save.isPending) {
          onClose()
        }
      }}
    >
      <DialogPortal>
        <DialogBackdrop />
        <DialogPopup className="space-y-4 p-6" initialFocus={field}>
          <DialogTitle>{existing ? 'Edit Note' : 'Add Note'}</DialogTitle>
          <p className="break-words text-sm text-fg-secondary">{item.description}</p>
          <form className="space-y-4" noValidate onSubmit={submit}>
            <div>
              <p className="text-xs text-fg-secondary" id="note-coverage-label">Covers</p>
              {choices.length > 1 ? (
                <RadioGroup
                  aria-labelledby="note-coverage-label"
                  disabled={save.isPending}
                  onValueChange={(value) => {
                    setCoverage(value as TransactionNoteCoverage)
                    setClientError(undefined)
                    save.reset()
                  }}
                  value={coverage}
                >
                  {choices.map((choice) => (
                    <label className="flex cursor-pointer items-center gap-1 text-sm" key={choice}>
                      <RadioGroupItem value={choice} />
                      {noteCoverageLabels[choice]}
                    </label>
                  ))}
                </RadioGroup>
              ) : (
                <p className="text-sm">{noteCoverageLabels[coverage]}</p>
              )}
              {serverErrors?.coverage && <ErrorMessage>{serverErrors.coverage.join(' ')}</ErrorMessage>}
            </div>
            <FloatingField
              as="textarea"
              autoComplete="off"
              description={{ id: 'note-length', text: `${length} / ${TRANSACTION_NOTE_MAXIMUM_LENGTH}` }}
              error={textError}
              id={FIELD_ID}
              label="Note"
              onChange={(event) => {
                setDrafts({ ...drafts, [coverage]: event.target.value })
                setClientError(undefined)
              }}
              readOnly={save.isPending}
              value={text}
            />
            {message && <ErrorMessage>{message}</ErrorMessage>}
            <div className="flex flex-wrap gap-2">
              <Button disabled={save.isPending} type="submit">{save.isPending ? 'Saving…' : 'Save'}</Button>
              <Button disabled={save.isPending} onClick={onClose} type="button" variant="secondary">Cancel</Button>
            </div>
          </form>
        </DialogPopup>
      </DialogPortal>
    </Dialog>
  )
}
