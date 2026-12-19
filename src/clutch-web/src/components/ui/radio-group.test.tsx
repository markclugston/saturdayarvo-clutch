import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { RadioGroup, RadioGroupItem } from './radio-group'

function choices(props: { disabled?: boolean, onValueChange?: (value: unknown) => void } = {}) {
  return (
    <RadioGroup aria-label="Covers" defaultValue="one" {...props}>
      <label><RadioGroupItem value="one" />One</label>
      <label><RadioGroupItem value="two" />Two</label>
    </RadioGroup>
  )
}

describe('RadioGroup', () => {
  it('names the group and its radios and checks the selected value', () => {
    render(choices())

    expect(screen.getByRole('radiogroup', { name: 'Covers' })).toBeInTheDocument()
    expect(screen.getByRole('radio', { name: 'One' })).toBeChecked()
    expect(screen.getByRole('radio', { name: 'Two' })).not.toBeChecked()
  })

  it('reports a click', async () => {
    const onValueChange = vi.fn()
    render(choices({ onValueChange }))

    await userEvent.click(screen.getByRole('radio', { name: 'Two' }))

    expect(screen.getByRole('radio', { name: 'Two' })).toBeChecked()
    expect(onValueChange.mock.calls.map(([value]) => value)).toEqual(['two'])
  })

  it('moves the selection with the arrow keys', async () => {
    render(choices())
    await userEvent.tab()
    expect(screen.getByRole('radio', { name: 'One' })).toHaveFocus()

    await userEvent.keyboard('{ArrowDown}')
    expect(screen.getByRole('radio', { name: 'Two' })).toBeChecked()
    await userEvent.keyboard('{ArrowUp}')

    expect(screen.getByRole('radio', { name: 'One' })).toBeChecked()
  })

  it('cannot be changed when disabled', async () => {
    const onValueChange = vi.fn()
    render(choices({ disabled: true, onValueChange }))

    await userEvent.click(screen.getByRole('radio', { name: 'Two' }))

    expect(screen.getByRole('radio', { name: 'Two' })).toHaveAttribute('aria-disabled', 'true')
    expect(screen.getByRole('radio', { name: 'One' })).toBeChecked()
    expect(onValueChange).not.toHaveBeenCalled()
  })
})
