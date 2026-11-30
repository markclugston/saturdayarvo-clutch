import { describe, expect, it } from 'vitest'
import samples from '@/test/importContentSamples.json'
import type { ImportMapping } from './api'
import {
  importContentError,
  validateImportContent,
  type ImportContentRules,
} from './importContentValidation'

const formats = {
  'dot-decimal-comma-grouping': { decimalSeparator: '.', groupSeparator: ',' },
  'comma-decimal-dot-grouping': { decimalSeparator: ',', groupSeparator: '.' },
}
const minorUnits: Record<string, number> = { AUD: 2, JPY: 0, USD: 2 }

function bytesOf(sample: { text?: string; base64?: string }): Uint8Array {
  return sample.base64 === undefined
    ? new TextEncoder().encode(sample.text)
    : Uint8Array.from(atob(sample.base64), (character) => character.charCodeAt(0))
}

function rulesFor(sample: (typeof samples)[number]): ImportContentRules {
  const mapping = sample.mapping as ImportMapping
  return {
    mapping,
    currency: { code: sample.currency, minorUnits: minorUnits[sample.currency]! },
    amountFormat: formats[mapping.numberFormat as keyof typeof formats],
    currencyCodes: Object.keys(minorUnits),
    maximumRows: sample.maximumRows,
  }
}

const signed = samples[0]!

describe('validateImportContent', () => {
  it.each(samples)('gives the server outcome: $name', (sample) => {
    expect(validateImportContent(bytesOf(sample), rulesFor(sample))).toEqual(sample.expected)
  })

  it('leaves the row limit to the server when it is unknown', () => {
    const rows = Array.from({ length: 20_000 }, () => '15/01/2025,Market,10.00')
    const bytes = new TextEncoder().encode(['Date,Description,Amount', ...rows].join('\n'))

    expect(validateImportContent(bytes, { ...rulesFor(signed), maximumRows: undefined })).toBeNull()
  })

  it('never repeats file content in a failure', () => {
    const bytes = new TextEncoder().encode(
      'Date,Description,Amount\n15/01/2025,Paid 4111 1111 1111 1111,secret')

    expect(JSON.stringify(validateImportContent(bytes, rulesFor(signed))))
      .not.toMatch(/4111|secret|Paid/)
  })
})

describe('importContentError', () => {
  it('reports a row failure as the server does', () => {
    const error = importContentError(
      { code: 'InvalidDate', message: 'Bad date.', rowNumber: 3, field: 'TransactionDate' })

    expect(error.status).toBe(400)
    expect(error.problem).toEqual({
      status: 400,
      title: 'The import file could not be reviewed.',
      detail: 'Bad date.',
      errors: { rowNumber: ['3'], field: ['TransactionDate'] },
    })
  })

  it.each(['EmptyFile', 'MalformedCsv', 'InvalidHeader'])('names the file for %s', (code) => {
    expect(importContentError({ code, message: 'Bad file.' }).problem.errors)
      .toEqual({ file: ['Bad file.'] })
  })

  it('reports the row limit as too large', () => {
    expect(importContentError(
      { code: 'RowLimitExceeded', message: 'Too many.', rowNumber: 4 }).status).toBe(413)
  })
})
