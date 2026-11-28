// Labels shared by the settings entry form and the settings details view.
import type { CurrencyAmountFormat } from '@/lib/api/schemas'

export const importMappingLabels = {
  dateColumn: 'Transaction Date Column',
  descriptionColumn: 'Description Column',
  dateFormat: 'Date Format',
  amountMode: 'Amount Mapping',
  signedAmountColumn: 'Signed Amount Column',
  incomingSign: 'Incoming Transactions Use',
  incomingAmountColumn: 'Incoming Amount Column',
  outgoingAmountColumn: 'Outgoing Amount Column',
  amountColumn: 'Amount Column',
  directionColumn: 'Direction Column',
  incomingDirectionValue: 'Incoming Direction Value',
  outgoingDirectionValue: 'Outgoing Direction Value',
  balanceColumn: 'Balance Column',
  numberFormat: 'Number Format Used in This File',
} as const

export const dateFormats = [
  { value: 'yyyy-MM-dd', label: 'Year-Month-Day (YYYY-MM-DD)' },
  { value: 'dd/MM/yyyy', label: 'Day/Month/Year (DD/MM/YYYY)' },
  { value: 'MM/dd/yyyy', label: 'Month/Day/Year (MM/DD/YYYY)' },
  { value: 'dd-MM-yyyy', label: 'Day-Month-Year (DD-MM-YYYY)' },
  { value: 'MM-dd-yyyy', label: 'Month-Day-Year (MM-DD-YYYY)' },
  { value: 'dd.MM.yyyy', label: 'Day.Month.Year (DD.MM.YYYY)' },
  { value: 'yyyyMMdd', label: 'YearMonthDay (YYYYMMDD)' },
]

export const amountModes = [
  { value: 'Signed', label: 'One Signed Amount' },
  { value: 'SeparateIncomingOutgoing', label: 'Separate Incoming and Outgoing Amounts' },
  { value: 'AmountWithDirection', label: 'Amount and Direction Columns' },
] as const

export const incomingSigns = [
  { value: 'Positive', label: 'Positive Amounts' },
  { value: 'Negative', label: 'Negative Amounts' },
] as const

export function numberFormatLabel(format: CurrencyAmountFormat): string {
  return `Decimal “${format.decimalSeparator}”, thousands “${format.groupSeparator}”`
}

/** A zero-based column as the user sees it: numbered from 1, with the file's name for it. */
export function columnLabel(column: number, headers: string[] | null): string {
  if (!headers) {
    return `Column ${column + 1}`
  }

  return `${column + 1}: ${headers[column] ?? 'Not in This File'}`
}
