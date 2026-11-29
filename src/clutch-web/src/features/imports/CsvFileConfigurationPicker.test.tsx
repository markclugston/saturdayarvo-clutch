import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, it, vi } from 'vitest'
import type { CsvFileConfiguration } from '@/lib/api/schemas'
import { CsvFileConfigurationPicker } from './CsvFileConfigurationPicker'

const system: CsvFileConfiguration = {
  id: '6f0d8c0e-2b1a-4c55-9d53-0a6b4f0b7a11', name: 'Bankwest', isSystem: true, version: 1, mapping: null,
}
const own: CsvFileConfiguration = {
  id: '550e8400-e29b-41d4-a716-4466554400a1', name: 'My Bank', isSystem: false, version: 1, mapping: null,
}

function renderPicker(
  configurations: CsvFileConfiguration[],
  value = '',
  error?: string,
  disabled?: boolean,
) {
  const onChange = vi.fn()
  render(<CsvFileConfigurationPicker configurations={configurations} disabled={disabled} error={error}
    onChange={onChange} value={value} />)
  return { onChange, select: screen.getByRole('combobox', { name: 'CSV File Configuration' }) }
}

it('starts empty with a prompt that is not a configuration', () => {
  const { select } = renderPicker([system, own])

  expect(select).toHaveValue('')
  expect(screen.getByRole('option', { name: 'Select a CSV file configuration' })).toHaveValue('')
  expect(select).not.toHaveAttribute('aria-invalid')
})

it('tells system configurations and the user’s apart by group name, not colour', () => {
  renderPicker([system, own])

  const systemGroup = screen.getByRole('group', { name: 'System Configurations' })
  const ownGroup = screen.getByRole('group', { name: 'Your Configurations' })
  expect(within(systemGroup).getAllByRole('option').map((option) => option.textContent)).toEqual(['Bankwest'])
  expect(within(ownGroup).getAllByRole('option').map((option) => option.textContent)).toEqual(['My Bank'])
})

it('omits a group with no configurations', () => {
  renderPicker([system])

  expect(screen.queryByRole('group', { name: 'Your Configurations' })).not.toBeInTheDocument()
})

it('shows the remembered configuration as its initial value and reports a new choice', async () => {
  const user = userEvent.setup()
  const { onChange, select } = renderPicker([system, own], own.id)
  expect(select).toHaveValue(own.id)

  await user.selectOptions(select, system.id)

  expect(onChange).toHaveBeenCalledWith(system.id)
})

it('describes the drop-down with its error', () => {
  const message = 'This CSV file configuration no longer exists. Select another or enter a new configuration.'
  const { select } = renderPicker([system], '', message)

  expect(select).toHaveAttribute('aria-invalid', 'true')
  expect(select).toHaveAccessibleDescription(message)
})

it('can be disabled', () => {
  const { select } = renderPicker([system], '', undefined, true)

  expect(select).toBeDisabled()
})
