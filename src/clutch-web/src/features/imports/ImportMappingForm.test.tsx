import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState, type ComponentProps } from 'react'
import { expect, it, vi } from 'vitest'
import type { ImportMapping } from './api'
import {
  emptyCsvFileConfigurationFields,
  fieldsFromMapping,
  type CsvFileConfigurationFields,
} from './csvFileConfigurationValidation'
import { ImportMappingForm } from './ImportMappingForm'

const amountFormats = [{
  id: 'dot-decimal-comma-grouping',
  decimalSeparator: '.',
  groupSeparator: ',',
  reference: 'CLDR',
  version: '44.0',
}]
const mapping: ImportMapping = {
  dateColumn: 0,
  descriptionColumn: 1,
  dateFormat: 'yyyy-MM-dd',
  amountMode: 'Signed',
  signedAmountColumn: 2,
  incomingSign: 'Positive',
  numberFormat: 'dot-decimal-comma-grouping',
  balanceColumn: 3,
}
const saved = fieldsFromMapping(mapping, [amountFormats[0]!.id], 'My Bank')
const headers = ['Date', 'Description', 'Amount', 'Balance']

type Props = ComponentProps<typeof ImportMappingForm>

// The page owns the values, so the harness holds them as the page would.
function Harness({ fields: initial, onChange, ...props }: Props) {
  const [fields, setFields] = useState(initial)
  return (
    <ImportMappingForm {...props} fields={fields} onChange={(next) => {
      setFields(next)
      onChange(next)
    }} />
  )
}

function renderPanel(props: Partial<Props> = {}) {
  const onChange = vi.fn<(fields: CsvFileConfigurationFields) => void>()
  const all: Props = {
    amountFormats, fields: emptyCsvFileConfigurationFields, headers, kind: null, onChange, ...props,
  }
  const rendered = render(<Harness {...all} />)
  return { ...rendered, onChange, user: userEvent.setup() }
}

const name = () => screen.getByLabelText('Configuration Name')
const everyControl = (container: HTMLElement) => Array.from(container.querySelectorAll('input, select'))

it('puts the configuration name first and has no submit button of its own', () => {
  const { container } = renderPanel({ fields: saved })

  expect(name()).toHaveValue('My Bank')
  expect(everyControl(container)[0]).toBe(name())
  expect(container.querySelector('form')).not.toBeInTheDocument()
  expect(screen.queryByRole('button')).not.toBeInTheDocument()
})

it('is blank, with no amount layout controls, when nothing is selected', () => {
  const { container } = renderPanel()

  for (const control of everyControl(container)) {
    expect(control).toHaveValue('')
  }
  expect(screen.getByLabelText('Amount Mapping')).toHaveValue('')
  expect(screen.queryByLabelText('Signed Amount Column')).not.toBeInTheDocument()
  expect(screen.queryByLabelText('Incoming Amount Column')).not.toBeInTheDocument()
  expect(screen.queryByLabelText('Amount Column')).not.toBeInTheDocument()
})

it('shows every value of a configuration in its entry control', () => {
  renderPanel({ fields: saved })

  expect(screen.getByLabelText('Transaction Date Column')).toHaveValue('0')
  expect(screen.getByLabelText('Description Column')).toHaveValue('1')
  expect(screen.getByLabelText('Date Format')).toHaveValue('yyyy-MM-dd')
  expect(screen.getByLabelText('Amount Mapping')).toHaveValue('Signed')
  expect(screen.getByLabelText('Signed Amount Column')).toHaveValue('2')
  expect(screen.getByLabelText('Incoming Transactions Use')).toHaveValue('Positive')
  expect(screen.getByLabelText('Balance Column (Optional)')).toHaveValue('3')
  expect(screen.getByLabelText('Number Format Used in This File')).toHaveValue('dot-decimal-comma-grouping')
})

it.each([
  ['system', 'System Configuration'],
  ['user', 'Your Configuration'],
] as const)('says in words that the configuration is a %s one', (kind, text) => {
  renderPanel({ fields: saved, kind })

  expect(screen.getByText(text)).toBeInTheDocument()
})

it('shows no configuration chip when nothing is selected', () => {
  renderPanel()

  expect(screen.queryByText(/^(System|Your) Configuration$/)).not.toBeInTheDocument()
})

it('names columns by number without a file', () => {
  renderPanel({ fields: saved, headers: null })

  const date = screen.getByLabelText('Transaction Date Column')
  expect(within(date).getByRole('option', { name: 'Column 1' })).toBeInTheDocument()
  expect(within(date).getByRole('option', { name: 'Column 4' })).toBeInTheDocument()
})

it('offers the file’s columns by number and name', () => {
  renderPanel({ fields: saved })

  const date = screen.getByLabelText('Transaction Date Column')
  expect(within(date).getAllByRole('option').map((option) => option.textContent))
    .toEqual(['Select a column', '1: Date', '2: Description', '3: Amount', '4: Balance'])
})

it('keeps a saved column the file lacks listed after it is changed', async () => {
  const { user } = renderPanel({ fields: saved, headers: headers.slice(0, 3), savedFields: saved })
  const balance = screen.getByLabelText('Balance Column (Optional)')
  expect(balance).toHaveValue('3')

  await user.selectOptions(balance, '')
  await user.selectOptions(balance, '3')

  expect(balance).toHaveValue('3')
  expect(within(balance).getByRole('option', { name: '4: Not in This File' })).toBeInTheDocument()
})

it('shows the controls of the chosen amount layout only', async () => {
  const { user } = renderPanel({ fields: saved })
  const mode = screen.getByLabelText('Amount Mapping')

  await user.selectOptions(mode, 'SeparateIncomingOutgoing')
  expect(screen.getByLabelText('Incoming Amount Column')).toBeInTheDocument()
  expect(screen.getByLabelText('Outgoing Amount Column')).toBeInTheDocument()
  expect(screen.queryByLabelText('Signed Amount Column')).not.toBeInTheDocument()

  await user.selectOptions(mode, 'AmountWithDirection')
  expect(screen.getByLabelText('Amount Column')).toBeInTheDocument()
  expect(screen.getByLabelText('Direction Column')).toBeInTheDocument()
  expect(screen.getByLabelText('Incoming Direction Value')).toBeInTheDocument()
  expect(screen.getByLabelText('Outgoing Direction Value')).toBeInTheDocument()
  expect(screen.queryByLabelText('Incoming Amount Column')).not.toBeInTheDocument()
})

it('reports each change with every value', async () => {
  const { onChange, user } = renderPanel({ fields: saved })

  await user.selectOptions(screen.getByLabelText('Date Format'), 'dd/MM/yyyy')

  expect(onChange).toHaveBeenLastCalledWith({ ...saved, dateFormat: 'dd/MM/yyyy' })
})

it('disables every control together', () => {
  const { container } = renderPanel({ disabled: true, fields: saved })

  for (const control of everyControl(container)) {
    expect(control).toBeDisabled()
    // Each also looks disabled.
    expect(control).toHaveClass('disabled:opacity-50')
  }
})

it('shows each error on its control', () => {
  renderPanel({
    fields: saved,
    errors: {
      configurationName: 'Enter a configuration name.',
      balanceColumn: 'Select a column that is in the file.',
    },
  })

  expect(name()).toHaveAccessibleDescription('Enter a configuration name.')
  expect(name()).toHaveAttribute('aria-invalid', 'true')
  expect(screen.getByLabelText('Balance Column (Optional)'))
    .toHaveAccessibleDescription(/Select a column that is in the file\./)
})

it('keeps a stored date format the list does not offer', () => {
  renderPanel({ fields: { ...saved, dateFormat: 'd/M/yyyy' } })

  expect(screen.getByLabelText('Date Format')).toHaveValue('d/M/yyyy')
})
