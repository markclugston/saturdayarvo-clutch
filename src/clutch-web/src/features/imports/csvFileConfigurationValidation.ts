// The UI copy of the CSV file configuration rules. The server enforces them again.
import { containsFinancialIdentifier } from '@/lib/financialIdentifier'
import { nameKey } from '@/lib/nameKey'
import { trimLikeServer } from '@/lib/serverText'
import type { ImportMapping } from './api'

export type CsvFileConfigurationFields = {
  configurationName: string
  dateColumn: string
  descriptionColumn: string
  dateFormat: string
  amountMode: '' | ImportMapping['amountMode']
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

export type CsvFileConfigurationErrors = Partial<Record<keyof CsvFileConfigurationFields, string>>

/** The key order is the order the fields appear in the panel. */
export const emptyCsvFileConfigurationFields: CsvFileConfigurationFields = {
  configurationName: '',
  dateColumn: '',
  descriptionColumn: '',
  dateFormat: '',
  amountMode: '',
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

export const csvFileConfigurationFieldNames =
  Object.keys(emptyCsvFileConfigurationFields) as (keyof CsvFileConfigurationFields)[]

const maximumLength = 100
const supportedDateFormats = new Set([
  'yyyy-MM-dd', 'yyyyMMdd', 'dd/MM/yyyy', 'd/M/yyyy', 'MM/dd/yyyy', 'M/d/yyyy',
  'dd-MM-yyyy', 'MM-dd-yyyy', 'dd.MM.yyyy',
])
const tooLong = 'Use 100 characters or fewer.'
const identifier = 'Do not include account or card numbers.'

type ColumnField = 'dateColumn' | 'descriptionColumn' | 'signedAmountColumn'
  | 'incomingAmountColumn' | 'outgoingAmountColumn' | 'amountColumn' | 'directionColumn'

const amountColumns: Record<CsvFileConfigurationFields['amountMode'], ColumnField[]> = {
  '': [],
  Signed: ['signedAmountColumn'],
  SeparateIncomingOutgoing: ['incomingAmountColumn', 'outgoingAmountColumn'],
  AmountWithDirection: ['amountColumn', 'directionColumn'],
}

/** Every value each amount layout requires beyond those all layouts share. */
const layoutFields: Record<ImportMapping['amountMode'], (keyof CsvFileConfigurationFields)[]> = {
  Signed: [...amountColumns.Signed, 'incomingSign'],
  SeparateIncomingOutgoing: amountColumns.SeparateIncomingOutgoing,
  AmountWithDirection: [
    ...amountColumns.AmountWithDirection, 'incomingDirectionValue', 'outgoingDirectionValue',
  ],
}

/**
 * Whether the panel holds a name and every value the chosen amount layout requires, which is what
 * enables the review button. The values are judged on activation, by validation.
 */
export function isStepTwoComplete(fields: CsvFileConfigurationFields): boolean {
  if (fields.amountMode === '') {
    return false
  }

  const required: (keyof CsvFileConfigurationFields)[] = [
    'configurationName', 'dateColumn', 'descriptionColumn', 'dateFormat', 'numberFormat',
    ...layoutFields[fields.amountMode],
  ]
  return required.every((name) => trimLikeServer(fields[name]) !== '')
}

/**
 * Whether both would be saved alike: the name ignoring surrounding spaces, and the values of the
 * chosen amount layout. Values another layout hides are never saved.
 */
export function isSameConfiguration(
  fields: CsvFileConfigurationFields,
  saved: CsvFileConfigurationFields,
): boolean {
  const compared: (keyof CsvFileConfigurationFields)[] = [
    'dateColumn', 'descriptionColumn', 'dateFormat', 'amountMode', 'balanceColumn', 'numberFormat',
    ...(fields.amountMode === '' ? [] : layoutFields[fields.amountMode]),
  ]
  return trimLikeServer(fields.configurationName) === trimLikeServer(saved.configurationName)
    && compared.every((name) => fields[name] === saved[name])
}

/** The names a saved name must differ from: all but the user configuration being updated. */
export function otherConfigurationNames(
  configurations: { id: string; name: string; isSystem: boolean }[],
  selectedId: string | null,
): string[] {
  return configurations
    .filter((configuration) => configuration.isSystem || configuration.id !== selectedId)
    .map((configuration) => configuration.name)
}

type ValidationContext = {
  /** Null until a file's header row has been read. */
  headerCount: number | null
  numberFormats: string[]
  /** Names the configuration must differ from. */
  existingNames: string[]
}

export function validateCsvFileConfiguration(
  fields: CsvFileConfigurationFields,
  { headerCount, numberFormats, existingNames }: ValidationContext,
): CsvFileConfigurationErrors {
  const errors: CsvFileConfigurationErrors = {}

  const name = trimLikeServer(fields.configurationName)
  if (name === '') {
    errors.configurationName = 'Enter a configuration name.'
  } else if (name.length > maximumLength) {
    errors.configurationName = tooLong
  } else if (containsFinancialIdentifier(name)) {
    errors.configurationName = identifier
  } else if (existingNames.some((existing) => nameKey(trimLikeServer(existing)) === nameKey(name))) {
    errors.configurationName = 'A configuration with this name already exists. Enter a different name.'
  }

  if (!supportedDateFormats.has(fields.dateFormat)) {
    errors.dateFormat = 'Select a date format.'
  }

  if (fields.amountMode === '') {
    errors.amountMode = 'Select an amount mapping.'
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
export function toImportMapping(fields: CsvFileConfigurationFields): ImportMapping {
  if (fields.amountMode === '') {
    throw new Error('An amount mapping is required.')
  }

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

/**
 * The panel's values for a configuration: blank without one, and only the name for one whose
 * values cannot be read.
 */
export function fieldsFromMapping(
  mapping: ImportMapping | null,
  numberFormats: string[],
  configurationName = '',
): CsvFileConfigurationFields {
  if (!mapping) {
    return { ...emptyCsvFileConfigurationFields, configurationName }
  }

  const text = (value: number | null | undefined) => value?.toString() ?? ''
  return {
    configurationName,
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
