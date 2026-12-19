import { describe, expect, it } from 'vitest'
import samples from '@/test/transactionNoteSamples.json'
import { validateTransactionNote } from './transactionNoteValidation'

describe('validateTransactionNote', () => {
  // The server judges the same samples (TransactionNoteValidatorTests).
  it.each(samples)('judges $name as the server does', ({ input, repeat, around, length, error }) => {
    const text = input === null ? null : `${around ?? ''}${input.repeat(repeat)}${around ?? ''}`

    const result = validateTransactionNote(text)

    expect(result.error).toBe(error ?? undefined)
    expect(result.text).toHaveLength(length)
  })
})
