import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ComponentProps } from 'react'
import { expect, it, vi } from 'vitest'
import type { ImportMapping } from './api'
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
const headers = ['Date', 'Description', 'Amount', 'Balance']

type Props = ComponentProps<typeof ImportMappingForm>

function renderForm(props: Partial<Props> = {}) {
  const onSubmit = vi.fn()
  const all: Props = {
    amountFormats, existingNames: ['Bankwest'], headers, onSubmit, ...props,
  }
  const rendered = render(<ImportMappingForm {...all} />)
  return {
    ...rendered,
    onSubmit,
    rerender: (next: Partial<Props>) => rendered.rerender(<ImportMappingForm {...all} {...next} />),
  }
}

const name = () => screen.getByLabelText('Setting Name')
const submit = () => screen.getByRole('button', { name: 'Review Import' })

it('puts a blank setting name first', () => {
  const { container } = renderForm({ initialMapping: mapping })

  expect(name()).toHaveValue('')
  expect(container.querySelector('input, select')).toBe(name())
  expect(container.querySelector('form')).toHaveAttribute('novalidate')
})

it('shows prefilled columns, including balance, before a file is chosen', () => {
  renderForm({ headers: null, initialMapping: mapping })

  expect(screen.getByLabelText('Transaction Date Column')).toHaveValue('0')
  expect(screen.getByLabelText('Description Column')).toHaveValue('1')
  expect(screen.getByLabelText('Signed Amount Column')).toHaveValue('2')
  expect(screen.getByLabelText('Balance Column (Optional)')).toHaveValue('3')
  expect(screen.getAllByRole('option', { name: 'Column 4' }).length).toBeGreaterThan(0)
  expect(submit()).toBeDisabled()
})

it('is blank without a setting to start from', () => {
  renderForm()

  expect(screen.getByLabelText('Transaction Date Column')).toHaveValue('')
  expect(screen.getByLabelText('Date Format')).toHaveValue('')
  expect(screen.getByLabelText('Balance Column (Optional)')).toHaveValue('')
  expect(screen.getByLabelText('Number Format Used in This File')).toHaveValue('')
})

it('keeps a prefilled column the file lacks visible and reports it', async () => {
  const user = userEvent.setup()
  const { onSubmit } = renderForm({ headers: headers.slice(0, 3), initialMapping: mapping })
  const balance = screen.getByLabelText('Balance Column (Optional)')
  expect(balance).toHaveValue('3')
  expect(screen.getAllByRole('option', { name: '4: Not in This File' }).length).toBeGreaterThan(0)

  await user.type(name(), 'New Bank')
  await user.click(submit())

  expect(balance).toHaveFocus()
  expect(balance).toHaveAccessibleDescription(/Select a column that is in the file\./)
  expect(onSubmit).not.toHaveBeenCalled()
})

it('shows every error on its field and focuses the first invalid one', async () => {
  const user = userEvent.setup()
  const { onSubmit } = renderForm()
  expect(screen.queryByText('Enter a setting name.')).not.toBeInTheDocument()

  await user.click(submit())

  expect(name()).toHaveFocus()
  expect(name()).toHaveAccessibleDescription('Enter a setting name.')
  expect(screen.getByLabelText('Transaction Date Column'))
    .toHaveAccessibleDescription('Select the transaction date column.')
  expect(screen.getByLabelText('Incoming Transactions Use'))
    .toHaveAccessibleDescription('Select which amounts are incoming.')
  expect(screen.getByLabelText('Number Format Used in This File'))
    .toHaveAccessibleDescription(/Select the number format used in this file\./)
  expect(onSubmit).not.toHaveBeenCalled()
})

it('clears an error once its field is corrected', async () => {
  const user = userEvent.setup()
  renderForm()
  await user.click(submit())

  await user.type(name(), 'New Bank')

  expect(name()).not.toHaveAttribute('aria-invalid')
})

it('reports direction value errors on their fields', async () => {
  const user = userEvent.setup()
  renderForm({ initialMapping: mapping })
  await user.type(name(), 'New Bank')
  await user.selectOptions(screen.getByLabelText('Amount Mapping'), 'AmountWithDirection')
  await user.selectOptions(screen.getByLabelText('Amount Column'), '2')
  await user.selectOptions(screen.getByLabelText('Direction Column'), '3')
  await user.selectOptions(screen.getByLabelText('Balance Column (Optional)'), '')
  await user.type(screen.getByLabelText('Incoming Direction Value'), '4111111111111111')

  await user.click(submit())

  expect(screen.getByLabelText('Incoming Direction Value')).toHaveFocus()
  expect(screen.getByLabelText('Incoming Direction Value'))
    .toHaveAccessibleDescription('Do not include account or card numbers.')
  expect(screen.getByLabelText('Outgoing Direction Value'))
    .toHaveAccessibleDescription('Enter a direction value.')
})

it('submits the trimmed name with the mapping', async () => {
  const user = userEvent.setup()
  const { onSubmit } = renderForm({ initialMapping: mapping })

  await user.type(name(), '  New Bank  ')
  await user.click(submit())

  expect(onSubmit).toHaveBeenCalledWith('New Bank', mapping)
})

it('omits a cleared balance column', async () => {
  const user = userEvent.setup()
  const { onSubmit } = renderForm({ initialMapping: mapping })

  await user.type(name(), 'New Bank')
  await user.selectOptions(screen.getByLabelText('Balance Column (Optional)'), '')
  await user.click(submit())

  expect(onSubmit.mock.calls[0]![1]).not.toHaveProperty('balanceColumn')
})

it('shows server errors on their fields, focuses the first and clears each when edited', async () => {
  const user = userEvent.setup()
  const { rerender } = renderForm({ initialMapping: mapping })
  await user.type(name(), 'New Bank')
  await user.click(submit())

  rerender({
    serverErrors: {
      dateFormat: 'Select a supported date format.',
      balanceColumn: 'Select a column that is in the file.',
    },
  })

  const dateFormat = screen.getByLabelText('Date Format')
  await waitFor(() => expect(dateFormat).toHaveFocus())
  expect(dateFormat).toHaveAccessibleDescription('Select a supported date format.')
  expect(screen.getByLabelText('Balance Column (Optional)'))
    .toHaveAccessibleDescription(/Select a column that is in the file\./)
  await user.selectOptions(dateFormat, 'dd/MM/yyyy')
  expect(dateFormat).not.toHaveAttribute('aria-invalid')
})

it('disables submission while an import cannot start and shows progress while creating', () => {
  const { rerender } = renderForm({ disabled: true })
  expect(submit()).toBeDisabled()

  rerender({ disabled: true, busy: true })

  expect(screen.getByRole('button', { name: 'Creating Review…' })).toBeDisabled()
})
