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

const mapping: ImportMapping = {
  dateColumn: 0,
  descriptionColumn: 1,
  dateFormat: 'yyyy-MM-dd',
  amountMode: 'Signed',
  signedAmountColumn: 2,
  incomingSign: 'Positive',
  balanceColumn: 3,
}
const saved = fieldsFromMapping(mapping, 'My Bank')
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
    fields: emptyCsvFileConfigurationFields, headers, kind: null, onChange, ...props,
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
    expect(control).toHaveValue(control.id === 'import-date-format' ? 'Not Determined Yet' : '')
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
  expect(screen.getByLabelText('Date Format')).toHaveValue('Year-Month-Day (YYYY-MM-DD)')
  expect(screen.getByLabelText('Amount Mapping')).toHaveValue('Signed')
  expect(screen.getByLabelText('Signed Amount Column')).toHaveValue('2')
  expect(screen.getByLabelText('Incoming Transactions Use')).toHaveValue('Positive')
  expect(screen.getByLabelText('Balance Column (Optional)')).toHaveValue('3')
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

  await user.selectOptions(screen.getByLabelText('Incoming Transactions Use'), 'Negative')

  expect(onChange).toHaveBeenLastCalledWith({ ...saved, incomingSign: 'Negative' })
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

it('shows a legacy stored date format with its own label', () => {
  renderPanel({ fields: { ...saved, dateFormat: 'd/M/yyyy' } })

  expect(screen.getByLabelText('Date Format')).toHaveValue('Day/Month/Year (D/M/YYYY)')
})

it('shows a determined date format read-only, saying where it came from', () => {
  renderPanel({
    fields: { ...saved, dateFormat: 'dd-MMM-yy' },
    dateDetection: { kind: 'determined', format: 'dd-MMM-yy' },
  })

  const format = screen.getByLabelText('Date Format')
  expect(format).toHaveValue('Day-Month-Year (DD-MMM-YY)')
  expect(format).toHaveAttribute('readonly')
  expect(format).toHaveAccessibleDescription('Determined from the file.')
})

it('says the date format is not determined when there is nothing to read', () => {
  renderPanel({ fields: { ...saved, dateFormat: '' }, dateDetection: { kind: 'none' } })

  const format = screen.getByLabelText('Date Format')
  expect(format).toHaveValue('Not Determined Yet')
  expect(format).not.toHaveAccessibleDescription()
})

const ambiguous = {
  kind: 'ambiguous' as const,
  options: [
    { format: 'dd/MM/yyyy', value: '03/04/2026', date: { year: 2026, month: 4, day: 3 } },
    { format: 'MM/dd/yyyy', value: '03/04/2026', date: { year: 2026, month: 3, day: 4 } },
  ],
}

it('offers only the fitting formats of ambiguous dates, with how each reads', async () => {
  const { onChange, user } = renderPanel({
    fields: { ...saved, dateFormat: '' },
    dateDetection: ambiguous,
    errors: { dateFormat: 'Select a date format.' },
  })

  const format = screen.getByLabelText('Date Format')
  expect(within(format).getAllByRole('option').map((option) => option.textContent)).toEqual([
    'Choose the date format',
    'Day/Month/Year (DD/MM/YYYY) — 03/04/2026 reads 3 April 2026',
    'Month/Day/Year (MM/DD/YYYY) — 03/04/2026 reads 4 March 2026',
  ])
  expect(format).toHaveAccessibleDescription(
    'These dates can be read more than one way. Select a date format.')

  await user.selectOptions(format, 'MM/dd/yyyy')

  expect(onChange).toHaveBeenLastCalledWith({ ...saved, dateFormat: 'MM/dd/yyyy' })
})

it('shows no number format', () => {
  renderPanel({ fields: saved })

  expect(screen.queryByLabelText('Number Format')).not.toBeInTheDocument()
})

it('shows unreadable dates and amounts on their columns', () => {
  renderPanel({
    fields: saved,
    errors: {
      dateColumn: 'The dates in this column could not be read. Row 2 fits no date format.',
      signedAmountColumn: 'The amounts in this column could not be read. Row 3 fits no number format.',
    },
  })

  expect(screen.getByLabelText('Transaction Date Column'))
    .toHaveAccessibleDescription(/Row 2 fits no date format/)
  expect(screen.getByLabelText('Signed Amount Column'))
    .toHaveAccessibleDescription(/Row 3 fits no number format/)
})
