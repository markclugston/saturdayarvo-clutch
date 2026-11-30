import { describe, expect, it } from 'vitest'
import { readCsvHeaders } from './readCsvHeaders'

const headerRule =
  'The header row must name every column, with up to 100 columns of 200 characters or fewer.'
const malformed = 'The file is malformed or does not match the selected delimiter.'

const fileOf = (contents: string) => new File([contents], 'transactions.csv', { type: 'text/csv' })

describe('readCsvHeaders', () => {
  it('reads only the quoted CSV header record', async () => {
    const file = fileOf(
      'Date,"Bank, description",Amount\n2025-01-15,"Card transaction",123.45')

    await expect(readCsvHeaders(file)).resolves.toEqual([
      'Date',
      'Bank, description',
      'Amount',
    ])
  })

  it('splits on commas only, as the server does', async () => {
    await expect(readCsvHeaders(fileOf('Date;Description\n1;2')))
      .resolves.toEqual(['Date;Description'])
  })

  it('accepts a single column and trims names', async () => {
    await expect(readCsvHeaders(fileOf('\n"  Date  "\n'))).resolves.toEqual(['Date'])
  })

  it('reads a header longer than the first slice of the file', async () => {
    const contents = `${'\n'.repeat(300_000)}Date,Amount\n1,2`

    await expect(readCsvHeaders(fileOf(contents))).resolves.toEqual(['Date', 'Amount'])
  })

  it('reads the header of a large file', async () => {
    const contents = `Date,Amount\n${'1,2\n'.repeat(100_000)}`

    await expect(readCsvHeaders(fileOf(contents))).resolves.toEqual(['Date', 'Amount'])
  })

  it.each([
    ['101 columns', Array.from({ length: 101 }, (_, index) => `c${index}`).join(','), headerRule],
    ['an unnamed column', 'Date,,Amount', headerRule],
    ['a name of 201 characters', `Date,${'d'.repeat(201)}`, headerRule],
    ['an unclosed quote', '"Date,Description\ntransaction,private', malformed],
    ['nothing', '', 'The file does not contain a header row.'],
  ])('refuses %s with the server reason, without file content', async (_, contents, message) => {
    await expect(readCsvHeaders(fileOf(contents))).rejects.toThrow(message)
  })

  it('reports a file that cannot be read', async () => {
    const file = fileOf('Date\n1')
    Object.defineProperty(file, 'slice', {
      value: () => ({ arrayBuffer: () => Promise.reject(new Error('gone')) }),
    })

    await expect(readCsvHeaders(file)).rejects.toThrow('The selected file could not be read.')
  })
})
