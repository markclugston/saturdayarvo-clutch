import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { TagField } from './tag-field'

function field(onAdd = vi.fn(() => true), onRemove = vi.fn()) {
  const onSubmit = vi.fn()
  render(
    <form onSubmit={onSubmit}>
      <label htmlFor="tags">Tags</label>
      <TagField id="tags" onAdd={onAdd} onRemove={onRemove} placeholder="Add..." values={['Rent', 'Bond']} />
      <button type="submit">Save</button>
    </form>,
  )
  return { onAdd, onRemove, onSubmit, input: screen.getByLabelText('Tags') }
}

describe('TagField', () => {
  it('adds on Enter, clears the input and does not submit the form', async () => {
    const { onAdd, onSubmit, input } = field()

    await userEvent.type(input, 'Parking{Enter}')

    expect(onAdd).toHaveBeenCalledWith('Parking')
    expect(input).toHaveValue('')
    expect(onSubmit).not.toHaveBeenCalled()
  })

  it('keeps a refused entry in the input', async () => {
    const { input } = field(vi.fn(() => false))

    await userEvent.type(input, 'rent{Enter}')

    expect(input).toHaveValue('rent')
  })

  it('removes by keyboard and returns focus to the input', async () => {
    const { onRemove, input } = field()

    screen.getByRole('button', { name: 'Remove Bond' }).focus()
    await userEvent.keyboard('{Enter}')

    expect(onRemove).toHaveBeenCalledWith(1)
    expect(input).toHaveFocus()
  })
})
