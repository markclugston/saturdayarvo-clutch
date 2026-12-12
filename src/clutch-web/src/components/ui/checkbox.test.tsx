import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { Checkbox } from './checkbox'

describe('Checkbox', () => {
  it('reports a click and a Space press', async () => {
    const onCheckedChange = vi.fn()
    render(<Checkbox aria-label="Pick" onCheckedChange={onCheckedChange} />)
    const box = screen.getByRole('checkbox', { name: 'Pick' })
    expect(box).not.toBeChecked()

    await userEvent.click(box)
    expect(box).toBeChecked()
    box.focus()
    await userEvent.keyboard(' ')

    expect(box).not.toBeChecked()
    expect(onCheckedChange.mock.calls.map(([checked]) => checked)).toEqual([true, false])
  })

  it('reads as mixed when indeterminate', () => {
    render(<Checkbox aria-label="All" indeterminate />)

    expect(screen.getByRole('checkbox', { name: 'All' })).toHaveAttribute('aria-checked', 'mixed')
  })
})
