// The browser copy of the import file's content rules (CsvImportParser on the server), applied in
// the same order so the first failure is the same. Both are tested on
// src/test/importContentSamples.json. The server enforces them again.
import { ApiError } from '@/lib/api/client'
import { containsFinancialIdentifier } from '@/lib/financialIdentifier'
import { trimLikeServer } from '@/lib/serverText'
import type { ImportMapping } from './api'
import { csvRecords, decodeCsv } from './parseCsv'

const maximumColumnCount = 100
const maximumColumnNameLength = 200
const maximumDescriptionLength = 200
const maximumCellLength = 4096

const wholeFileCodes = new Set(['EmptyFile', 'MalformedCsv', 'InvalidHeader', 'UnreadableFile'])

const messages = {
  noHeader: 'The file does not contain a header row.',
  noRows: 'The file does not contain any transaction rows.',
  header: 'The header row must name every column, with up to 100 columns of 200 characters or fewer.',
  malformed: 'The file is malformed or does not match the selected delimiter.',
  encoding: 'The file must use a supported text encoding.',
  rowLimit: 'The file exceeds the configured row limit.',
  row: 'A mapped value is missing or invalid.',
  description:
    'A transaction description must be non-empty, at most 200 characters, and must not contain financial identifiers.',
  date: 'A transaction date does not match the selected date format.',
  direction: 'A transaction direction does not match the selected mapping.',
  mapping: 'The column mapping is invalid.',
}

export type ImportContentFailure = {
  code: string
  message: string
  rowNumber?: number
  field?: string
}

export type ImportContentRules = {
  /** A mapping that fits the file's header and the account currency. */
  mapping: ImportMapping
  currency: { code: string; minorUnits: number }
  amountFormat: { decimalSeparator: string; groupSeparator: string }
  /** Every supported currency, as a code beside an amount must be the account's. */
  currencyCodes: string[]
  /** Undefined when the limit could not be read, which leaves it to the server. */
  maximumRows: number | undefined
}

/** Stops the check at the first failure. */
class Refused extends Error {
  readonly failure: ImportContentFailure

  constructor(failure: ImportContentFailure) {
    super(failure.message)
    this.failure = failure
  }
}

function refuse(code: string, message: string, rowNumber?: number, field?: string): never {
  throw new Refused({ code, message, rowNumber, field })
}

/** The header names as the server reads them, or the reason the header is refused. */
export function checkHeader(fields: string[] | null | undefined): ImportContentFailure | string[] {
  if (fields === undefined) {
    return { code: 'EmptyFile', message: messages.noHeader }
  }

  if (fields === null) {
    return { code: 'MalformedCsv', message: messages.malformed }
  }

  const names = fields.map(trimLikeServer)
  return names.length > maximumColumnCount
    || names.some((name) => name === '' || name.length > maximumColumnNameLength)
    ? { code: 'InvalidHeader', message: messages.header }
    : names
}

/** The first rule the file breaks, or null when the server would read every row. */
export function validateImportContent(
  bytes: Uint8Array,
  rules: ImportContentRules,
): ImportContentFailure | null {
  const text = decodeCsv(bytes)
  if (text === null) {
    return { code: 'MalformedCsv', message: messages.encoding }
  }

  const records = csvRecords(text)
  const header = checkHeader(records.next().value?.fields)
  if (!Array.isArray(header)) {
    return header
  }

  if (mappedColumns(rules.mapping).some((column) => column >= header.length)) {
    return { code: 'InvalidMapping', message: messages.mapping, field: 'Columns' }
  }

  try {
    let rowNumber = 1
    for (const { fields } of records) {
      rowNumber++
      if (rules.maximumRows !== undefined && rowNumber - 2 >= rules.maximumRows) {
        refuse('RowLimitExceeded', messages.rowLimit, rowNumber)
      }

      if (fields === null) {
        refuse('MalformedCsv', messages.malformed)
      }

      if (fields.length < header.length) {
        refuse('InvalidRow', messages.row, rowNumber, 'Columns')
      }

      checkRow(fields, rowNumber, rules)
    }

    return rowNumber === 1 ? { code: 'EmptyFile', message: messages.noRows } : null
  } catch (error) {
    if (error instanceof Refused) {
      return error.failure
    }

    throw error
  }
}

function mappedColumns(mapping: ImportMapping): number[] {
  return [
    mapping.dateColumn, mapping.descriptionColumn, mapping.signedAmountColumn,
    mapping.incomingAmountColumn, mapping.outgoingAmountColumn, mapping.amountColumn,
    mapping.directionColumn, mapping.balanceColumn,
  ].filter((column) => typeof column === 'number')
}

function checkRow(fields: string[], rowNumber: number, rules: ImportContentRules): void {
  const { mapping } = rules
  const read = (column: number | null | undefined, field: string): string => {
    const value = fields[column!]
    return value === undefined || value.length > maximumCellLength
      ? refuse('InvalidRow', messages.row, rowNumber, field)
      : value
  }

  const date = read(mapping.dateColumn, 'TransactionDate')
  const description = read(mapping.descriptionColumn, 'Description')
  if (trimLikeServer(description) === ''
    || description.length > maximumDescriptionLength
    || containsFinancialIdentifier(description)) {
    refuse('InvalidDescription', messages.description, rowNumber, 'Description')
  }

  if (!isDate(date, mapping.dateFormat)) {
    refuse('InvalidDate', messages.date, rowNumber, 'TransactionDate')
  }

  const amountOf = (value: string, field = 'Amount') => parseAmount(value, rowNumber, field, rules)
  switch (mapping.amountMode) {
    case 'Signed':
      amountOf(read(mapping.signedAmountColumn, 'Amount'))
      break
    case 'SeparateIncomingOutgoing': {
      const incoming = read(mapping.incomingAmountColumn, 'IncomingAmount')
      const outgoing = read(mapping.outgoingAmountColumn, 'OutgoingAmount')
      const incomingAmount = incoming === '' ? null : amountOf(incoming)
      const outgoingAmount = outgoing === '' ? null : amountOf(outgoing)
      if (incomingAmount?.isZero === false && outgoingAmount?.isZero === false) {
        refuse('InvalidAmount', amountMessage('Amount'), rowNumber, 'Amount')
      }

      break
    }
    case 'AmountWithDirection': {
      const amount = amountOf(read(mapping.amountColumn, 'Amount'))
      const direction = read(mapping.directionColumn, 'Direction')
      if (amount.isNegative && !amount.isZero) {
        refuse('InvalidAmount', amountMessage('Amount'), rowNumber, 'Amount')
      }

      if (direction !== mapping.incomingDirectionValue
        && direction !== mapping.outgoingDirectionValue) {
        refuse('InvalidDirection', messages.direction, rowNumber, 'Direction')
      }

      break
    }
  }

  if (mapping.balanceColumn !== null && mapping.balanceColumn !== undefined) {
    const balance = read(mapping.balanceColumn, 'Balance')
    if (balance !== '') {
      amountOf(balance, 'Balance')
    }
  }
}

// A padded format also takes unpadded days and months; yyyyMMdd, without separators, does not.
// The year is always four digits.
function isDate(value: string, format: string): boolean {
  const pattern = format === 'yyyyMMdd'
    ? '(?<y>[0-9]{4})(?<M>[0-9]{2})(?<d>[0-9]{2})'
    : format.replace(/[.]/g, '\\.').replace(/yyyy|MM?|dd?/g, (part) =>
      part === 'yyyy' ? '(?<y>[0-9]{4})' : `(?<${part[0]}>[0-9]{1,2})`)
  const parts = new RegExp(`^${pattern}$`).exec(value)?.groups
  if (!parts) {
    return false
  }

  const [year, month, day] = [Number(parts.y), Number(parts.M), Number(parts.d)]
  const leap = year % 4 === 0 && (year % 100 !== 0 || year % 400 === 0)
  const days = [31, leap ? 29 : 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31]
  return year >= 1 && month >= 1 && month <= 12 && day >= 1 && day <= days[month - 1]!
}

function amountMessage(field: string): string {
  return `A transaction ${field === 'Balance' ? 'balance' : 'amount'} is invalid.`
}

function parseAmount(
  text: string,
  rowNumber: number,
  field: string,
  { currency, amountFormat, currencyCodes }: ImportContentRules,
): { isNegative: boolean; isZero: boolean } {
  const invalid = (): never => refuse('InvalidAmount', amountMessage(field), rowNumber, field)

  // A currency code may stand beside the amount, apart from it, if it is the account's.
  const tokens = text.split(/[ \t]/).filter((token) => token !== '')
  const codes = tokens.filter((token) => currencyCodes.includes(token))
  let value = text
  if (codes.length > 0) {
    if (codes.length !== 1 || codes[0] !== currency.code) {
      const label = field === 'Balance' ? 'balance' : 'amount'
      refuse('CurrencyMismatch',
        `A mapped ${label} uses a currency that conflicts with the selected account.`,
        rowNumber, field)
    }

    value = tokens.filter((token) => token !== currency.code).join(' ')
  }

  if (value === '') {
    invalid()
  }

  const isNegative = value.startsWith('-')
  const unsigned = isNegative || value.startsWith('+') ? value.slice(1) : value
  const pieces = unsigned.split(amountFormat.decimalSeparator)
  const [whole = '', fraction] = pieces
  if (pieces.length > 2
    || whole === ''
    || (fraction !== undefined
      && (fraction === '' || fraction.length > currency.minorUnits || !/^[0-9]+$/.test(fraction)))) {
    invalid()
  }

  const groups = whole.split(amountFormat.groupSeparator)
  if (groups.some((group) => !/^[0-9]+$/.test(group))
    || (groups.length > 1
      && (groups[0]!.length > 3 || groups.slice(1).some((group) => group.length !== 3)))) {
    invalid()
  }

  // The server stores less than a quadrillion: at most fifteen digits before the decimals.
  const digits = groups.join('').replace(/^0+/, '')
  if (digits.length > 15) {
    invalid()
  }

  return { isNegative, isZero: digits === '' && !/[1-9]/.test(fraction ?? '') }
}

/** The check made before a file is sent: why it is refused, or null when it may be sent. */
export async function checkImportFile(
  file: File,
  rules: ImportContentRules,
): Promise<ApiError | null> {
  let bytes: Uint8Array
  try {
    bytes = new Uint8Array(await file.arrayBuffer())
  } catch {
    return importContentError(
      { code: 'UnreadableFile', message: 'The selected file could not be read.' })
  }

  const failure = validateImportContent(bytes, rules)
  return failure && importContentError(failure)
}

/** The failure as the server would report it, so both are shown alike. */
export function importContentError({ code, message, rowNumber, field }: ImportContentFailure): ApiError {
  const errors: Record<string, string[]> = {}
  if (rowNumber !== undefined) {
    errors.rowNumber = [String(rowNumber)]
  }

  if (field !== undefined) {
    errors.field = [field]
  }

  // The whole file is at fault, so there is no row or column to name.
  if (wholeFileCodes.has(code)) {
    errors.file = [message]
  }

  const status = code === 'RowLimitExceeded' ? 413 : 400
  return new ApiError(status, {
    status,
    title: 'The import file could not be reviewed.',
    detail: message,
    errors,
  })
}
