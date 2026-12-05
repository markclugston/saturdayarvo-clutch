// Labels and options of the CSV file configuration panel.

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
} as const

export const amountModes = [
  { value: 'Signed', label: 'One Signed Amount' },
  { value: 'SeparateIncomingOutgoing', label: 'Separate Incoming and Outgoing Amounts' },
  { value: 'AmountWithDirection', label: 'Amount and Direction Columns' },
] as const

export const incomingSigns = [
  { value: 'Positive', label: 'Positive Amounts' },
  { value: 'Negative', label: 'Negative Amounts' },
] as const

/** A zero-based column as the user sees it: numbered from 1, with the file's name for it. */
export function columnLabel(column: number, headers: string[] | null): string {
  if (!headers) {
    return `Column ${column + 1}`
  }

  return `${column + 1}: ${headers[column] ?? 'Not in This File'}`
}
