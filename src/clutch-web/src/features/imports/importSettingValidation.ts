// The UI copy of the new-settings rules. The server enforces them again.
import type { ImportMapping } from './api'

export type ImportSettingFields = {
  settingName: string
  dateColumn: string
  descriptionColumn: string
  dateFormat: string
  amountMode: ImportMapping['amountMode']
  signedAmountColumn: string
  incomingSign: '' | 'Positive' | 'Negative'
  incomingAmountColumn: string
  outgoingAmountColumn: string
  amountColumn: string
  directionColumn: string
  incomingDirectionValue: string
  outgoingDirectionValue: string
  balanceColumn: string
  numberFormat: string
}

export type ImportSettingErrors = Partial<Record<keyof ImportSettingFields, string>>

/** The key order is the order the fields appear in the form. */
export const emptyImportSettingFields: ImportSettingFields = {
  settingName: '',
  dateColumn: '',
  descriptionColumn: '',
  dateFormat: '',
  amountMode: 'Signed',
  signedAmountColumn: '',
  incomingSign: '',
  incomingAmountColumn: '',
  outgoingAmountColumn: '',
  amountColumn: '',
  directionColumn: '',
  incomingDirectionValue: '',
  outgoingDirectionValue: '',
  balanceColumn: '',
  numberFormat: '',
}

export const importSettingFieldNames =
  Object.keys(emptyImportSettingFields) as (keyof ImportSettingFields)[]

const maximumLength = 100
const supportedDateFormats = new Set([
  'yyyy-MM-dd', 'yyyyMMdd', 'dd/MM/yyyy', 'd/M/yyyy', 'MM/dd/yyyy', 'M/d/yyyy',
  'dd-MM-yyyy', 'MM-dd-yyyy', 'dd.MM.yyyy',
])
const tooLong = 'Use 100 characters or fewer.'
const identifier = 'Do not include account or card numbers.'

type ColumnField = 'dateColumn' | 'descriptionColumn' | 'signedAmountColumn'
  | 'incomingAmountColumn' | 'outgoingAmountColumn' | 'amountColumn' | 'directionColumn'

const amountColumns: Record<ImportMapping['amountMode'], ColumnField[]> = {
  Signed: ['signedAmountColumn'],
  SeparateIncomingOutgoing: ['incomingAmountColumn', 'outgoingAmountColumn'],
  AmountWithDirection: ['amountColumn', 'directionColumn'],
}

type ValidationContext = {
  /** Null until a file's header row has been read. */
  headerCount: number | null
  numberFormats: string[]
  /** Names of every setting the user can see. */
  existingNames: string[]
}

export function validateImportSetting(
  fields: ImportSettingFields,
  { headerCount, numberFormats, existingNames }: ValidationContext,
): ImportSettingErrors {
  const errors: ImportSettingErrors = {}

  const name = fields.settingName.trim()
  if (name === '') {
    errors.settingName = 'Enter a setting name.'
  } else if (name.length > maximumLength) {
    errors.settingName = tooLong
  } else if (containsFinancialIdentifier(name)) {
    errors.settingName = identifier
  } else if (existingNames.some((existing) => existing.trim().toLowerCase() === name.toLowerCase())) {
    errors.settingName = 'A setting with this name already exists. Enter a different name.'
  }

  if (!supportedDateFormats.has(fields.dateFormat)) {
    errors.dateFormat = 'Select a date format.'
  }

  const used = new Set<number>()
  const columns: (ColumnField | 'balanceColumn')[] = [
    'dateColumn', 'descriptionColumn', ...amountColumns[fields.amountMode],
  ]
  if (fields.balanceColumn !== '') {
    columns.push('balanceColumn')
  }

  for (const field of columns) {
    if (fields[field] === '') {
      errors[field] = field === 'dateColumn'
        ? 'Select the transaction date column.'
        : field === 'descriptionColumn' ? 'Select the description column.' : 'Select a column.'
      continue
    }

    const column = Number(fields[field])
    if (headerCount !== null && column >= headerCount) {
      errors[field] = 'Select a column that is in the file.'
    } else if (used.has(column)) {
      errors[field] = 'Each column can be used only once.'
    }

    used.add(column)
  }

  if (fields.amountMode === 'Signed' && fields.incomingSign === '') {
    errors.incomingSign = 'Select which amounts are incoming.'
  }

  if (fields.amountMode === 'AmountWithDirection') {
    for (const field of ['incomingDirectionValue', 'outgoingDirectionValue'] as const) {
      const value = fields[field]
      if (value.trim() === '') {
        errors[field] = 'Enter a direction value.'
      } else if (value.length > maximumLength) {
        errors[field] = tooLong
      } else if (containsFinancialIdentifier(value)) {
        errors[field] = identifier
      }
    }

    if (!errors.outgoingDirectionValue
      && fields.incomingDirectionValue === fields.outgoingDirectionValue) {
      errors.outgoingDirectionValue = 'Use different values for incoming and outgoing.'
    }
  }

  if (fields.numberFormat === '') {
    errors.numberFormat = 'Select the number format used in this file.'
  } else if (!numberFormats.includes(fields.numberFormat)) {
    errors.numberFormat = 'Select a number format supported by the account currency.'
  }

  return errors
}

/** The values of the chosen amount mode only. Call it for fields that pass validation. */
export function toImportMapping(fields: ImportSettingFields): ImportMapping {
  const common = {
    dateColumn: Number(fields.dateColumn),
    descriptionColumn: Number(fields.descriptionColumn),
    dateFormat: fields.dateFormat,
    amountMode: fields.amountMode,
    numberFormat: fields.numberFormat,
    ...(fields.balanceColumn === '' ? {} : { balanceColumn: Number(fields.balanceColumn) }),
  }

  switch (fields.amountMode) {
    case 'Signed':
      return {
        ...common,
        signedAmountColumn: Number(fields.signedAmountColumn),
        incomingSign: fields.incomingSign || null,
      }
    case 'SeparateIncomingOutgoing':
      return {
        ...common,
        incomingAmountColumn: Number(fields.incomingAmountColumn),
        outgoingAmountColumn: Number(fields.outgoingAmountColumn),
      }
    case 'AmountWithDirection':
      return {
        ...common,
        amountColumn: Number(fields.amountColumn),
        directionColumn: Number(fields.directionColumn),
        incomingDirectionValue: fields.incomingDirectionValue,
        outgoingDirectionValue: fields.outgoingDirectionValue,
      }
  }
}

/** The form's starting values. The name is always blank: different values are new settings. */
export function fieldsFromMapping(
  mapping: ImportMapping | null,
  numberFormats: string[],
): ImportSettingFields {
  if (!mapping) {
    return emptyImportSettingFields
  }

  const text = (value: number | null | undefined) => value?.toString() ?? ''
  return {
    settingName: '',
    dateColumn: text(mapping.dateColumn),
    descriptionColumn: text(mapping.descriptionColumn),
    dateFormat: mapping.dateFormat,
    amountMode: mapping.amountMode,
    signedAmountColumn: text(mapping.signedAmountColumn),
    incomingSign: mapping.incomingSign ?? '',
    incomingAmountColumn: text(mapping.incomingAmountColumn),
    outgoingAmountColumn: text(mapping.outgoingAmountColumn),
    amountColumn: text(mapping.amountColumn),
    directionColumn: text(mapping.directionColumn),
    incomingDirectionValue: mapping.incomingDirectionValue ?? '',
    outgoingDirectionValue: mapping.outgoingDirectionValue ?? '',
    balanceColumn: text(mapping.balanceColumn),
    numberFormat: numberFormats.includes(mapping.numberFormat) ? mapping.numberFormat : '',
  }
}

// The account description rule (AccountDescriptionValidator on the server).
const cardDigitGroups = /(?<![\p{L}\p{N}])[0-9]+(?:[ -]+[0-9]+)*(?![\p{L}\p{N}])/gu
const accountLabels = /(?<![\p{L}\p{N}])(?:account(?:\s*(?:number|no\.?|#))?|acct(?:\s*(?:number|no\.?|#))?|bsb\s*\/\s*(?:account|acct)|(?:account|acct)\s*\/\s*bsb|bsb)\s*[:#-]?\s*([0-9][0-9\s.,/-]*[0-9])/giu
const cardLabels = /(?<![\p{L}\p{N}])(?:card(?:holder)?(?:\s*(?:number|no\.?|#))?|(?:credit|debit)\s+card|pan)\s*[:#-]?\s*([0-9][0-9 -]*[0-9])/giu

function containsFinancialIdentifier(value: string): boolean {
  const digitsOf = (text: string) => text.replace(/[^0-9]/g, '')
  return [...value.matchAll(accountLabels)].some((match) => digitsOf(match[1]!).length >= 6)
    || [...value.matchAll(cardLabels)].some((match) => {
      const length = digitsOf(match[1]!).length
      return length >= 13 && length <= 19
    })
    || [...value.matchAll(cardDigitGroups)].some((match) => isCardNumber(digitsOf(match[0])))
}

function isCardNumber(digits: string): boolean {
  if ([13, 16, 19].includes(digits.length) && digits.startsWith('4')) {
    return true
  }

  if (digits.length === 15 && /^3[47]/.test(digits)) {
    return true
  }

  if (digits.length !== 16) {
    return false
  }

  const firstTwo = Number(digits.slice(0, 2))
  const firstFour = Number(digits.slice(0, 4))
  return (firstTwo >= 51 && firstTwo <= 55) || (firstFour >= 2221 && firstFour <= 2720)
}
