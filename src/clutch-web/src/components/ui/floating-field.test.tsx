import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, it } from 'vitest'
import { FloatingField } from './floating-field'

it('names the control with its label', () => {
  render(<FloatingField id="email" label="Email" />)
  expect(screen.getByRole('textbox', { name: 'Email' })).toBeInTheDocument()
})

it('floats the label on focus and keeps it floated when the field has a value, at the select height', async () => {
  const user = userEvent.setup()
  render(<FloatingField id="email" label="Email" />)
  const input = screen.getByLabelText('Email')
  const label = screen.getByText('Email')
  expect(label.className).toContain('peer-focus:')
  expect(label.className).toContain('peer-not-placeholder-shown:')
  expect(input).toHaveAttribute('placeholder', ' ')
  expect(input.className).toContain('h-10')
  expect(input.className).toContain('text-sm')

  await user.click(input)
  expect(input).toHaveFocus()
  await user.type(input, 'a')
  expect(input).toHaveValue('a')
})

it('renders a wrapping multi-line control that grows with its text', () => {
  render(<FloatingField as="textarea" error="Bad value" id="note" label="Note" onChange={() => {}} value="Hello" />)
  const control = screen.getByRole('textbox', { name: 'Note' })
  expect(control.tagName).toBe('TEXTAREA')
  expect(control).toHaveValue('Hello')
  expect(control).toHaveClass('field-sizing-content', 'min-h-10', 'resize-none')
  expect(control).toHaveAttribute('aria-invalid', 'true')
  expect(control).toHaveAttribute('aria-describedby', 'note-error')
})

it('merges describedBy, description and error ids', () => {
  render(
    <FloatingField
      describedBy="extra"
      description={{ id: 'help', text: 'Helper text' }}
      error="Bad value"
      id="name"
      label="Name"
    />,
  )
  const input = screen.getByLabelText('Name')
  expect(input.getAttribute('aria-describedby')).toBe('extra help name-error')
  expect(screen.getByText('Helper text')).toHaveAttribute('id', 'help')
})

it('sets aria-invalid only with an error and renders text plus a hidden icon', () => {
  const { rerender } = render(<FloatingField id="name" label="Name" />)
  expect(screen.getByLabelText('Name')).not.toHaveAttribute('aria-invalid')

  rerender(<FloatingField error="Required" id="name" label="Name" />)
  expect(screen.getByLabelText('Name')).toHaveAttribute('aria-invalid', 'true')
  const message = screen.getByText('Required')
  expect(message).toBeInTheDocument()
  expect(message.parentElement?.querySelector('svg')).toHaveAttribute('aria-hidden', 'true')
})

it('renders a select', () => {
  render(
    <FloatingField as="select" id="currency" label="Currency">
      <option value="AUD">AUD</option>
    </FloatingField>,
  )
  expect(screen.getByRole('combobox', { name: 'Currency' })).toBeInTheDocument()
})

it.each(['input', 'select'] as const)('can show a disabled %s as disabled, with its label', (kind) => {
  render(
    <fieldset disabled>
      {kind === 'select'
        ? (
          <FloatingField as="select" dimWhenDisabled id="field" label="Date Format">
            <option value="">None</option>
          </FloatingField>
        )
        : <FloatingField dimWhenDisabled id="field" label="Date Format" />}
    </fieldset>,
  )

  const control = screen.getByLabelText('Date Format')
  expect(control).toBeDisabled()
  expect(control).not.toHaveAttribute('dimwhendisabled')
  // The same treatment as a disabled button, inherited from a disabled fieldset too.
  expect(control).toHaveClass('disabled:cursor-not-allowed', 'disabled:opacity-50')
  expect(screen.getByText('Date Format')).toHaveClass('peer-disabled:opacity-50')
})

it('does not dim a disabled field unless asked', () => {
  render(<FloatingField disabled id="field" label="Date Format" />)

  expect(screen.getByLabelText('Date Format')).not.toHaveClass('disabled:opacity-50')
  expect(screen.getByText('Date Format')).not.toHaveClass('peer-disabled:opacity-50')
})

it('styles grouped options like direct options in both themes', () => {
  render(
    <FloatingField as="select" id="configuration" label="CSV File Configuration">
      <optgroup label="System Configurations">
        <option value="a">Bankwest</option>
      </optgroup>
    </FloatingField>,
  )
  const select = screen.getByRole('combobox', { name: 'CSV File Configuration' })
  // Tokens, so each theme supplies its own colours.
  expect(select).toHaveClass('[&>optgroup]:bg-raised', '[&>optgroup]:text-fg')
  expect(select).toHaveClass('[&>optgroup>option]:bg-raised', '[&>optgroup>option]:text-fg')
  expect(select).toHaveClass('[&>option]:bg-raised', '[&>option]:text-fg')
})

it('right aligns numeric inputs and leaves text inputs alone', () => {
  render(
    <>
      <FloatingField id="amount" inputMode="decimal" label="Amount" />
      <FloatingField id="count" label="Count" type="number" />
      <FloatingField id="note" label="Note" />
      <FloatingField id="owing" inputMode="text" label="Owing" numeric />
    </>,
  )
  expect(screen.getByLabelText('Amount')).toHaveClass('text-right')
  expect(screen.getByLabelText('Count')).toHaveClass('text-right')
  expect(screen.getByLabelText('Owing')).toHaveClass('text-right', 'tabular-nums')
  expect(screen.getByLabelText('Owing')).not.toHaveAttribute('numeric')
  expect(screen.getByLabelText('Note')).not.toHaveClass('text-right')
})
