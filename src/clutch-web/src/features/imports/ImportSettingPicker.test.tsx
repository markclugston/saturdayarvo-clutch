import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, it, vi } from 'vitest'
import type { ImportSetting } from '@/lib/api/schemas'
import { ImportSettingPicker } from './ImportSettingPicker'

const system: ImportSetting = {
  id: '6f0d8c0e-2b1a-4c55-9d53-0a6b4f0b7a11', name: 'Bankwest', isSystem: true, mapping: null,
}
const own: ImportSetting = {
  id: '550e8400-e29b-41d4-a716-4466554400a1', name: 'My Bank', isSystem: false, mapping: null,
}

function renderPicker(settings: ImportSetting[], value = '', error?: string) {
  const onChange = vi.fn()
  render(<ImportSettingPicker error={error} onChange={onChange} settings={settings} value={value} />)
  return { onChange, select: screen.getByRole('combobox', { name: 'Import Setting' }) }
}

it('starts empty with a prompt that is not a setting', () => {
  const { select } = renderPicker([system, own])

  expect(select).toHaveValue('')
  expect(screen.getByRole('option', { name: 'Select an import setting' })).toHaveValue('')
  expect(select).not.toHaveAttribute('aria-invalid')
})

it('tells system settings and the user’s settings apart by group name, not colour', () => {
  renderPicker([system, own])

  const systemGroup = screen.getByRole('group', { name: 'System Settings' })
  const ownGroup = screen.getByRole('group', { name: 'Your Settings' })
  expect(within(systemGroup).getAllByRole('option').map((option) => option.textContent)).toEqual(['Bankwest'])
  expect(within(ownGroup).getAllByRole('option').map((option) => option.textContent)).toEqual(['My Bank'])
})

it('omits a group with no settings', () => {
  renderPicker([system])

  expect(screen.queryByRole('group', { name: 'Your Settings' })).not.toBeInTheDocument()
})

it('shows the remembered setting as its initial value and reports a new choice', async () => {
  const user = userEvent.setup()
  const { onChange, select } = renderPicker([system, own], own.id)
  expect(select).toHaveValue(own.id)

  await user.selectOptions(select, system.id)

  expect(onChange).toHaveBeenCalledWith(system.id)
})

it('describes the drop-down with its error', () => {
  const { select } = renderPicker([system], '', 'Select an import setting.')

  expect(select).toHaveAttribute('aria-invalid', 'true')
  expect(select).toHaveAccessibleDescription('Select an import setting.')
})
