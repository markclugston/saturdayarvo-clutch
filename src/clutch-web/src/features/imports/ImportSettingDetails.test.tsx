import { render, screen } from '@testing-library/react'
import { expect, it } from 'vitest'
import { ImportSettingDetails } from './ImportSettingDetails'

const amountFormats = [{
  id: 'dot-decimal-comma-grouping',
  decimalSeparator: '.',
  groupSeparator: ',',
  reference: 'CLDR',
  version: '44.0',
}]
const bankwest = {
  id: '6f0d8c0e-2b1a-4c55-9d53-0a6b4f0b7a11',
  name: 'Bankwest',
  isSystem: true,
  mapping: {
    dateColumn: 2,
    descriptionColumn: 3,
    dateFormat: 'dd/MM/yyyy',
    amountMode: 'SeparateIncomingOutgoing' as const,
    incomingAmountColumn: 6,
    outgoingAmountColumn: 5,
    numberFormat: 'dot-decimal-comma-grouping',
    balanceColumn: 7,
  },
}
const signed = {
  id: '550e8400-e29b-41d4-a716-4466554400a1',
  name: 'My Bank',
  isSystem: false,
  mapping: {
    dateColumn: 0,
    descriptionColumn: 1,
    dateFormat: 'yyyy-MM-dd',
    amountMode: 'Signed' as const,
    signedAmountColumn: 2,
    incomingSign: 'Negative' as const,
    numberFormat: 'dot-decimal-comma-grouping',
  },
}

function details() {
  const terms = screen.getAllByRole('term').map((term) => term.textContent)
  const values = screen.getAllByRole('definition').map((value) => value.textContent)
  return terms.map((term, index) => [term, values[index]])
}

it('shows every value of a system setting by column number without a file', () => {
  render(<ImportSettingDetails amountFormats={amountFormats} headers={null} setting={bankwest} />)

  expect(screen.getByText('System Setting')).toBeInTheDocument()
  expect(details()).toEqual([
    ['Transaction Date Column', 'Column 3'],
    ['Description Column', 'Column 4'],
    ['Date Format', 'Day/Month/Year (DD/MM/YYYY)'],
    ['Amount Mapping', 'Separate Incoming and Outgoing Amounts'],
    ['Incoming Amount Column', 'Column 7'],
    ['Outgoing Amount Column', 'Column 6'],
    ['Balance Column', 'Column 8'],
    ['Number Format Used in This File', 'Decimal “.”, thousands “,”'],
  ])
})

it('names the file’s columns and says which ones the file lacks', () => {
  const headers = ['BSB', 'Number', 'Date', 'Narration', 'Cheque', 'Debit']
  render(<ImportSettingDetails amountFormats={amountFormats} headers={headers} setting={bankwest} />)

  expect(details()).toEqual(expect.arrayContaining([
    ['Transaction Date Column', '3: Date'],
    ['Description Column', '4: Narration'],
    ['Outgoing Amount Column', '6: Debit'],
    ['Incoming Amount Column', '7: Not in This File'],
    ['Balance Column', '8: Not in This File'],
  ]))
})

it('shows a signed amount, the user marker and an absent balance column', () => {
  render(<ImportSettingDetails amountFormats={amountFormats} headers={null} setting={signed} />)

  expect(screen.getByText('Your Setting')).toBeInTheDocument()
  expect(details()).toEqual(expect.arrayContaining([
    ['Amount Mapping', 'One Signed Amount'],
    ['Signed Amount Column', 'Column 3'],
    ['Incoming Transactions Use', 'Negative Amounts'],
    ['Balance Column', 'None'],
  ]))
  expect(screen.queryByText('Incoming Amount Column')).not.toBeInTheDocument()
})

it('shows both direction values', () => {
  const setting = {
    ...signed,
    mapping: {
      dateColumn: 0,
      descriptionColumn: 1,
      dateFormat: 'd/M/yyyy',
      amountMode: 'AmountWithDirection' as const,
      amountColumn: 2,
      directionColumn: 3,
      incomingDirectionValue: 'CR',
      outgoingDirectionValue: 'DR',
      numberFormat: 'unknown-format',
    },
  }
  render(<ImportSettingDetails amountFormats={amountFormats} headers={null} setting={setting} />)

  expect(details()).toEqual(expect.arrayContaining([
    ['Date Format', 'd/M/yyyy'],
    ['Amount Mapping', 'Amount and Direction Columns'],
    ['Amount Column', 'Column 3'],
    ['Direction Column', 'Column 4'],
    ['Incoming Direction Value', 'CR'],
    ['Outgoing Direction Value', 'DR'],
    ['Number Format Used in This File', 'Not supported by this account currency'],
  ]))
})

it('right aligns values with tabular figures', () => {
  render(<ImportSettingDetails amountFormats={amountFormats} headers={null} setting={bankwest} />)

  for (const value of screen.getAllByRole('definition')) {
    expect(value).toHaveClass('text-right', 'tabular-nums')
  }
})

it('follows the setting it is given', () => {
  const { rerender } = render(
    <ImportSettingDetails amountFormats={amountFormats} headers={null} setting={bankwest} />,
  )

  rerender(<ImportSettingDetails amountFormats={amountFormats} headers={null} setting={signed} />)

  expect(screen.queryByText('System Setting')).not.toBeInTheDocument()
  expect(screen.getByText('Year-Month-Day (YYYY-MM-DD)')).toBeInTheDocument()
})
