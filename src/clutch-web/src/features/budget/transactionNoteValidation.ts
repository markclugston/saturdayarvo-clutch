import { trimLikeServer } from '@/lib/serverText'

export const TRANSACTION_NOTE_MAXIMUM_LENGTH = 500
export const TRANSACTION_NOTE_REQUIRED = 'Enter a note.'
export const TRANSACTION_NOTE_TOO_LONG = 'Enter a note of up to 500 characters.'

/**
 * The note text rule, as `TransactionNoteValidator` applies it on the server (SEC-004): the text as
 * it is stored, and the message when it cannot be. Both read `transactionNoteSamples.json`.
 */
export function validateTransactionNote(text: string | null | undefined): { text: string, error: string | undefined } {
  const trimmed = trimLikeServer(text ?? '')
  const error = trimmed.length === 0
    ? TRANSACTION_NOTE_REQUIRED
    : trimmed.length > TRANSACTION_NOTE_MAXIMUM_LENGTH ? TRANSACTION_NOTE_TOO_LONG : undefined
  return { text: trimmed, error }
}
